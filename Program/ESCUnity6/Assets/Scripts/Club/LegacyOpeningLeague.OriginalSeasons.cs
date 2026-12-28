using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Original = ESportsClub.Club.LegacyOriginalManager;
using Fixture = ESportsClub.Club.LegacyRegularSchedule.Fixture;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private Original.Division ArchivedDivision(int season) =>
            OriginalManager?.divisions?.FirstOrDefault(item => item.season == season);

        private void RestoreOriginalSeasons()
        {
            var source = OriginalManager;
            var day = new DateTime(source.day);
            var periods = new[] { OpeningDate, NextSeasonStartDate, WinterSeasonStartDate }
                .Where(start => start <= day).ToArray();
            var ids = new[] { config.LeagueId, GetMiddleRoster().Config.LeagueId, GetTopRoster().Config.LeagueId };
            if (!StartsInHigherLeague || source.history.Length != 0 || source.divisions.Length != periods.Length * ids.Length ||
                source.divisions.Any(x => x == null) || source.divisions.Select(x => x.season).Distinct().Count() != source.divisions.Length)
                throw new InvalidDataException("Invalid original season coverage.");

            // Restore every division before evaluating its playoffs. Otherwise advancing an
            // upper division would simulate the missing matches and change the next lineup.
            foreach (var start in periods)
            {
                DateTime close = default;
                foreach (int id in ids)
                {
                    var fixtures = GetDomesticFixturesOn(id, start);
                    if (fixtures.Count == 0 || ArchivedDivision(fixtures[0].SeasonId) is not { } archive ||
                        archive.regular?.Length != fixtures.Count || archive.clubs?.Length != config.ClubSlots.Count ||
                        archive.ranking?.Length != archive.clubs.Length || archive.playoff == null ||
                        archive.clubs.Distinct().Count() != archive.clubs.Length ||
                        !archive.ranking.OrderBy(n => n).SequenceEqual(archive.clubs.OrderBy(n => n)))
                        throw new InvalidDataException("Incomplete original league schedule.");
                    close = fixtures[^1].Date.Date.AddDays(1);
                    if (close > day)
                        throw new InvalidDataException("Original league is still in progress.");
                    int player = Array.IndexOf(archive.clubs, PlayerClubId);
                    for (int index = 0; index < fixtures.Count; index++)
                    {
                        var fixture = fixtures[index];
                        if (archive.clubs[fixture.Team1Index] != ResolveFixtureClub(fixture.ScheduledClub1Id).ClubId ||
                            archive.clubs[fixture.Team2Index] != ResolveFixtureClub(fixture.ScheduledClub2Id).ClubId ||
                            archive.regular[index]?.number != index)
                            throw new InvalidDataException("Original sign-up slots do not match the prior exchanges.");
                        RestoreOriginalRegular(fixture, archive.regular[index], player);
                    }
                    var table = CalculateStandings(fixtures, close);
                    if (table.SettledMatches != fixtures.Count ||
                        !archive.ranking.SequenceEqual(table.Rows.Select(row => GetMatchTeam(row.TeamId).ClubId)))
                        throw new InvalidDataException("Original league standings do not agree with the results.");
                }

                var playoffs = start == OpeningDate ? GetHigherOpeningPlayoffs(close) :
                    start == NextSeasonStartDate ? GetWinterExchanges() : GetSpring2018Exchanges(close);
                if (playoffs == null || playoffs.Count != 2)
                    throw new InvalidDataException("Incomplete original playoff pairs.");
                foreach (var exchange in playoffs.Values)
                {
                    var match = exchange.Playoff;
                    var archive = ArchivedDivision(match.SeasonId);
                    if (exchange.PlayerMatch != null || archive?.playoff?.Length != 1 ||
                        archive.defender != ResolveFixtureClub(match.ScheduledClub1Id).ClubId ||
                        archive.challenger != ResolveFixtureClub(match.ScheduledClub2Id).ClubId)
                        throw new InvalidDataException("Original playoff clubs do not match the standings.");
                    var record = archive.playoff[0];
                    CheckOriginalScore(record, match, 3);
                    if (record.first != 0 || record.second != 1)
                        throw new InvalidDataException("Invalid original playoff order.");
                    exchange.AiResult = OriginalAiResult(match, record);
                }
            }
            var current = GetActiveRegularFixtures(day);
            if (current.Count == 0 || current[0].SeasonId != source.registeredSeason ||
                current[0].SeasonId % 1000 != source.registeredCompetition ||
                Array.IndexOf(ArchivedDivision(source.registeredSeason).clubs, PlayerClubId) != source.seasonSlot)
                throw new InvalidDataException("Incorrect current season after the original playoffs.");
        }

        private void CheckOriginalScore(Original.Game game, Fixture fixture, int phase)
        {
            if (game == null || game.phase != phase || game.number != fixture.MatchId || game.season != fixture.SeasonId ||
                game.date != fixture.Date.Date.Ticks || game.date > OriginalManager.day || fixture.MatchType != 1 ||
                game.score?.Length != 2 || game.score.Any(score => score is < 0 or > 1) || game.score.Sum() != 1 ||
                game.one?.Length != LegacyOpeningMobaTactics.StarterCount || game.two?.Length != LegacyOpeningMobaTactics.StarterCount)
                throw new InvalidDataException("Unsupported original season result.");
        }

        private void RestoreOriginalRegular(Fixture match, Original.Game game, int playerSlot)
        {
            CheckOriginalScore(game, match, 0);
            bool player = playerSlot >= 0 && game.first == playerSlot;
            if (match.RoundIndex != game.round || game.second == playerSlot ||
                !((match.Team1Index == game.first && match.Team2Index == game.second) ||
                    (player && match.Team2Index == game.first && match.Team1Index == game.second)))
                throw new InvalidDataException("Original match and schedule disagree.");
            if (player)
            {
                var fixture = GetLeagueOrFriendlyFixture(match.Date.Date);
                if (fixture == null || fixture.MatchId != match.MatchId || fixture.SeasonId != match.SeasonId)
                    throw new InvalidDataException("Incomplete original player fixture.");
                RestoreOriginalMobaGame(fixture, game);
            }
            else
                aiMatchResults.Add((match.SeasonId, match.MatchId), OriginalAiResult(match, game));
        }

        private LegacyOpeningAiMatchResult OriginalAiResult(Fixture match, Original.Game game)
        {
            LegacyOpeningAiMatchResult.MemberKda[] Side(int club, Original.Performance[] rows)
            {
                var team = ResolveFixtureClub(club);
                return rows.Select((row, index) => new LegacyOpeningAiMatchResult.MemberKda(
                    team.Members[index].Id, row.kills, row.deaths, row.assists)).ToArray();
            }
            return new LegacyOpeningAiMatchResult(match, game.score[1], (LegacyOpeningAiMatchResult.WinType)game.winType,
                Side(match.ScheduledClub1Id, game.one), Side(match.ScheduledClub2Id, game.two));
        }
    }
}
