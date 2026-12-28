using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private sealed class SeasonExchange
        {
            internal int LowerLeagueId;
            internal PromotionExchange Direct;
            internal LegacyRegularSchedule.Fixture Playoff;
            internal PlayerFixture PlayerMatch;
            internal LegacyOpeningAiMatchResult AiResult;
        }

        private Dictionary<int, SeasonExchange> winterExchanges;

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
            return GetPostseasonMembership(exchanges, summerLeague, WinterSeasonStartDate, day);
        }

        private NextSeasonMembership? GetPostseasonMembership(Dictionary<int, SeasonExchange> exchanges,
            int currentLeague, DateTime nextStart, DateTime day)
        {
            int playerSlot = PlayerTeam.OriginalSlotClubId;
            foreach (var pair in exchanges)
            {
                var direct = pair.Value.Direct;
                if (direct.LowerClubId == playerSlot)
                    return new NextSeasonMembership(pair.Key, direct.UpperClubId, nextStart);
                if (direct.UpperClubId == playerSlot)
                    return new NextSeasonMembership(pair.Value.LowerLeagueId, direct.LowerClubId, nextStart);

                if (pair.Value.PlayerMatch is not { } playoff)
                    continue;
                if (day.Date < playoff.Date.Date || OpeningPromotionWinner(playoff) is not { } winner)
                    return null;

                bool playerWon = winner == PlayerTeam.Id;
                if (playerWon != playoff.IsRelegationPlayoff)
                {
                    int newLeague = playoff.IsRelegationPlayoff ? pair.Value.LowerLeagueId : pair.Key;
                    int opponent = GetMatchTeam(playoff.Team2Id).OriginalSlotClubId;
                    return new NextSeasonMembership(newLeague, opponent, nextStart);
                }
            }

            return new NextSeasonMembership(currentLeague, 0, nextStart);
        }

        internal IReadOnlyList<PromotionExchange> GetWinterPromotionExchanges(int upperLeagueId, DateTime day) =>
            GetCompletedPromotionExchanges(GetWinterPlayoffDate(day).HasValue ? winterExchanges : null, upperLeagueId, day);

        private IReadOnlyList<PromotionExchange> GetCompletedPromotionExchanges(
            Dictionary<int, SeasonExchange> exchanges, int upperLeagueId, DateTime day)
        {
            if (exchanges == null || !exchanges.TryGetValue(upperLeagueId, out var exchange) ||
                day.Date < exchange.Playoff.Date.Date)
                return Array.Empty<PromotionExchange>();

            bool lowerWon;
            if (exchange.PlayerMatch is { } match)
            {
                if (OpeningPromotionWinner(match) is not { } winner)
                    return Array.Empty<PromotionExchange>();
                lowerWon = (winner == PlayerTeam.Id) != match.IsRelegationPlayoff;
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

        internal void AdvanceWinterPromotionThrough(DateTime day) =>
            AdvanceDomesticPlayoffs(GetWinterPlayoffDate(day).HasValue ? winterExchanges : null, day);

        private void AdvanceDomesticPlayoffs(Dictionary<int, SeasonExchange> exchanges, DateTime day)
        {
            if (exchanges == null)
                return;
            foreach (int leagueId in exchanges.Keys)
                GetCompletedPromotionExchanges(exchanges, leagueId, day);
        }

        internal LegacyOpeningAiMatchResult.Saved[] CaptureWinterPlayoffs(DateTime day) =>
            CaptureDomesticPlayoffs(winterExchanges, day);

        private LegacyOpeningAiMatchResult.Saved[] CaptureDomesticPlayoffs(
            Dictionary<int, SeasonExchange> exchanges, DateTime day) =>
            exchanges?.Values.Where(exchange => exchange.AiResult != null && exchange.Playoff.Date.Date <= day.Date &&
                ArchivedDivision(exchange.Playoff.SeasonId) == null)
                .Select(exchange => new LegacyOpeningAiMatchResult.Saved(exchange.AiResult)).ToArray();

        internal void RestoreWinterPlayoffs(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day) =>
            RestoreDomesticPlayoffs(GetWinterPlayoffDate(day).HasValue ? winterExchanges : null, saved, day);

        private void RestoreDomesticPlayoffs(Dictionary<int, SeasonExchange> exchanges,
            LegacyOpeningAiMatchResult.Saved[] saved, DateTime day)
        {
            if (saved is { Length: > 0 })
            {
                if (exchanges == null)
                    throw new InvalidDataException("The saved playoffs have no completed regular season.");
                foreach (var record in saved)
                {
                    if (!exchanges.TryGetValue(record.seasonId % 1000, out var exchange) || day.Date < exchange.Playoff.Date.Date ||
                        exchange.PlayerMatch != null || exchange.AiResult != null)
                        throw new InvalidDataException("The saved playoff has no eligible AI matchup on this date.");
                    exchange.AiResult = record.Restore(exchange.Playoff);
                }
            }
            AdvanceDomesticPlayoffs(exchanges, day);
        }

        private Dictionary<int, SeasonExchange> GetWinterExchanges()
        {
            if (winterExchanges != null)
                return winterExchanges;

            var summer = GetNextSeasonFixtures(NextSeasonStartDate);
            if (summer.Count == 0)
                return null;
            var close = summer[^1].Date.Date.AddDays(1);
            return winterExchanges = BuildDomesticPlayoffs(GetSummerRegularFixtures, close);
        }

        private Dictionary<int, SeasonExchange> BuildDomesticPlayoffs(
            Func<int, DateTime, IReadOnlyList<LegacyRegularSchedule.Fixture>> getSchedule, DateTime close)
        {
            var divisions = new[] { config, GetMiddleRoster().Config, GetTopRoster().Config };
            var schedules = divisions.Select(division => getSchedule(division.LeagueId, close)).ToArray();
            if (schedules.Any(schedule => schedule.Count == 0))
                return null;
            var tables = schedules.Select(schedule => CalculateStandings(schedule, close)).ToArray();
            if (tables.Where((table, i) => table.SettledMatches != schedules[i].Count).Any())
                return null;

            var exchanges = new Dictionary<int, SeasonExchange>();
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
                var exchange = new SeasonExchange { LowerLeagueId = lower.LeagueId, Direct = new PromotionExchange(lowerDirect, upperDirect, false), Playoff = fixture };
                if (upperPlayoff.Id == PlayerTeam.Id || lowerPlayoff.Id == PlayerTeam.Id)
                {
                    bool defending = upperPlayoff.Id == PlayerTeam.Id;
                    var opponent = defending ? lowerPlayoff : upperPlayoff;
                    exchange.PlayerMatch = new PlayerFixture(date, PlayerTeam.Id, opponent.Id, fixture.MatchType,
                        upper.LeagueId, fixture.SeasonId, fixture.MatchId, isRelegationPlayoff: defending);
                }
                exchanges.Add(upper.LeagueId, exchange);
            }
            return exchanges;
        }
    }
}
