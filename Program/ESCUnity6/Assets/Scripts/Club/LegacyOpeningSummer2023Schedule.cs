using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private readonly Dictionary<int, IReadOnlyList<LegacyRegularSchedule.Fixture>> summer2023Schedules = new();
        private IReadOnlyDictionary<DateTime, PlayerFixture> summer2023PlayerFixtures;
        private Dictionary<int, SeasonExchange> summer2023Exchanges;
        private NextSeasonMembership? confirmedSummer2023Membership;

        public DateTime Summer2023StartDate => End2023SpringCalendarDate.AddDays(1);
        internal DateTime End2023CalendarDate => new(Summer2023StartDate.Year, 12, 31);

        public NextSeasonMembership? GetSummer2023Membership(DateTime day)
        {
            bool effective = day.Date >= Summer2023StartDate;
            if (effective && confirmedSummer2023Membership.HasValue)
                return confirmedSummer2023Membership;
            if (GetSpring2023Exchanges(day) is not { } exchanges)
                return null;
            int currentLeague = GetSpring2023ActiveFixtures(day)[0].SeasonId % 1000;
            var membership = GetPostseasonMembership(exchanges, currentLeague, Summer2023StartDate, day);
            if (effective && membership.HasValue)
                confirmedSummer2023Membership = membership;
            return membership;
        }

        public IReadOnlyList<LegacyRegularSchedule.Fixture> GetSummer2023Fixtures(int leagueId, DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            if (day.Date < Summer2023StartDate)
                return Array.Empty<LegacyRegularSchedule.Fixture>();
            if (summer2023Schedules.TryGetValue(leagueId, out var schedule))
                return schedule;

            var middle = GetMiddleRoster().Config;
            var lower = GetSpring2023PromotionExchanges(middle.LeagueId, day);
            var upper = GetSpring2023PromotionExchanges(middle.HigherLeagueId, day);
            if (lower.Count == 0 || upper.Count == 0)
                return Array.Empty<LegacyRegularSchedule.Fixture>();

            schedule = BuildExchangedSeason(leagueId, Summer2023StartDate, GetSpring2023Fixtures, lower, upper);
            summer2023Schedules.Add(leagueId, schedule);
            return schedule;
        }

        public LegacyOpeningStandings GetSummer2023Standings(int leagueId, DateTime day)
        {
            var schedule = GetSummer2023Fixtures(leagueId, day);
            return schedule.Count > 0 ? CalculateStandings(schedule, day.Date) : null;
        }

        private IReadOnlyList<LegacyRegularSchedule.Fixture> GetSummer2023ActiveFixtures(DateTime day) =>
            day.Date >= Summer2023StartDate && GetSummer2023Membership(day) is { } membership
                ? GetSummer2023Fixtures(membership.LeagueId, day)
                : Array.Empty<LegacyRegularSchedule.Fixture>();

        internal PlayerFixture GetSummer2023PlayerFixture(DateTime day)
        {
            var schedule = GetSummer2023ActiveFixtures(day);
            if (schedule.Count == 0)
                return null;
            summer2023PlayerFixtures ??= IndexPlayerFixtures(schedule, PlayerTeam.OriginalSlotClubId, Array.Empty<FriendlyFixture>());
            return summer2023PlayerFixtures.TryGetValue(day.Date, out var fixture) ? fixture : null;
        }

        internal DateTime? GetSummer2023EndDate(DateTime day)
        {
            var schedule = GetSummer2023ActiveFixtures(day);
            return schedule.Count > 0 ? schedule[^1].Date.Date.AddDays(1) : null;
        }

        private IEnumerable<IReadOnlyList<LegacyRegularSchedule.Fixture>> GetSummer2023WorldSchedules(DateTime day) =>
            GetDomesticRegularSchedules(GetSummer2023Fixtures, day);

        internal DateTime? GetSummer2023PlayoffDate(DateTime day) =>
            GetSummer2023Exchanges(day)?.Values.First().Playoff.Date;

        internal PlayerFixture GetSummer2023Playoff() =>
            GetDomesticPlayerPlayoff(GetSummer2023Exchanges(End2023CalendarDate));

        internal IReadOnlyList<PromotionExchange> GetSummer2023PromotionExchanges(int upperLeagueId, DateTime day) =>
            GetCompletedPromotionExchanges(GetSummer2023Exchanges(day), upperLeagueId, day);

        private void AdvanceSummer2023PromotionThrough(DateTime day) =>
            AdvanceDomesticPlayoffs(GetSummer2023Exchanges(day), day);

        internal LegacyOpeningAiMatchResult.Saved[] CaptureSummer2023Playoffs(DateTime day) =>
            CaptureDomesticPlayoffs(summer2023Exchanges, day);

        internal void RestoreSummer2023Playoffs(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day) =>
            RestoreDomesticPlayoffs(GetSummer2023Exchanges(day), saved, day);

        private Dictionary<int, SeasonExchange> GetSummer2023Exchanges(DateTime day) =>
            ResolveDomesticPlayoffs(day, GetSummer2023EndDate(day), GetSummer2023Fixtures, ref summer2023Exchanges);
    }
}
