using System;
using System.IO;
using System.Linq;
using Original = ESportsClub.Club.LegacyOriginalManager;
using Kda = ESportsClub.Club.LegacyOpeningAiMatchResult.MemberKda;
using Win = ESportsClub.Club.LegacyOpeningAiMatchResult.WinType;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        internal sealed partial class OpeningCup
        {
            private bool originalResults;

            // Reuse the registered entrants and actual scores. Replaying the fixtures through
            // the normal settlement path would grant the same money and experience twice.
            private void RestoreFinishedCup(Original.Cup source)
            {
                if (source.results == null || source.results.Length is < 1 or > 1024 ||
                    source.results.Any(game => game == null) ||
                    source.results.Select(game => game.number).Distinct().Count() != source.results.Length ||
                    LastDay.Ticks > league.OriginalManager.day || league.GameType != LegacyOpeningConfig.Game.MOBA)
                    throw new InvalidDataException("Invalid finished tournament.");
                var games = source.results.ToDictionary(game => game.number);
                int Club(LeagueTeam team) => team.Id == league.PlayerTeam.Id ? 0 : team.ClubId;
                void Apply(Match match)
                {
                    var fixture = match.Fixture;
                    if (!games.Remove(fixture.MatchId, out var game) || game.phase != 5 ||
                        game.date != fixture.Date.Date.Ticks || (uint)game.first >= source.clubs.Length ||
                        (uint)game.second >= source.clubs.Length || game.first == game.second ||
                        game.score?.Length != 2 || game.score.Any(score => score < 0) ||
                        game.score.Max() != fixture.MatchType / 2 + 1 || game.score.Sum() > fixture.MatchType)
                        throw new InvalidDataException($"Incomplete cup {Id} match {fixture.MatchId}.");

                    int first = source.clubs[game.first], second = source.clubs[game.second];
                    if (match.Player != null)
                    {
                        bool home = match.First.Id == league.PlayerTeam.Id;
                        var opponent = home ? match.Second : match.First;
                        if (first != 0 || (!home && match.Second.Id != league.PlayerTeam.Id) || second != Club(opponent))
                            throw new InvalidDataException($"Original opponent changed in cup {Id}, match {fixture.MatchId}.");
                        league.RestoreOriginalMobaGame(match.Player, game);
                        match.OriginalGame = game;
                        return;
                    }
                    if (first != Club(match.First) || second != Club(match.Second))
                        throw new InvalidDataException($"Original AI draw changed in cup {Id}, match {fixture.MatchId}.");
                    Kda[] Side(LeagueTeam team, Original.Performance[] rows)
                    {
                        if (rows?.Length != LegacyOpeningMobaTactics.StarterCount ||
                            rows.Any(row => row == null || row.kills < 0 || row.deaths < 0 || row.assists < 0))
                            throw new InvalidDataException("Missing original cup result lineup.");
                        return rows.Select((row, index) => new Kda(team.Members[index].Id,
                            row.kills, row.deaths, row.assists)).ToArray();
                    }
                    match.AiResult = new LegacyOpeningAiMatchResult(fixture, game.score[0] > game.score[1] ? 0 : 1,
                        (Win)game.winType, Side(match.First, game.one), Side(match.Second, game.two), game.score.Min());
                }

                if (groupStage != null)
                    foreach (var match in groupStage.Matches)
                        Apply(match);
                for (int round = 0; round < bracket.Length; round++)
                {
                    if (bracket[round] == null)
                    {
                        var winners = round == 0 ? groupStage.SeedPlayoffs(this) :
                            bracket[round - 1].Select(match => match.Winner(league)).ToArray();
                        var pairs = Pair(round, winners);
                        // Preserve the original seeding, including ties in the per-team rating.
                        var byClub = winners.ToDictionary(Club);
                        var order = pairs.SelectMany(match =>
                        {
                            if (!games.TryGetValue(match.Fixture.MatchId, out var game) ||
                                (uint)game.first >= source.clubs.Length || (uint)game.second >= source.clubs.Length ||
                                !byClub.Remove(source.clubs[game.first], out var first) ||
                                !byClub.Remove(source.clubs[game.second], out var second))
                                throw new InvalidDataException($"Invalid qualifying clubs for cup {Id}.");
                            return new[] { first, second };
                        }).ToArray();
                        bracket[round] = Pair(round, order);
                    }
                    foreach (var match in bracket[round])
                        Apply(match);
                }
                if (games.Count != 0 || !Completed)
                    throw new InvalidDataException($"The original cup {Id} has unaccounted results.");
                originalResults = true;
            }
        }
    }
}
