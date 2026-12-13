using System;
using System.Linq;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEditor;
using UnityEngine;
using Game = ESportsClub.Club.LegacyOpeningConfig.Game;
using Finance = ESportsClub.Club.LegacyOpeningConfig.Finance;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningManagerStartMatrixValidation
    {
        [MenuItem("Tools/ESports Club/Validate Manager Start Matrix")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateManagerStartMatrix();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateManagerStartMatrix()
        {
            foreach (Game game in new[] { Game.MOBA, Game.FPS })
            foreach (Finance finance in Enum.GetValues(typeof(Finance)))
            {
                var config = LegacyOpeningConfig.Load("CHN", game, 2, finance);
                var identity = new LegacyOpeningLeague.ClubIdentity($"{game} {finance}", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
                var league = new LegacyOpeningLeague(config, identity, 17729, 38467);
                league.SelectLeague(config.LeagueId);
                league.ConfirmTeam();
                Require(league.Balance == config.InitialFunds && RetirementLineup(league).Length == 5,
                    $"Opening setup must provide original funds and five starters for {game} {finance}.");

                var first = league.FriendlyFixtures[0].Date.Date;
                var fixture = league.GetDuePlayerFixture(first, _ => false);
                Require(fixture != null && fixture.IsFriendly, $"{game} {finance} must start with the original first friendly.");
                int winner;
                if (game == Game.MOBA)
                {
                    PlayRegionalGame(league, first, native: true, win: true);
                    winner = league.GetMobaResult(fixture).WinnerTeamId;
                }
                else
                {
                    var lineup = league.GetFpsLineups(fixture);
                    var simulation = new LegacyFpsMatchSimulation(new LegacyFpsMatchInput(17729,
                        MatrixLineup(lineup.Player), MatrixLineup(lineup.Opponent)));
                    var frame = simulation.Capture();
                    for (int tick = 0; !frame.WinnerSide.HasValue && tick < 25000; tick++)
                    {
                        simulation.AdvanceTick();
                        if (simulation.Rounds.Count > (frame.LastRound?.Round ?? 0))
                            frame = simulation.Capture();
                    }
                    Require(frame.WinnerSide.HasValue &&
                        league.TryRecordFpsMatch(fixture, 17729, frame.FirstScore, frame.SecondScore),
                        "Manager opening must record the native FPS match.");
                    winner = league.GetFpsMatchResult(fixture).WinnerTeamId;
                }

                var (loaded, _) = Reload(league, first);
                var completed = RegionalCupItems(InvokeRegionalCup(loaded, "GetScheduledPlayerFixtures", first))
                    .Cast<LegacyOpeningLeague.PlayerFixture>().Single(item => item.IsFriendly);
                int restoredWinner = game == Game.MOBA ? loaded.GetMobaResult(completed).WinnerTeamId :
                    loaded.GetFpsMatchResult(completed).WinnerTeamId;
                Require(winner == restoredWinner && completed.Team2Id == fixture.Team2Id &&
                    league.Balance == loaded.Balance && loaded.GetDuePlayerFixture(first, _ => false) == null &&
                    RetirementLineup(loaded).Select(member => member.Id).SequenceEqual(RetirementLineup(league).Select(member => member.Id)),
                    $"Result, funds and roster must survive reloading {game} {finance}.");
                Debug.Log($"Manager matrix {game}/{finance}: {first:yyyy-MM-dd}, winner {winner}, balance {loaded.Balance}.");
            }
            Debug.Log("Manager start matrix validated: six original mode and finance combinations, native first match and reload.");
        }

        private static LegacyFpsStarter[] MatrixLineup(System.Collections.Generic.IReadOnlyList<LegacyOpeningLeague.LeagueMember> members) =>
            members.Select((member, slot) => (LegacyFpsStarter)typeof(LegacyOpeningLeague)
                .GetMethod("CreateFpsStarter", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
                .Invoke(null, new object[] { member, slot })).ToArray();
    }
}
