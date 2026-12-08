using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace ESportsClub.Editor
{
    internal static class LegacyOpeningRegularSeasonValidation
    {
        private const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;

        internal static IEnumerator Run()
        {
            var league = CreateLeague();

            var finalMatchDay = league.RegularSeasonEndDate.AddDays(-1);
            Require(league.RegularSeasonEndDate == new DateTime(2017, 5, 29) &&
                GetSeasonResult(league, league.GetStandings(league.RegularSeasonEndDate)) == null,
                "An incomplete schedule must not award a regular-season result.");

            foreach (var round in league.RegularFixtures.Select(fixture => fixture.Date.Date).Distinct())
            {
                Require(league.AdvanceAiMatchesThrough(round) == 5 && league.AdvanceAiMatchesThrough(round) == 0,
                    "Each regular-season matchday must settle five AI fixtures exactly once.");
                var draft = league.CreateDueMobaDraft(round, _ => false);
                draft.PassRemainingTurns();
                int seed = 17729 + draft.Fixture.RegularFixture.Value.RoundIndex;
                var random = new Random(seed);
                while (!draft.IsComplete)
                    draft.AdvanceAutomatic(random);

                var input = draft.CreateMatchInput(seed);
                LegacyOpeningMobaMatchRunResult? completed = null;
                var match = LegacyMobaNativeRunner.Run(input, result => completed = result);
                while (match.MoveNext()) { }
                Require(completed is { } result && result.Clock.Result.HasValue && result.Statistics != null &&
                    league.TryRecordMobaResult(input, result.Clock, result.Player, result.Opponent, result.Statistics),
                    $"Player BO1 on {round:yyyy-MM-dd} must finish and settle with a scorecard.");
                yield return null;
            }

            var standings = league.GetStandings(finalMatchDay);
            Require(standings.SettledMatches == 132 && standings.SettledAiMatches == 110 &&
                standings.Rows.All(row => row.Played == 22) && GetSeasonResult(league, standings) == null,
                "All 132 regular fixtures must count, and qualification must wait for the original settlement day.");

            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var prefab = Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main");
            var home = Object.Instantiate(prefab, host.transform, false);
            try
            {
                var homeType = typeof(LegacyOpeningHomeView);
                homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, finalMatchDay });
                var date = homeType.GetProperty("CurrentDate", Internal);
                DateTime CurrentDate() => (DateTime)date.GetValue(home);
                var advance = (Button)typeof(LegacyOpeningHomeView)
                    .GetField("continueButton", Internal).GetValue(home);
                advance.onClick.Invoke();
                double deadline = Time.realtimeSinceStartupAsDouble + 5;
                while ((!advance.IsInteractable() || CurrentDate() == finalMatchDay) &&
                    Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Require(CurrentDate() == league.RegularSeasonEndDate && advance.IsInteractable(),
                    "The home screen must advance one more day after the last game and expose the results.");

                ((Button)homeType.GetField("dateButton", Internal).GetValue(home)).onClick.Invoke();
                var resultLabel = home.transform.Find("Club Schedule/Schedule Panel/League Standings/Regular Season Result");
                var finalDay = CurrentDate();
                var finalTable = league.GetStandings(finalDay);
                var final = GetSeasonResult(league, finalTable);
                int playerRank = finalTable.Rows.Single(row => row.IsPlayer).Rank;
                var expected = playerRank switch
                {
                    1 => LegacyOpeningLeague.PromotionQualification.Direct,
                    2 => LegacyOpeningLeague.PromotionQualification.Playoff,
                    _ => LegacyOpeningLeague.PromotionQualification.None
                };
                Require(final.HasValue && final.Value.PlayerRank == playerRank && final.Value.Qualification == expected &&
                    resultLabel != null && resultLabel.gameObject.activeInHierarchy,
                    "The final standings must show the earned qualification from the original league rules.");

                var checkpoint = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", Internal)
                    .Invoke(league, new object[] { finalDay });
                var saved = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
                var (resumed, resumedDay) = ((LegacyOpeningLeague, DateTime))checkpoint.GetType()
                    .GetMethod("Restore", Internal).Invoke(saved, null);
                var restoredTable = resumed.GetStandings(resumedDay);
                var restoredResult = GetSeasonResult(resumed, restoredTable);
                Require(resumedDay == finalDay && restoredTable.SettledMatches == 132 &&
                    restoredTable.Rows.Select(row => (row.TeamId, row.Points)).SequenceEqual(finalTable.Rows.Select(row => (row.TeamId, row.Points))) &&
                    restoredResult.HasValue && restoredResult.Value.PlayerRank == playerRank && restoredResult.Value.Qualification == expected,
                    "Reload must keep the season finale, final points and qualification.");
                var nextStart = new DateTime(2017, 7, 1);
                Require(resumed.NextSeasonStartDate == nextStart && resumed.GetEnrolledLeagueId(finalDay) == 231,
                    "The new entry must only take effect at the next original season start.");
                var membership = resumed.GetNextSeasonMembership(nextStart);
                Require(membership.HasValue && membership.Value.StartsOn == nextStart &&
                    membership.Value.LeagueId == resumed.GetEnrolledLeagueId(nextStart),
                    "A settled season must provide an effective July 1 league identity.");
                if (expected == LegacyOpeningLeague.PromotionQualification.Direct)
                    Require(membership.Value.LeagueId == 221 && membership.Value.ReplacedClubId is >= 1020 and <= 1031,
                        "Direct promotion must take the original higher division's relegated slot.");
                var nextCheckpoint = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", Internal)
                    .Invoke(resumed, new object[] { nextStart });
                var nextSave = JsonUtility.FromJson(JsonUtility.ToJson(nextCheckpoint), nextCheckpoint.GetType());
                var (nextReload, nextDay) = ((LegacyOpeningLeague, DateTime))nextSave.GetType()
                    .GetMethod("Restore", Internal).Invoke(nextSave, null);
                Require(nextDay == nextStart && nextReload.GetEnrolledLeagueId(nextDay) == membership.Value.LeagueId &&
                    nextReload.GetNextSeasonMembership(nextDay)?.ReplacedClubId == membership.Value.ReplacedClubId,
                    "Reload must preserve the resolved league entry and the actual replaced club.");
                if (membership.Value.LeagueId == 231)
                    CheckSummerSchedule(home, advance, nextReload, nextDay);
                Debug.Log($"Complete regular season passed: 22 native player BO1s, 110 AI fixtures, final rank {playerRank} ({expected}), next league {membership.Value.LeagueId}.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
            var routes = ValidatePromotionRoutes();
            while (routes.MoveNext())
                yield return routes.Current;
        }

        private static void CheckSummerSchedule(LegacyOpeningHomeView home, Button advance, LegacyOpeningLeague league, DateTime nextDay)
        {
            var exchanges = league.GetPromotionExchanges(nextDay);
            var schedule = league.GetNextSeasonFixtures(nextDay);
            var roster = schedule.SelectMany(fixture => new[] { fixture.ScheduledClub1Id, fixture.ScheduledClub2Id }).ToHashSet();
            var expected = league.Teams.Select(team => team.OriginalSlotClubId).Except(exchanges.Select(pair => pair.LowerClubId))
                .Concat(exchanges.Select(pair => pair.UpperClubId));
            int playerId = league.GetStandings(league.RegularSeasonEndDate).Rows.Single(row => row.IsPlayer).TeamId;
            int slotId = league.Teams.Single(team => team.Id == playerId).OriginalSlotClubId;
            Require(schedule.Count == 132 && schedule[0].Date == new DateTime(2017, 8, 3, 11, 0, 0) &&
                schedule[^1].Date == new DateTime(2017, 11, 25, 11, 0, 0) &&
                schedule.Count(fixture => fixture.ScheduledClub1Id == slotId || fixture.ScheduledClub2Id == slotId) == 22 &&
                roster.SetEquals(expected), "The summer preview must use the original dates and exchanged clubs.");

            var panel = home.transform.Find("Club Schedule/Schedule Panel");
            panel.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();
            typeof(LegacyOpeningHomeView).GetMethod("Show", Internal).Invoke(home, new object[] { league, nextDay });
            advance.onClick.Invoke();
            panel.Find("Toggle Standings").GetComponent<Button>().onClick.Invoke();
            panel.Find("Next Month").GetComponent<Button>().onClick.Invoke();
            Require(panel.Find("Schedule Title").GetComponent<Text>().text == "次季赛程预览" &&
                panel.Find("Days").GetComponentsInChildren<Text>().Any(label => label.text == "11:00 · 第 1 轮"),
                "The reopened club calendar must display the August summer fixtures as a preview.");
            Debug.Log("Summer division 231 preview validated: 22 player fixtures and the actual exchanged clubs.");
        }

        private static IEnumerator ValidatePromotionRoutes()
        {
            var direct = CreateLeague();
            SettleControlledRegularSeason(direct, false);
            var closing = direct.RegularSeasonEndDate;
            var july = direct.NextSeasonStartDate;
            var champion = direct.GetNextSeasonMembership(closing);
            var exchanges = direct.GetPromotionExchanges(july);
            var (directReload, directDay) = Reload(direct, july);
            Require(champion.HasValue && champion.Value.LeagueId == 221 &&
                champion.Value.ReplacedClubId is >= 1020 and <= 1031 && direct.GetEnrolledLeagueId(closing) == 231 &&
                directDay == july && directReload.GetEnrolledLeagueId(july) == 221 &&
                exchanges.SequenceEqual(directReload.GetPromotionExchanges(july)) && exchanges.Count is 1 or 2 &&
                !exchanges[0].IsPlayoff && exchanges[0].UpperClubId == champion.Value.ReplacedClubId &&
                typeof(LegacyOpeningLeague).GetMethod("CapturePromotionAiPlayoff", Internal)
                    .Invoke(directReload, new object[] { july }) is Array { Length: 1 },
                "The real relegated slot and the AI playoff must determine the exchange and survive reload.");

            var runnerUp = CreateLeague();
            SettleControlledRegularSeason(runnerUp, true);
            var date = new DateTime(2017, 5, 31);
            var fixture = runnerUp.GetDuePlayerFixture(date, _ => false);
            Require(fixture is { IsPromotionPlayoff: true, IsFriendly: false, BestOf: 1, CompetitionId: 221 } &&
                fixture.Team2Id is >= 1020 and <= 1031 && fixture.Date == date.AddHours(11) &&
                runnerUp.GetNextSeasonMembership(date) == null && runnerUp.GetPromotionExchanges(date).Count == 0,
                "The runner-up must await the real 221 relegation opponent in the original May 31 BO1.");
            var (league, restoredDay) = Reload(runnerUp, closing);
            Require(restoredDay == closing && league.GetDuePlayerFixture(date, _ => false)?.Team2Id == fixture.Team2Id,
                "Reload must preserve the unresolved playoff opponent.");
            fixture = league.GetDuePlayerFixture(date, _ => false);

            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                var homeType = typeof(LegacyOpeningHomeView);
                homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, closing });
                home.SetMobaMatchRunner(LegacyMobaNativeRunner.Run);
                var advance = (Button)homeType.GetField("continueButton", Internal).GetValue(home);
                advance.onClick.Invoke();
                double deadline = Time.realtimeSinceStartupAsDouble + 8;
                while ((!advance.IsInteractable() || home.GetComponentInChildren<LegacyOpeningMailbox>() == null) &&
                    Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                var mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
                Require((DateTime)homeType.GetProperty("CurrentDate", Internal).GetValue(home) == date &&
                    mailbox != null && !home.TryShowMatchDay(date, _ => false),
                    "The May 31 payroll must pause the playoff before kickoff.");
                var pay = mailbox.GetComponentsInChildren<Button>().Single(button => button.name == "Confirm Payroll");
                Require(pay.IsInteractable(), "May payroll payment must be accessible.");
                pay.onClick.Invoke();
                advance.onClick.Invoke();

                var pregame = home.GetComponentInChildren<LegacyOpeningMobaOverview>();
                Require(pregame != null, "Continue after payroll must open the same-day playoff.");
                var prepare = (Button)typeof(LegacyOpeningMobaOverview).GetField("startMatch", Internal).GetValue(pregame);
                for (int i = 0; i < 3; i++)
                {
                    Require(prepare.IsInteractable(), "The playoff pregame must advance to draft.");
                    prepare.onClick.Invoke();
                }
                var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
                Require(board != null, "The playoff must have both draft lineups.");
                const int seed = 88221;
                typeof(LegacyOpeningMobaDraftBoard).GetField("random", Internal).SetValue(board, new Random(seed));
                var draft = (LegacyOpeningMobaDraft)typeof(LegacyOpeningMobaDraftBoard).GetField("draft", Internal).GetValue(board);
                typeof(LegacyOpeningMobaDraft).GetField("simulationSeed", Internal).SetValue(draft, seed);
                var start = (Button)typeof(LegacyOpeningMobaDraftBoard).GetField("pass", Internal).GetValue(board);
                start.onClick.Invoke();
                Require(start.IsInteractable(), "Completing the playoff draft must enable the real native match.");
                start.onClick.Invoke();
                deadline = Time.realtimeSinceStartupAsDouble + 30;
                while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;

                var played = league.GetMobaResult(fixture);
                Require(!home.IsMobaMatchRunning && played != null && played.Statistics != null &&
                    home.transform.Find("MOBA Result/Result Panel")?.gameObject.activeInHierarchy == true &&
                    league.GetStandings(date).SettledMatches == 132,
                    "The actual scorecard must open without adding a regular-season fixture.");
                int expected = played.WinnerTeamId == fixture.Team1Id ? 221 : 231;
                var (restored, resumed) = Reload(league, july);
                var restoredFixture = (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague)
                    .GetMethod("GetScheduledPlayerFixture", Internal).Invoke(restored, new object[] { date });
                var restoredResult = restored.GetMobaResult(restoredFixture);
                Require(resumed == july && restored.GetEnrolledLeagueId(july) == expected &&
                    restoredResult.WinnerTeamId == played.WinnerTeamId && restoredResult.Statistics != null &&
                    restored.GetPromotionExchanges(july).Count == (expected == 221 ? 2 : 1),
                    "The actual playoff winner, scorecard and July registration must survive reload.");
                Debug.Log($"Promotion routes passed: direct to 221, settled AI playoff, paid May 31 payroll, native BO1 versus {fixture.Team2Id}, winner {played.WinnerTeamId}, July league {expected}.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static LegacyOpeningLeague CreateLeague()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, gameSeed: 17729, unitySeed: 38467);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.ConfirmTeam();
            return league;
        }

        private static void SettleControlledRegularSeason(LegacyOpeningLeague league, bool runnerUp)
        {
            var closing = league.RegularSeasonEndDate;
            var rounds = league.RegularFixtures.Select(fixture => fixture.Date.Date).Distinct().ToArray();
            league.AdvanceAiMatchesThrough(closing);
            var leaders = league.GetStandings(closing).Rows.Where(row => !row.IsPlayer).OrderByDescending(row => row.Wins).ToArray();
            int[] losses = new int[leaders.Length];
            if (runnerUp)
            {
                // Control only regular-season outcomes to reach the runner-up branch. The playoff runs the real simulator.
                int wins = leaders[0].Wins + 1;
                int remaining = rounds.Length - wins - 2;
                losses[0] = 2;
                for (int i = 1; i < leaders.Length; i++)
                {
                    losses[i] = Math.Min(remaining, Math.Min(2, wins - leaders[i].Wins));
                    remaining -= losses[i];
                }
                Require(remaining == 0, "The test can reach second place while preserving all AI results.");
            }
            foreach (var round in rounds)
            {
                var draft = league.CreateDueMobaDraft(round, _ => false);
                draft.PassRemainingTurns();
                var random = new Random(draft.Fixture.Team2Id);
                while (!draft.IsComplete)
                    draft.AdvanceAutomatic(random);
                int index = Array.FindIndex(leaders, rival => rival.TeamId == draft.Fixture.Team2Id);
                bool win = losses[index] == 0;
                if (!win)
                    losses[index]--;
                var clock = new LegacyMobaMatchClock(false);
                clock.BeginTick(!win, win, 0, 0);
                Require(league.TryRecordMobaResult(draft.CreateMatchInput(1), clock, default, default),
                    "Each controlled regular-season fixture must settle once.");
            }
            Require(league.GetStandings(closing).Rows.Single(row => row.IsPlayer).Rank == (runnerUp ? 2 : 1),
                "The controlled fixtures must reach the intended promotion branch.");
        }

        private static (LegacyOpeningLeague League, DateTime Day) Reload(LegacyOpeningLeague league, DateTime day)
        {
            var checkpoint = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", Internal)
                .Invoke(league, new object[] { day });
            var saved = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
            return ((LegacyOpeningLeague, DateTime))checkpoint.GetType().GetMethod("Restore", Internal).Invoke(saved, null);
        }

        private static LegacyOpeningLeague.RegularSeasonResult? GetSeasonResult(LegacyOpeningLeague league, LegacyOpeningStandings standings) =>
            (LegacyOpeningLeague.RegularSeasonResult?)typeof(LegacyOpeningLeague)
                .GetMethod("GetRegularSeasonResult", Internal).Invoke(league, new object[] { standings });

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
