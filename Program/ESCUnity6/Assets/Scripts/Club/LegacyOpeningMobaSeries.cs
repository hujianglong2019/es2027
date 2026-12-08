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

        internal (int Blue, int Red) GetMobaSeriesScore(PlayerFixture fixture)
        {
            var games = GetMobaGames(fixture);
            int blue = games.Count(game => game.WinnerSide == 0);
            return (blue, games.Count - blue);
        }

        internal int GetNextMobaGameNumber(PlayerFixture fixture) => GetMobaGames(fixture).Count + 1;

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
