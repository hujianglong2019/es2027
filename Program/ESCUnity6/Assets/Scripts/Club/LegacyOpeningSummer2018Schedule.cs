using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private readonly Dictionary<int, IReadOnlyList<LegacyRegularSchedule.Fixture>> summer2018Schedules = new();
        private IReadOnlyDictionary<DateTime, PlayerFixture> summer2018PlayerFixtures;
        private Dictionary<int, SeasonExchange> summer2018Exchanges;

        internal DateTime End2018CalendarDate => new(WinterSeasonStartDate.Year, 12, 22);

        public IReadOnlyList<LegacyRegularSchedule.Fixture> GetSummer2018Fixtures(int leagueId, DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            if (day.Date < Summer2018StartDate)
                return Array.Empty<LegacyRegularSchedule.Fixture>();
            if (summer2018Schedules.TryGetValue(leagueId, out var schedule))
                return schedule;

            var middle = GetMiddleRoster().Config;
            var lower = GetSpring2018PromotionExchanges(middle.LeagueId, day);
            var upper = GetSpring2018PromotionExchanges(middle.HigherLeagueId, day);
            if (lower.Count == 0 || upper.Count == 0)
                return Array.Empty<LegacyRegularSchedule.Fixture>();

            schedule = BuildExchangedSeason(leagueId, Summer2018StartDate, GetSpring2018Fixtures, lower, upper);
            summer2018Schedules.Add(leagueId, schedule);
            return schedule;
        }

        public LegacyOpeningStandings GetSummer2018Standings(int leagueId, DateTime day)
        {
            var schedule = GetSummer2018Fixtures(leagueId, day);
            return schedule.Count > 0 ? CalculateStandings(schedule, day.Date) : null;
        }

        private IReadOnlyList<LegacyRegularSchedule.Fixture> GetSummer2018ActiveFixtures(DateTime day) =>
            day.Date >= Summer2018StartDate && GetSummer2018Membership(day) is { } membership
                ? GetSummer2018Fixtures(membership.LeagueId, day)
                : Array.Empty<LegacyRegularSchedule.Fixture>();

        internal PlayerFixture GetSummer2018PlayerFixture(DateTime day)
        {
            var schedule = GetSummer2018ActiveFixtures(day);
            if (schedule.Count == 0)
                return null;
            summer2018PlayerFixtures ??= IndexPlayerFixtures(schedule, PlayerTeam.OriginalSlotClubId, Array.Empty<FriendlyFixture>());
            return summer2018PlayerFixtures.TryGetValue(day.Date, out var fixture) ? fixture : null;
        }

        internal DateTime? GetSummer2018EndDate(DateTime day)
        {
            var schedule = GetSummer2018ActiveFixtures(day);
            return schedule.Count > 0 ? schedule[^1].Date.Date.AddDays(1) : null;
        }

        private IEnumerable<IReadOnlyList<LegacyRegularSchedule.Fixture>> GetSummer2018WorldSchedules(DateTime day) =>
            GetDomesticRegularSchedules(GetSummer2018Fixtures, day);

        internal DateTime? GetSummer2018PlayoffDate(DateTime day) =>
            GetSummer2018EndDate(day) is { } end && day.Date >= end
                ? GetSummer2018Exchanges(end)?.Values.First().Playoff.Date : null;

        internal PlayerFixture GetSummer2018Playoff() =>
            GetSummer2018EndDate(Summer2018StartDate) is { } close
                ? GetSummer2018Exchanges(close)?.Values.Select(exchange => exchange.PlayerMatch)
                    .SingleOrDefault(match => match != null)
                : null;

        internal IReadOnlyList<PromotionExchange> GetSummer2018PromotionExchanges(int upperLeagueId, DateTime day) =>
            GetCompletedPromotionExchanges(GetSummer2018PlayoffDate(day).HasValue ? summer2018Exchanges : null, upperLeagueId, day);

        private void AdvanceSummer2018PromotionThrough(DateTime day) =>
            AdvanceDomesticPlayoffs(GetSummer2018PlayoffDate(day).HasValue ? summer2018Exchanges : null, day);

        internal LegacyOpeningAiMatchResult.Saved[] CaptureSummer2018Playoffs(DateTime day) =>
            CaptureDomesticPlayoffs(summer2018Exchanges, day);

        internal void RestoreSummer2018Playoffs(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day) =>
            RestoreDomesticPlayoffs(GetSummer2018PlayoffDate(day).HasValue ? summer2018Exchanges : null, saved, day);

        private Dictionary<int, SeasonExchange> GetSummer2018Exchanges(DateTime close) =>
            summer2018Exchanges ??= BuildDomesticPlayoffs(GetSummer2018Fixtures, close);
    }
}
