using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private readonly Dictionary<int, IReadOnlyList<LegacyRegularSchedule.Fixture>> summer2021Schedules = new();
        private IReadOnlyDictionary<DateTime, PlayerFixture> summer2021PlayerFixtures;
        private Dictionary<int, SeasonExchange> summer2021Exchanges;
        private NextSeasonMembership? confirmedSummer2021Membership;

        public DateTime Summer2021StartDate => End2021SpringCalendarDate.AddDays(1);
        internal DateTime End2021CalendarDate => new(Summer2021StartDate.Year, 12, 31);

        public NextSeasonMembership? GetSummer2021Membership(DateTime day)
        {
            bool effective = day.Date >= Summer2021StartDate;
            if (effective && confirmedSummer2021Membership.HasValue)
                return confirmedSummer2021Membership;
            if (GetSpring2021Exchanges(day) is not { } exchanges)
                return null;
            int currentLeague = GetSpring2021ActiveFixtures(day)[0].SeasonId % 1000;
            var membership = GetPostseasonMembership(exchanges, currentLeague, Summer2021StartDate, day);
            if (effective && membership.HasValue)
                confirmedSummer2021Membership = membership;
            return membership;
        }

        public IReadOnlyList<LegacyRegularSchedule.Fixture> GetSummer2021Fixtures(int leagueId, DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            if (day.Date < Summer2021StartDate)
                return Array.Empty<LegacyRegularSchedule.Fixture>();
            if (summer2021Schedules.TryGetValue(leagueId, out var schedule))
                return schedule;

            var middle = GetMiddleRoster().Config;
            var lower = GetSpring2021PromotionExchanges(middle.LeagueId, day);
            var upper = GetSpring2021PromotionExchanges(middle.HigherLeagueId, day);
            if (lower.Count == 0 || upper.Count == 0)
                return Array.Empty<LegacyRegularSchedule.Fixture>();

            schedule = BuildExchangedSeason(leagueId, Summer2021StartDate, GetSpring2021Fixtures, lower, upper);
            summer2021Schedules.Add(leagueId, schedule);
            return schedule;
        }

        public LegacyOpeningStandings GetSummer2021Standings(int leagueId, DateTime day)
        {
            var schedule = GetSummer2021Fixtures(leagueId, day);
            return schedule.Count > 0 ? CalculateStandings(schedule, day.Date) : null;
        }

        private IReadOnlyList<LegacyRegularSchedule.Fixture> GetSummer2021ActiveFixtures(DateTime day) =>
            day.Date >= Summer2021StartDate && GetSummer2021Membership(day) is { } membership
                ? GetSummer2021Fixtures(membership.LeagueId, day)
                : Array.Empty<LegacyRegularSchedule.Fixture>();

        internal PlayerFixture GetSummer2021PlayerFixture(DateTime day)
        {
            var schedule = GetSummer2021ActiveFixtures(day);
            if (schedule.Count == 0)
                return null;
            summer2021PlayerFixtures ??= IndexPlayerFixtures(schedule, PlayerTeam.OriginalSlotClubId, Array.Empty<FriendlyFixture>());
            return summer2021PlayerFixtures.TryGetValue(day.Date, out var fixture) ? fixture : null;
        }

        internal DateTime? GetSummer2021EndDate(DateTime day)
        {
            var schedule = GetSummer2021ActiveFixtures(day);
            return schedule.Count > 0 ? schedule[^1].Date.Date.AddDays(1) : null;
        }

        private IEnumerable<IReadOnlyList<LegacyRegularSchedule.Fixture>> GetSummer2021WorldSchedules(DateTime day) =>
            GetDomesticRegularSchedules(GetSummer2021Fixtures, day);

        internal DateTime? GetSummer2021PlayoffDate(DateTime day) =>
            GetSummer2021Exchanges(day)?.Values.First().Playoff.Date;

        internal PlayerFixture GetSummer2021Playoff() =>
            GetDomesticPlayerPlayoff(GetSummer2021Exchanges(End2021CalendarDate));

        internal IReadOnlyList<PromotionExchange> GetSummer2021PromotionExchanges(int upperLeagueId, DateTime day) =>
            GetCompletedPromotionExchanges(GetSummer2021Exchanges(day), upperLeagueId, day);

        private void AdvanceSummer2021PromotionThrough(DateTime day) =>
            AdvanceDomesticPlayoffs(GetSummer2021Exchanges(day), day);

        internal LegacyOpeningAiMatchResult.Saved[] CaptureSummer2021Playoffs(DateTime day) =>
            CaptureDomesticPlayoffs(summer2021Exchanges, day);

        internal void RestoreSummer2021Playoffs(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day) =>
            RestoreDomesticPlayoffs(GetSummer2021Exchanges(day), saved, day);

        private Dictionary<int, SeasonExchange> GetSummer2021Exchanges(DateTime day) =>
            ResolveDomesticPlayoffs(day, GetSummer2021EndDate(day), GetSummer2021Fixtures, ref summer2021Exchanges);
    }
}
