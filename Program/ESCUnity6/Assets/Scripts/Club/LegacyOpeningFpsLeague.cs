using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityRandom = UnityEngine.Random;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningFpsMatchResult
    {
        public LegacyOpeningLeague.PlayerFixture Fixture { get; }
        public int Seed { get; }
        public int MapId { get; }
        public int PlayerRounds { get; }
        public int OpponentRounds { get; }
        public LegacyOpeningFpsReplay Replay { get; }
        public LegacyOpeningFpsScorecard Statistics { get; }
        public int WinnerTeamId => PlayerRounds > OpponentRounds ? Fixture.Team1Id : Fixture.Team2Id;

        internal LegacyOpeningFpsMatchResult(LegacyOpeningLeague.PlayerFixture fixture, int seed,
            int playerRounds, int opponentRounds, int mapId, LegacyOpeningFpsReplay replay, LegacyOpeningFpsScorecard statistics) =>
            (Fixture, Seed, PlayerRounds, OpponentRounds, MapId, Replay, Statistics) =
                (fixture, seed, playerRounds, opponentRounds, mapId, replay, statistics);
    }

    public sealed partial class LegacyOpeningLeague
    {
        internal const int OriginalFpsTrainMapId = 4;

        [Serializable]
        internal struct SavedFpsMatch
        {
            public long fixtureTicks;
            public int season, match, first, second, seed, firstRounds, secondRounds, mapId;
            public LegacyOpeningFpsReplay.Saved replay;
            public LegacyOpeningFpsScorecard.Saved statistics;

            internal SavedFpsMatch(LegacyOpeningFpsMatchResult result)
            {
                var fixture = result.Fixture;
                (fixtureTicks, season, match, first, second) =
                    (fixture.Date.Ticks, fixture.SeasonId, fixture.MatchId, fixture.Team1Id, fixture.Team2Id);
                (seed, firstRounds, secondRounds) = (result.Seed, result.PlayerRounds, result.OpponentRounds);
                mapId = result.MapId;
                replay = result.Replay?.CaptureCheckpoint();
                statistics = result.Statistics?.CaptureCheckpoint();
            }
        }

        private readonly Dictionary<PlayerFixture, LegacyOpeningFpsMatchResult> fpsPlayerResults = new();
        private readonly Dictionary<LegacyRegularSchedule.Fixture, int> fpsAiWinners = new();

        public (IReadOnlyList<LeagueMember> Player, IReadOnlyList<LeagueMember> Opponent) GetFpsLineups(PlayerFixture fixture)
        {
            RequireStage(OpeningStage.Confirmed);
            if (GameType != LegacyOpeningConfig.Game.FPS || fixture == null ||
                !GetScheduledPlayerFixtures(fixture.Date).Contains(fixture))
                throw new ArgumentException("The fixture does not belong to the current FPS league.", nameof(fixture));
            return (Array.AsReadOnly(GetMatchTeam(fixture.Team1Id).Members.Take(5).ToArray()),
                Array.AsReadOnly(GetMatchTeam(fixture.Team2Id).Members.Take(5).ToArray()));
        }

        public LegacyOpeningFpsMatchResult GetFpsMatchResult(PlayerFixture fixture) =>
            fixture != null && fpsPlayerResults.TryGetValue(fixture, out var result) ? result : null;

        internal (string MediaKey, string DescriptionKey, bool PrefersPlayer) GetFpsMediaPrediction(PlayerFixture fixture) =>
            config.MatchMedia.PredictFps(fixture.Date, GetMatchTeam(fixture.Team1Id), GetMatchTeam(fixture.Team2Id));

        internal LegacyOpeningFpsMatchResult[] GetFpsPastMeetings(PlayerFixture fixture) => fpsPlayerResults.Values
            .Where(result => result.Fixture.Date < fixture.Date &&
                result.Fixture.Team1Id == fixture.Team1Id && result.Fixture.Team2Id == fixture.Team2Id)
            .OrderByDescending(result => result.Fixture.Date).ToArray();

        internal int? GetFpsAiWinnerSide(LegacyRegularSchedule.Fixture fixture) =>
            fpsAiWinners.TryGetValue(fixture, out int winner) ?
                (winner == ResolveFixtureClub(fixture.ScheduledClub1Id).Id ? 0 : 1) : null;

        public bool TryRecordFpsMatch(PlayerFixture fixture, int seed, int playerRounds, int opponentRounds,
            int mapId = OriginalFpsTrainMapId, LegacyOpeningFpsReplay replay = null, LegacyOpeningFpsScorecard statistics = null)
        {
            RequireStage(OpeningStage.Confirmed);
            if (GameType != LegacyOpeningConfig.Game.FPS || fixture == null ||
                !GetScheduledPlayerFixtures(fixture.Date).Contains(fixture) ||
                !TryStoreFpsMatch(fixture, seed, playerRounds, opponentRounds, mapId, replay, statistics))
                return false;
            MatchMail.RecordResult(fixture);
            return true;
        }

        private bool TryStoreFpsMatch(PlayerFixture fixture, int seed, int playerRounds, int opponentRounds, int mapId,
            LegacyOpeningFpsReplay replay, LegacyOpeningFpsScorecard statistics) =>
            // Original CfgFpsMap assigns IDs 1–5, including Train at 4.
            mapId is >= 1 and <= 5 && IsFinishedFpsScore(playerRounds, opponentRounds) &&
            (replay == null || replay.Matches(fixture, seed, mapId)) &&
            (statistics == null || statistics.Matches(fixture, playerRounds, opponentRounds, replay)) &&
            fpsPlayerResults.TryAdd(fixture, new LegacyOpeningFpsMatchResult(fixture, seed, playerRounds, opponentRounds, mapId, replay, statistics));

        private static bool IsFinishedFpsScore(int first, int second)
        {
            int winner = Math.Max(first, second);
            int loser = Math.Min(first, second);
            if (winner == 16)
                return loser is >= 0 and <= 14;
            return winner >= 19 && (winner - 16) % 3 == 0 && loser >= winner - 4 && loser <= winner - 2;
        }

        internal SavedFpsMatch[] CaptureFpsMatches(DateTime day) => fpsPlayerResults.Values
            .Where(result => result.Fixture.Date.Date <= day.Date).OrderBy(result => result.Fixture.Date)
            .Select(result => new SavedFpsMatch(result)).ToArray();

        internal void RestoreFpsMatches(SavedFpsMatch[] results, DateTime day)
        {
            AdvanceFpsAiMatchesThrough(day);
            foreach (var saved in results ?? Array.Empty<SavedFpsMatch>())
            {
                var fixture = FindScheduledPlayerFixture(new DateTime(saved.fixtureTicks), saved.season, saved.match);
                int mapId = saved.mapId == 0 ? OriginalFpsTrainMapId : saved.mapId;
                // Saves predating FPS result mail must not receive a second batch of historical letters.
                if (fixture == null || fixture.Date.Date > day.Date || fixture.Team1Id != saved.first || fixture.Team2Id != saved.second ||
                    !TryStoreFpsMatch(fixture, saved.seed, saved.firstRounds, saved.secondRounds, mapId,
                        saved.replay?.Restore(saved.seed, mapId), saved.statistics?.Restore()))
                    throw new InvalidDataException("The saved FPS result is invalid or has no matching fixture.");
            }
        }

        private int AdvanceFpsAiMatchesThrough(DateTime day)
        {
            int count = 0;
            foreach (var fixture in RegularFixtures)
            {
                if (fixture.Date.Date > day.Date)
                    break;
                if (!IsAiFixture(fixture) || fpsAiWinners.ContainsKey(fixture))
                    continue;

                var previous = UnityRandom.state;
                int winner;
                try
                {
                    // EMMatch.EndAIMatch rolls the two starting lineups' aggregate abilities to the fourth power.
                    UnityRandom.InitState(unchecked((unitySeed * 397 ^ fixture.SeasonId ^ (fixture.MatchId + 1)) & int.MaxValue));
                    float first = AiStrength(ResolveFixtureClub(fixture.ScheduledClub1Id), fixture.Date);
                    float second = AiStrength(ResolveFixtureClub(fixture.ScheduledClub2Id), fixture.Date);
                    int winnerClub = UnityRandom.Range(0f, first + second) < first ? fixture.ScheduledClub1Id : fixture.ScheduledClub2Id;
                    winner = ResolveFixtureClub(winnerClub).Id;
                }
                finally
                {
                    UnityRandom.state = previous;
                }
                fpsAiWinners.Add(fixture, winner);
                count++;
            }
            return count;
        }
    }
}
