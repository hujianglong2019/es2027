using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private readonly Dictionary<int, IReadOnlyList<LegacyRegularSchedule.Fixture>> summer2019Schedules = new();
        private IReadOnlyDictionary<DateTime, PlayerFixture> summer2019PlayerFixtures;
        private Dictionary<int, SeasonExchange> summer2019Exchanges;

        internal DateTime End2019CalendarDate => new(Summer2019StartDate.Year, 12, 22);

        public IReadOnlyList<LegacyRegularSchedule.Fixture> GetSummer2019Fixtures(int leagueId, DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            if (day.Date < Summer2019StartDate)
                return Array.Empty<LegacyRegularSchedule.Fixture>();
            if (summer2019Schedules.TryGetValue(leagueId, out var schedule))
                return schedule;

            var middle = GetMiddleRoster().Config;
            var lower = GetSpring2019PromotionExchanges(middle.LeagueId, day);
            var upper = GetSpring2019PromotionExchanges(middle.HigherLeagueId, day);
            if (lower.Count == 0 || upper.Count == 0)
                return Array.Empty<LegacyRegularSchedule.Fixture>();

            schedule = BuildExchangedSeason(leagueId, Summer2019StartDate, GetSpring2019Fixtures, lower, upper);
            summer2019Schedules.Add(leagueId, schedule);
            return schedule;
        }

        public LegacyOpeningStandings GetSummer2019Standings(int leagueId, DateTime day)
        {
            var schedule = GetSummer2019Fixtures(leagueId, day);
            return schedule.Count > 0 ? CalculateStandings(schedule, day.Date) : null;
        }

        private IReadOnlyList<LegacyRegularSchedule.Fixture> GetSummer2019ActiveFixtures(DateTime day) =>
            day.Date >= Summer2019StartDate && GetSummer2019Membership(day) is { } membership
                ? GetSummer2019Fixtures(membership.LeagueId, day)
                : Array.Empty<LegacyRegularSchedule.Fixture>();

        internal PlayerFixture GetSummer2019PlayerFixture(DateTime day)
        {
            var schedule = GetSummer2019ActiveFixtures(day);
            if (schedule.Count == 0)
                return null;
            summer2019PlayerFixtures ??= IndexPlayerFixtures(schedule, PlayerTeam.OriginalSlotClubId, Array.Empty<FriendlyFixture>());
            return summer2019PlayerFixtures.TryGetValue(day.Date, out var fixture) ? fixture : null;
        }

        internal DateTime? GetSummer2019EndDate(DateTime day)
        {
            var schedule = GetSummer2019ActiveFixtures(day);
            return schedule.Count > 0 ? schedule[^1].Date.Date.AddDays(1) : null;
        }

        private IEnumerable<IReadOnlyList<LegacyRegularSchedule.Fixture>> GetSummer2019WorldSchedules(DateTime day) =>
            GetDomesticRegularSchedules(GetSummer2019Fixtures, day);

        internal DateTime? GetSummer2019PlayoffDate(DateTime day) =>
            GetSummer2019Exchanges(day)?.Values.First().Playoff.Date;

        internal PlayerFixture GetSummer2019Playoff() => GetDomesticPlayerPlayoff(GetSummer2019Exchanges(End2019CalendarDate));

        internal IReadOnlyList<PromotionExchange> GetSummer2019PromotionExchanges(int upperLeagueId, DateTime day) =>
            GetCompletedPromotionExchanges(GetSummer2019Exchanges(day), upperLeagueId, day);

        private void AdvanceSummer2019PromotionThrough(DateTime day) =>
            AdvanceDomesticPlayoffs(GetSummer2019Exchanges(day), day);

        internal LegacyOpeningAiMatchResult.Saved[] CaptureSummer2019Playoffs(DateTime day) =>
            CaptureDomesticPlayoffs(summer2019Exchanges, day);

        internal void RestoreSummer2019Playoffs(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day) =>
            RestoreDomesticPlayoffs(GetSummer2019Exchanges(day), saved, day);

        private Dictionary<int, SeasonExchange> GetSummer2019Exchanges(DateTime day) =>
            ResolveDomesticPlayoffs(day, GetSummer2019EndDate(day), GetSummer2019Fixtures, ref summer2019Exchanges);
    }
}
