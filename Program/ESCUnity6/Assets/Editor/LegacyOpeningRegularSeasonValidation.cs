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
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, gameSeed: 17729, unitySeed: 38467);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.ConfirmTeam();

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
                Require(CurrentDate() == league.RegularSeasonEndDate &&
                    advance.GetComponentInChildren<Text>().text == "查看常规赛结果",
                    "The home screen must advance one more day after the last game and expose the results.");

                advance.onClick.Invoke();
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
                Debug.Log($"Complete regular season passed: 22 native player BO1s, 110 AI fixtures, final rank {playerRank} ({expected}).");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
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
