using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private readonly Dictionary<int, IReadOnlyList<LegacyRegularSchedule.Fixture>> summer2020Schedules = new();
        private IReadOnlyDictionary<DateTime, PlayerFixture> summer2020PlayerFixtures;
        private Dictionary<int, SeasonExchange> summer2020Exchanges;

        public DateTime Summer2020StartDate => End2020SpringCalendarDate.AddDays(1);
        internal DateTime End2020CalendarDate => new(Summer2020StartDate.Year, 12, 31);

        public NextSeasonMembership? GetSummer2020Membership(DateTime day)
        {
            if (GetSpring2020Exchanges(day) is not { } exchanges)
                return null;
            int currentLeague = GetSpring2020ActiveFixtures(day)[0].SeasonId % 1000;
            return GetPostseasonMembership(exchanges, currentLeague, Summer2020StartDate, day);
        }

        public IReadOnlyList<LegacyRegularSchedule.Fixture> GetSummer2020Fixtures(int leagueId, DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            if (day.Date < Summer2020StartDate)
                return Array.Empty<LegacyRegularSchedule.Fixture>();
            if (summer2020Schedules.TryGetValue(leagueId, out var schedule))
                return schedule;

            var middle = GetMiddleRoster().Config;
            var lower = GetSpring2020PromotionExchanges(middle.LeagueId, day);
            var upper = GetSpring2020PromotionExchanges(middle.HigherLeagueId, day);
            if (lower.Count == 0 || upper.Count == 0)
                return Array.Empty<LegacyRegularSchedule.Fixture>();

            schedule = BuildExchangedSeason(leagueId, Summer2020StartDate, GetSpring2020Fixtures, lower, upper);
            summer2020Schedules.Add(leagueId, schedule);
            return schedule;
        }

        public LegacyOpeningStandings GetSummer2020Standings(int leagueId, DateTime day)
        {
            var schedule = GetSummer2020Fixtures(leagueId, day);
            return schedule.Count > 0 ? CalculateStandings(schedule, day.Date) : null;
        }

        private IReadOnlyList<LegacyRegularSchedule.Fixture> GetSummer2020ActiveFixtures(DateTime day) =>
            day.Date >= Summer2020StartDate && GetSummer2020Membership(day) is { } membership
                ? GetSummer2020Fixtures(membership.LeagueId, day)
                : Array.Empty<LegacyRegularSchedule.Fixture>();

        internal PlayerFixture GetSummer2020PlayerFixture(DateTime day)
        {
            var schedule = GetSummer2020ActiveFixtures(day);
            if (schedule.Count == 0)
                return null;
            summer2020PlayerFixtures ??= IndexPlayerFixtures(schedule, PlayerTeam.OriginalSlotClubId, Array.Empty<FriendlyFixture>());
            return summer2020PlayerFixtures.TryGetValue(day.Date, out var fixture) ? fixture : null;
        }

        internal DateTime? GetSummer2020EndDate(DateTime day)
        {
            var schedule = GetSummer2020ActiveFixtures(day);
            return schedule.Count > 0 ? schedule[^1].Date.Date.AddDays(1) : null;
        }

        private IEnumerable<IReadOnlyList<LegacyRegularSchedule.Fixture>> GetSummer2020WorldSchedules(DateTime day) =>
            GetDomesticRegularSchedules(GetSummer2020Fixtures, day);

        internal DateTime? GetSummer2020PlayoffDate(DateTime day) =>
            GetSummer2020Exchanges(day)?.Values.First().Playoff.Date;

        internal PlayerFixture GetSummer2020Playoff() =>
            GetDomesticPlayerPlayoff(GetSummer2020Exchanges(End2020CalendarDate));

        internal IReadOnlyList<PromotionExchange> GetSummer2020PromotionExchanges(int upperLeagueId, DateTime day) =>
            GetCompletedPromotionExchanges(GetSummer2020Exchanges(day), upperLeagueId, day);

        private void AdvanceSummer2020PromotionThrough(DateTime day) =>
            AdvanceDomesticPlayoffs(GetSummer2020Exchanges(day), day);

        internal LegacyOpeningAiMatchResult.Saved[] CaptureSummer2020Playoffs(DateTime day) =>
            CaptureDomesticPlayoffs(summer2020Exchanges, day);

        internal void RestoreSummer2020Playoffs(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day) =>
            RestoreDomesticPlayoffs(GetSummer2020Exchanges(day), saved, day);

        private Dictionary<int, SeasonExchange> GetSummer2020Exchanges(DateTime day) =>
            ResolveDomesticPlayoffs(day, GetSummer2020EndDate(day), GetSummer2020Fixtures, ref summer2020Exchanges);
    }
}
