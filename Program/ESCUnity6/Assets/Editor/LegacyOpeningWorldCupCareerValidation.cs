using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using Cup = ESportsClub.Club.LegacyOpeningWorldCup;
using Entry = ESportsClub.Club.LegacyOpeningLeague.WorldCupEntry;
using Fixture = ESportsClub.Club.LegacyRegularSchedule.Fixture;
using Status = ESportsClub.Club.LegacyOpeningLeague.WorldCupStatus;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningWorldCupCareerValidation
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        public static void Run()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("World Season", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, gameSeed: 17729, unitySeed: 38467);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            int playerId = league.Teams[config.PlayerSlotIndex].Id;

            var june = new DateTime(2017, 6, 1);
            var december = new DateTime(2017, 12, 1);
            Require(league.GetWorldCupStatus(Cup.MidSeason, june.AddDays(-1)).Entry == Entry.BeforeQualification &&
                league.GetWorldCupStatus(Cup.MidSeason, june.AddYears(1)).Entry == Entry.AwaitingStandings,
                "A tournament must wait for its original date and its own year's league schedules.");
            var pool = league.GetWorldMobaTeams();
            Require(pool.Count == 240 && pool.Select(team => team.Id).Distinct().Count() == pool.Count &&
                pool.Count(team => team.Id == playerId) == 1,
                "The wildcard pool must contain all 20 original MOBA divisions, with the player in its inherited slot.");

            var spring = league.RegularFixtures;
            PlaySeason(league, spring);
            if (PlayerPlayoff(league, "GetPromotionPlayoff") is { } promotion)
                Play(league, promotion.Date, 79621);

            league.AdvanceAiMatchesThrough(june);
            var midseasonDraw = league.GetWorldCupStatus(Cup.MidSeason, june);
            VerifyDraw(league, midseasonDraw, june, 2, 10);
            Require(midseasonDraw.SettledAiMatches.Count == 0 && midseasonDraw.KnockoutMatches.Count == 0,
                "The draw is available before any June match has run.");

            var midseasonFinal = new DateTime(2017, 6, 16);
            league.AdvanceAiMatchesThrough(midseasonFinal);
            var midseason = league.GetWorldCupStatus(Cup.MidSeason, midseasonFinal);
            VerifySettled(midseason, 45, 3);
            var firstGroupDay = league.GetWorldCupStatus(Cup.MidSeason, midseason.Definition.FirstMatch);
            Require(firstGroupDay.SettledAiMatches.Count == 15 && firstGroupDay.KnockoutMatches.Count == 0 &&
                firstGroupDay.GetGroupStandings(0).All(team => team.Played == 3),
                "A past group standings query must exclude subsequent matches and the final bracket.");
            VerifyReload(league, midseasonFinal, midseason);

            var summer = league.GetNextSeasonFixtures(league.NextSeasonStartDate);
            Require(summer.Count == 132, "Actual spring results must open the original summer schedule.");
            PlaySeason(league, summer);
            if (PlayerPlayoff(league, "GetWinterPlayoff") is { } playoff)
                Play(league, playoff.Date, 118229);
            league.AdvanceAiMatchesThrough(december);
            var finalDraw = league.GetWorldCupStatus(Cup.GlobalFinals, december);
            VerifyDraw(league, finalDraw, december, 3, 16);
            var leagueSeeds = finalDraw.QualificationStandings.Values.SelectMany(table => table.Rows.Take(3)).Select(team => team.TeamId);
            var wildcard = finalDraw.Groups.SelectMany(group => group).Single(team => !leagueSeeds.Contains(team.Id));
            Require(pool.Contains(wildcard) && wildcard.Id != playerId,
                "Global finals must select exactly one eligible wildcard from the entire MOBA roster.");

            var worldFinal = new DateTime(2017, 12, 21);
            league.AdvanceAiMatchesThrough(worldFinal);
            var globals = league.GetWorldCupStatus(Cup.GlobalFinals, worldFinal);
            VerifySettled(globals, 48, 7);
            VerifyReload(league, worldFinal, midseason, globals);
            Debug.Log($"World cup career passed: 5 spring and 5 summer top divisions, {pool.Count} wildcard candidates, " +
                $"48 June and 55 December results, champions {midseason.ChampionTeamId}/{globals.ChampionTeamId}.");
        }

        private static void VerifyDraw(LegacyOpeningLeague league, Status status, DateTime day, int ranks, int entrants)
        {
            Require(status.Entry == Entry.AiOnly && status.QualificationStandings.Count == 5 &&
                status.Groups.Sum(group => group.Count) == entrants,
                "All five actual top divisions must produce the original tournament field without forcing 231 entry.");
            var participants = status.Groups.SelectMany(group => group).Select(team => team.Id).ToHashSet();
            foreach (int division in Enumerable.Range(211, 5))
            {
                var table = status.QualificationStandings[division];
                Require(table.ThroughDate == day.AddDays(-1) && table.SettledMatches == 132 && table.Rows.Count == 12 &&
                    table.Rows.All(row => row.Played == 22) && table.Rows.Take(ranks).All(row => participants.Contains(row.TeamId)),
                    $"Top division {division} must contribute a complete archived standings snapshot.");
                if (day.Month == 12)
                {
                    var spring = league.GetWorldTopDivisionStandings(division, new DateTime(2017, 5, 31));
                    Require(spring.SeasonId != table.SeasonId &&
                        !spring.Rows.Select(row => row.TeamId).ToHashSet().SetEquals(table.Rows.Select(row => row.TeamId)),
                        $"Top division {division} must use its actual exchange and summer roster for December.");
                }
            }
        }

        private static void VerifySettled(Status status, int groups, int bracket)
        {
            var final = status.KnockoutMatches[^1];
            var result = status.SettledAiMatches.Single(record => record.Fixture.MatchId == final.Id);
            Require(status.GroupMatches.Count == groups && status.KnockoutMatches.Count == bracket &&
                status.KnockoutMatches.All(match => match.BestOf == 5) &&
                status.SettledAiMatches.Count == groups + bracket &&
                status.ChampionTeamId == (result.WinnerSide == 0 ? final.FirstTeamId : final.SecondTeamId) &&
                Enumerable.Range(0, status.Groups.Count).Sum(group => status.GetGroupStandings(group).Sum(row => row.Points)) == groups,
                "Real group results must advance the original BO5 bracket and determine its champion.");
        }

        private static void VerifyReload(LegacyOpeningLeague league, DateTime day, params Status[] expected)
        {
            var checkpoint = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", Hidden).Invoke(league, new object[] { day });
            var checkpointType = checkpoint.GetType();
            var field = checkpointType.GetField("worldCupCareer");
            Require(field?.GetValue(checkpoint) is Array saved && saved.Length == expected.Length,
                "The real career checkpoint must capture all qualified world cup editions.");
            var json = JsonUtility.ToJson(checkpoint);
            var restore = checkpointType.GetMethod("Restore", Hidden);
            for (int oldSave = 0; oldSave < 2; oldSave++)
            {
                var data = JsonUtility.FromJson(json, checkpointType);
                if (oldSave == 1)
                    field.SetValue(data, null);
                var (restored, restoredDay) = ((LegacyOpeningLeague, DateTime))restore.Invoke(data, null);
                Require(restoredDay == day, "World cup restore must preserve the actual campaign date.");
                foreach (var edition in expected)
                {
                    var actual = restored.GetWorldCupStatus(edition.Definition.Id, day);
                    Require(actual.ChampionTeamId == edition.ChampionTeamId &&
                        actual.Groups.SelectMany(group => group).Select(team => team.Id).SequenceEqual(
                            edition.Groups.SelectMany(group => group).Select(team => team.Id)) &&
                        actual.SettledAiMatches.Select(Score).SequenceEqual(edition.SettledAiMatches.Select(Score)),
                        "Reload must preserve every entrant, real result and champion, including existing saves without the field.");
                }
            }
        }

        private static (int Id, int Winner, int LosingWins) Score(LegacyOpeningAiMatchResult result) =>
            (result.Fixture.MatchId, result.WinnerSide, result.LosingWins);

        internal static LegacyOpeningLeague.PlayerFixture PlayerPlayoff(LegacyOpeningLeague league, string method) =>
            (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague).GetMethod(method, Hidden).Invoke(league, null);

        internal static void PlaySeason(LegacyOpeningLeague league, IReadOnlyList<Fixture> schedule)
        {
            foreach (var round in schedule.Select(fixture => fixture.Date.Date).Distinct())
            {
                league.AdvanceAiMatchesThrough(round);
                Play(league, round, 17729 + round.DayOfYear);
            }
        }

        internal static void Play(LegacyOpeningLeague league, DateTime day, int seed)
        {
            var draft = league.CreateDueMobaDraft(day, _ => false);
            draft.PassRemainingTurns();
            var random = new System.Random(seed);
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(random);
            var input = draft.CreateMatchInput(seed);
            LegacyOpeningMobaMatchRunResult? completed = null;
            var simulation = LegacyMobaNativeRunner.Run(input, result => completed = result);
            while (simulation.MoveNext()) { }
            Require(completed is { } finish && finish.Clock.Result.HasValue && finish.Statistics != null &&
                league.TryRecordMobaResult(input, finish.Clock, finish.Player, finish.Opponent, finish.Statistics),
                $"The actual player fixture on {day:yyyy-MM-dd} must finish and settle.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
