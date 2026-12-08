using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private sealed class WinterExchange
        {
            internal int LowerLeagueId;
            internal PromotionExchange Direct;
            internal LegacyRegularSchedule.Fixture Playoff;
            internal PlayerFixture PlayerMatch;
            internal LegacyOpeningAiMatchResult AiResult;
        }

        private Dictionary<int, WinterExchange> winterExchanges;

        public DateTime WinterSeasonStartDate => new(OpeningDate.Year + 1, 1, 1);

        internal DateTime? GetSummerSeasonEndDate(DateTime day)
        {
            var schedule = GetNextSeasonFixtures(day);
            return schedule.Count == 0 ? null : schedule[^1].Date.Date.AddDays(1);
        }

        internal DateTime? GetWinterPlayoffDate(DateTime day) =>
            GetSummerSeasonEndDate(day) is { } end && day.Date >= end
                ? GetWinterExchanges()?.Values.First().Playoff.Date : null;

        internal PlayerFixture GetWinterPlayoff() =>
            GetWinterExchanges()?.Values.Select(exchange => exchange.PlayerMatch).SingleOrDefault(match => match != null);

        public NextSeasonMembership? GetWinterMembership(DateTime day)
        {
            if (GetSummerSeasonEndDate(day) is not { } close || day.Date < close || GetWinterExchanges() is not { } exchanges)
                return null;

            int summerLeague = GetNextSeasonFixtures(day)[0].SeasonId % 1000;
            int playerSlot = PlayerTeam.OriginalSlotClubId;
            foreach (var pair in exchanges)
            {
                var direct = pair.Value.Direct;
                if (direct.LowerClubId == playerSlot)
                    return new NextSeasonMembership(pair.Key, direct.UpperClubId, WinterSeasonStartDate);
                if (direct.UpperClubId == playerSlot)
                    return new NextSeasonMembership(pair.Value.LowerLeagueId, direct.LowerClubId, WinterSeasonStartDate);

                if (pair.Value.PlayerMatch is not { } playoff)
                    continue;
                if (day.Date < playoff.Date.Date || !matchResults.TryGetValue(playoff, out var result))
                    return null;

                bool playerWon = result.WinnerTeamId == PlayerTeam.Id;
                if (playerWon != playoff.IsRelegationPlayoff)
                {
                    int newLeague = playoff.IsRelegationPlayoff ? pair.Value.LowerLeagueId : pair.Key;
                    int opponent = GetMatchTeam(playoff.Team2Id).OriginalSlotClubId;
                    return new NextSeasonMembership(newLeague, opponent, WinterSeasonStartDate);
                }
            }

            return new NextSeasonMembership(summerLeague, 0, WinterSeasonStartDate);
        }

        internal IReadOnlyList<PromotionExchange> GetWinterPromotionExchanges(int upperLeagueId, DateTime day)
        {
            if (GetWinterPlayoffDate(day) is null || !winterExchanges.TryGetValue(upperLeagueId, out var exchange) ||
                day.Date < exchange.Playoff.Date.Date)
                return Array.Empty<PromotionExchange>();

            bool lowerWon;
            if (exchange.PlayerMatch is { } match)
            {
                if (!matchResults.TryGetValue(match, out var result))
                    return Array.Empty<PromotionExchange>();
                lowerWon = (result.WinnerTeamId == PlayerTeam.Id) != match.IsRelegationPlayoff;
            }
            else
            {
                exchange.AiResult ??= SimulateAiMatch(exchange.Playoff);
                lowerWon = exchange.AiResult.WinnerSide == 1;
            }

            if (!lowerWon)
                return new[] { exchange.Direct };
            var lower = ResolveFixtureClub(exchange.Playoff.ScheduledClub2Id);
            var upper = ResolveFixtureClub(exchange.Playoff.ScheduledClub1Id);
            return new[] { exchange.Direct, new PromotionExchange(lower, upper, true) };
        }

        internal void AdvanceWinterPromotionThrough(DateTime day)
        {
            if (GetWinterPlayoffDate(day) is not { } playoff || day.Date < playoff.Date)
                return;
            foreach (int leagueId in winterExchanges.Keys)
                GetWinterPromotionExchanges(leagueId, day);
        }

        internal LegacyOpeningAiMatchResult.Saved[] CaptureWinterPlayoffs(DateTime day) =>
            winterExchanges?.Values.Where(exchange => exchange.AiResult != null && exchange.Playoff.Date.Date <= day.Date)
                .Select(exchange => new LegacyOpeningAiMatchResult.Saved(exchange.AiResult)).ToArray();

        internal void RestoreWinterPlayoffs(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day)
        {
            if (saved is { Length: > 0 })
            {
                if (GetWinterPlayoffDate(day) is not { } playoff || day.Date < playoff.Date)
                    throw new InvalidDataException("The saved winter playoffs precede their scheduled date.");
                foreach (var record in saved)
                {
                    if (!winterExchanges.TryGetValue(record.seasonId % 1000, out var exchange) ||
                        exchange.PlayerMatch != null || exchange.AiResult != null)
                        throw new InvalidDataException("The saved winter playoff has no eligible AI matchup.");
                    exchange.AiResult = record.Restore(exchange.Playoff);
                }
            }
            AdvanceWinterPromotionThrough(day);
        }

        private Dictionary<int, WinterExchange> GetWinterExchanges()
        {
            if (winterExchanges != null)
                return winterExchanges;

            var summer = GetNextSeasonFixtures(NextSeasonStartDate);
            if (summer.Count == 0)
                return null;
            var close = summer[^1].Date.Date.AddDays(1);
            if (GetStandings(close).SettledMatches != summer.Count)
                return null;

            var divisions = new[] { config, GetMiddleRoster().Config, GetTopRoster().Config };
            var schedules = divisions.Select(division => GetSummerRegularFixtures(division.LeagueId, close)).ToArray();
            var tables = divisions.Select(division => GetSummerStandings(division.LeagueId, close)).ToArray();
            if (tables.Where((table, i) => table.SettledMatches != schedules[i].Count).Any())
                return null;

            var exchanges = new Dictionary<int, WinterExchange>();
            for (int i = 0; i < divisions.Length - 1; i++)
            {
                var lower = divisions[i];
                var upper = divisions[i + 1];
                var lowerTable = tables[i];
                var upperTable = tables[i + 1];
                var upperSchedule = schedules[i + 1];
                LeagueTeam AtRank(LegacyOpeningStandings table, IReadOnlyList<int> ranks) =>
                    GetMatchTeam(table.Rows[ranks.Single() - 1].TeamId);
                var upperDirect = AtRank(upperTable, upper.DirectRelegationRanks);
                var lowerDirect = AtRank(lowerTable, lower.DirectPromotionRanks);
                var upperPlayoff = AtRank(upperTable, upper.RelegationPlayoffRanks);
                var lowerPlayoff = AtRank(lowerTable, lower.PromotionPlayoffRanks);
                var date = upperSchedule[^1].Date.AddDays(upper.RelegationRoundGaps.Single());
                var fixture = new LegacyRegularSchedule.Fixture(upperTable.SeasonId, upperSchedule.Count, 0,
                    upper.RelegationPlayoffRanks.Single() - 1, lower.PromotionPlayoffRanks.Single() - 1,
                    upperPlayoff.OriginalSlotClubId, lowerPlayoff.OriginalSlotClubId, upper.RelegationMatchType, date);
                var exchange = new WinterExchange { LowerLeagueId = lower.LeagueId, Direct = new PromotionExchange(lowerDirect, upperDirect, false), Playoff = fixture };
                if (upperPlayoff.Id == PlayerTeam.Id || lowerPlayoff.Id == PlayerTeam.Id)
                {
                    bool defending = upperPlayoff.Id == PlayerTeam.Id;
                    var opponent = defending ? lowerPlayoff : upperPlayoff;
                    exchange.PlayerMatch = new PlayerFixture(date, PlayerTeam.Id, opponent.Id, fixture.MatchType,
                        upper.LeagueId, fixture.SeasonId, fixture.MatchId, isRelegationPlayoff: defending);
                }
                exchanges.Add(upper.LeagueId, exchange);
            }
            return winterExchanges = exchanges;
        }
    }
}
