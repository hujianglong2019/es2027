using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private readonly Dictionary<PlayerFixture, List<LegacyOpeningMobaResult>> seriesGames = new();

        internal static bool SupportsMobaSeries(int bestOf) => bestOf is 1 or 3 or 5;

        public IReadOnlyList<LegacyOpeningMobaResult> GetMobaGames(PlayerFixture fixture)
        {
            RequireStage(OpeningStage.Confirmed);
            if (fixture == null)
                throw new ArgumentNullException(nameof(fixture));
            if (seriesGames.TryGetValue(fixture, out var games))
                return games.AsReadOnly();
            return matchResults.TryGetValue(fixture, out var single) ? new[] { single } : Array.Empty<LegacyOpeningMobaResult>();
        }

        internal LegacyOpeningMobaResult GetLatestMobaGame(PlayerFixture fixture)
        {
            var games = GetMobaGames(fixture);
            return games.Count == 0 ? null : games[^1];
        }

        internal (int Blue, int Red) GetMobaSeriesScore(PlayerFixture fixture) =>
            GetMobaScoreThrough(fixture, int.MaxValue);

        internal (int Blue, int Red) GetMobaScoreThrough(PlayerFixture fixture, int gameNumber)
        {
            var games = GetMobaGames(fixture);
            int played = Math.Clamp(gameNumber, 0, games.Count);
            int blue = 0;
            for (int i = 0; i < played; i++)
                if (games[i].WinnerSide == 0)
                    blue++;
            return (blue, played - blue);
        }

        internal int GetNextMobaGameNumber(PlayerFixture fixture) => GetMobaGames(fixture).Count + 1;

        internal IEnumerable<LegacyOpeningMobaResult> GetMobaPregameReports(PlayerFixture fixture)
        {
            // Keep the current series separate from EMTeam's completed regular-season history.
            if (!matchResults.ContainsKey(fixture))
                foreach (var game in GetMobaGames(fixture).Reverse())
                    yield return game;

            // EMCompetitionMatch adds only regular fixtures. UIPerGameOverviewMoba
            // filters by opponent after EMTeam applies the team-wide 50-match limit.
            var recent = matchResults.Keys
                .Where(match => match.RegularFixture.HasValue && match.Date < fixture.Date)
                .OrderByDescending(match => match.Date).Take(50);
            foreach (var match in recent)
                if (match.Team1Id == fixture.Team1Id && match.Team2Id == fixture.Team2Id)
                    yield return matchResults[match];
        }

        internal IEnumerable<(int Game, string Name, int Rank, float Amount, string Mood)> MobaMoraleRows(PlayerFixture fixture)
        {
            if (GetMobaResult(fixture)?.MatchMorale is not { Length: > 0 } receipt)
                yield break;
            // Resolve identities from the historical lineup, even after a transfer or retirement.
            var entries = receipt.ToDictionary(row => row.memberId);
            var ranks = MatchFollowerRanks(fixture);
            foreach (var game in GetMobaGames(fixture))
                foreach (var player in game.Statistics.Player)
                    if (entries.Remove(player.MemberId, out var entry))
                        yield return (game.GameNumber, player.Nickname, ranks[player.MemberId], entry.amount, entry.MoodText);
        }

        private bool RecordMobaGame(LegacyOpeningMobaResult game)
        {
            var fixture = game.Fixture;
            if (matchResults.ContainsKey(fixture) || game.GameNumber != GetNextMobaGameNumber(fixture))
                return false;
            if (fixture.BestOf == 1)
                return matchResults.TryAdd(fixture, game);

            if (!seriesGames.TryGetValue(fixture, out var games))
                seriesGames.Add(fixture, games = new List<LegacyOpeningMobaResult>(fixture.BestOf));
            games.Add(game);

            int winsNeeded = fixture.BestOf / 2 + 1;
            if (games.Count(result => result.WinnerSide == game.WinnerSide) == winsNeeded)
                matchResults.Add(fixture, game);
            return true;
        }

        internal IEnumerable<LegacyOpeningMobaResult> CaptureMobaResults() =>
            matchResults.Values.Where(result => result.Fixture.BestOf == 1)
                .Concat(seriesGames.Values.SelectMany(games => games))
                .OrderBy(result => result.Fixture.Date)
                .ThenBy(result => result.Fixture.IsCup)
                .ThenBy(result => result.Fixture.SeasonId)
                .ThenBy(result => result.Fixture.MatchId)
                .ThenBy(result => result.GameNumber);
    }
}
