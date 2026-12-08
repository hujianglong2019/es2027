using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private readonly Dictionary<int, IReadOnlyList<LegacyRegularSchedule.Fixture>> summer2022Schedules = new();
        private IReadOnlyDictionary<DateTime, PlayerFixture> summer2022PlayerFixtures;
        private Dictionary<int, SeasonExchange> summer2022Exchanges;
        private NextSeasonMembership? confirmedSummer2022Membership;

        public DateTime Summer2022StartDate => End2022SpringCalendarDate.AddDays(1);
        internal DateTime End2022CalendarDate => new(Summer2022StartDate.Year, 12, 31);

        public NextSeasonMembership? GetSummer2022Membership(DateTime day)
        {
            bool effective = day.Date >= Summer2022StartDate;
            if (effective && confirmedSummer2022Membership.HasValue)
                return confirmedSummer2022Membership;
            if (GetSpring2022Exchanges(day) is not { } exchanges)
                return null;
            int currentLeague = GetSpring2022ActiveFixtures(day)[0].SeasonId % 1000;
            var membership = GetPostseasonMembership(exchanges, currentLeague, Summer2022StartDate, day);
            if (effective && membership.HasValue)
                confirmedSummer2022Membership = membership;
            return membership;
        }

        public IReadOnlyList<LegacyRegularSchedule.Fixture> GetSummer2022Fixtures(int leagueId, DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            if (day.Date < Summer2022StartDate)
                return Array.Empty<LegacyRegularSchedule.Fixture>();
            if (summer2022Schedules.TryGetValue(leagueId, out var schedule))
                return schedule;

            var middle = GetMiddleRoster().Config;
            var lower = GetSpring2022PromotionExchanges(middle.LeagueId, day);
            var upper = GetSpring2022PromotionExchanges(middle.HigherLeagueId, day);
            if (lower.Count == 0 || upper.Count == 0)
                return Array.Empty<LegacyRegularSchedule.Fixture>();

            schedule = BuildExchangedSeason(leagueId, Summer2022StartDate, GetSpring2022Fixtures, lower, upper);
            summer2022Schedules.Add(leagueId, schedule);
            return schedule;
        }

        public LegacyOpeningStandings GetSummer2022Standings(int leagueId, DateTime day)
        {
            var schedule = GetSummer2022Fixtures(leagueId, day);
            return schedule.Count > 0 ? CalculateStandings(schedule, day.Date) : null;
        }

        private IReadOnlyList<LegacyRegularSchedule.Fixture> GetSummer2022ActiveFixtures(DateTime day) =>
            day.Date >= Summer2022StartDate && GetSummer2022Membership(day) is { } membership
                ? GetSummer2022Fixtures(membership.LeagueId, day)
                : Array.Empty<LegacyRegularSchedule.Fixture>();

        internal PlayerFixture GetSummer2022PlayerFixture(DateTime day)
        {
            var schedule = GetSummer2022ActiveFixtures(day);
            if (schedule.Count == 0)
                return null;
            summer2022PlayerFixtures ??= IndexPlayerFixtures(schedule, PlayerTeam.OriginalSlotClubId, Array.Empty<FriendlyFixture>());
            return summer2022PlayerFixtures.TryGetValue(day.Date, out var fixture) ? fixture : null;
        }

        internal DateTime? GetSummer2022EndDate(DateTime day)
        {
            var schedule = GetSummer2022ActiveFixtures(day);
            return schedule.Count > 0 ? schedule[^1].Date.Date.AddDays(1) : null;
        }

        private IEnumerable<IReadOnlyList<LegacyRegularSchedule.Fixture>> GetSummer2022WorldSchedules(DateTime day) =>
            GetDomesticRegularSchedules(GetSummer2022Fixtures, day);

        internal DateTime? GetSummer2022PlayoffDate(DateTime day) =>
            GetSummer2022Exchanges(day)?.Values.First().Playoff.Date;

        internal PlayerFixture GetSummer2022Playoff() =>
            GetDomesticPlayerPlayoff(GetSummer2022Exchanges(End2022CalendarDate));

        internal IReadOnlyList<PromotionExchange> GetSummer2022PromotionExchanges(int upperLeagueId, DateTime day) =>
            GetCompletedPromotionExchanges(GetSummer2022Exchanges(day), upperLeagueId, day);

        private void AdvanceSummer2022PromotionThrough(DateTime day) =>
            AdvanceDomesticPlayoffs(GetSummer2022Exchanges(day), day);

        internal LegacyOpeningAiMatchResult.Saved[] CaptureSummer2022Playoffs(DateTime day) =>
            CaptureDomesticPlayoffs(summer2022Exchanges, day);

        internal void RestoreSummer2022Playoffs(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day) =>
            RestoreDomesticPlayoffs(GetSummer2022Exchanges(day), saved, day);

        private Dictionary<int, SeasonExchange> GetSummer2022Exchanges(DateTime day) =>
            ResolveDomesticPlayoffs(day, GetSummer2022EndDate(day), GetSummer2022Fixtures, ref summer2022Exchanges);
    }
}
