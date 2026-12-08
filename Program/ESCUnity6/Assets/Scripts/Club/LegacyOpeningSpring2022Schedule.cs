using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private readonly Dictionary<int, IReadOnlyList<LegacyRegularSchedule.Fixture>> spring2022Schedules = new();
        private IReadOnlyDictionary<DateTime, PlayerFixture> spring2022PlayerFixtures;
        private Dictionary<int, SeasonExchange> spring2022Exchanges;
        private NextSeasonMembership? confirmedSpring2022Membership;

        public DateTime Spring2022StartDate => new(Summer2021StartDate.Year + 1, 1, 1);

        internal DateTime End2022SpringCalendarDate => Spring2022StartDate
            .AddDays(config.SeasonStartDays.First(day => day > Spring2022StartDate.DayOfYear) - 2);

        public NextSeasonMembership? GetSpring2022Membership(DateTime day)
        {
            bool effective = day.Date >= Spring2022StartDate;
            if (effective && confirmedSpring2022Membership.HasValue)
                return confirmedSpring2022Membership;
            if (GetSummer2021Exchanges(day) is not { } exchanges)
                return null;
            int currentLeague = GetSummer2021ActiveFixtures(day)[0].SeasonId % 1000;
            var membership = GetPostseasonMembership(exchanges, currentLeague, Spring2022StartDate, day);
            if (effective && membership.HasValue)
                confirmedSpring2022Membership = membership;
            return membership;
        }

        public IReadOnlyList<LegacyRegularSchedule.Fixture> GetSpring2022Fixtures(int leagueId, DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            if (day.Date < Spring2022StartDate)
                return Array.Empty<LegacyRegularSchedule.Fixture>();
            if (spring2022Schedules.TryGetValue(leagueId, out var schedule))
                return schedule;

            var middle = GetMiddleRoster().Config;
            var lower = GetSummer2021PromotionExchanges(middle.LeagueId, day);
            var upper = GetSummer2021PromotionExchanges(middle.HigherLeagueId, day);
            if (lower.Count == 0 || upper.Count == 0)
                return Array.Empty<LegacyRegularSchedule.Fixture>();

            schedule = BuildExchangedSeason(leagueId, Spring2022StartDate, GetSummer2021Fixtures, lower, upper);
            spring2022Schedules.Add(leagueId, schedule);
            return schedule;
        }

        public LegacyOpeningStandings GetSpring2022Standings(int leagueId, DateTime day)
        {
            var schedule = GetSpring2022Fixtures(leagueId, day);
            return schedule.Count > 0 ? CalculateStandings(schedule, day.Date) : null;
        }

        private IReadOnlyList<LegacyRegularSchedule.Fixture> GetSpring2022ActiveFixtures(DateTime day) =>
            day.Date >= Spring2022StartDate && GetSpring2022Membership(day) is { } membership
                ? GetSpring2022Fixtures(membership.LeagueId, day)
                : Array.Empty<LegacyRegularSchedule.Fixture>();

        internal PlayerFixture GetSpring2022PlayerFixture(DateTime day)
        {
            var schedule = GetSpring2022ActiveFixtures(day);
            if (schedule.Count == 0)
                return null;
            spring2022PlayerFixtures ??= IndexPlayerFixtures(schedule, PlayerTeam.OriginalSlotClubId, Array.Empty<FriendlyFixture>());
            return spring2022PlayerFixtures.TryGetValue(day.Date, out var fixture) ? fixture : null;
        }

        internal DateTime? GetSpring2022EndDate(DateTime day)
        {
            var schedule = GetSpring2022ActiveFixtures(day);
            return schedule.Count > 0 ? schedule[^1].Date.Date.AddDays(1) : null;
        }

        private IEnumerable<IReadOnlyList<LegacyRegularSchedule.Fixture>> GetSpring2022WorldSchedules(DateTime day) =>
            GetDomesticRegularSchedules(GetSpring2022Fixtures, day);

        internal DateTime? GetSpring2022PlayoffDate(DateTime day) =>
            GetSpring2022Exchanges(day)?.Values.First().Playoff.Date;

        internal PlayerFixture GetSpring2022Playoff() =>
            GetDomesticPlayerPlayoff(GetSpring2022Exchanges(End2022SpringCalendarDate));

        internal IReadOnlyList<PromotionExchange> GetSpring2022PromotionExchanges(int upperLeagueId, DateTime day) =>
            GetCompletedPromotionExchanges(GetSpring2022Exchanges(day), upperLeagueId, day);

        private void AdvanceSpring2022PromotionThrough(DateTime day) =>
            AdvanceDomesticPlayoffs(GetSpring2022Exchanges(day), day);

        internal LegacyOpeningAiMatchResult.Saved[] CaptureSpring2022Playoffs(DateTime day) =>
            CaptureDomesticPlayoffs(spring2022Exchanges, day);

        internal void RestoreSpring2022Playoffs(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day) =>
            RestoreDomesticPlayoffs(GetSpring2022Exchanges(day), saved, day);

        private Dictionary<int, SeasonExchange> GetSpring2022Exchanges(DateTime day) =>
            ResolveDomesticPlayoffs(day, GetSpring2022EndDate(day), GetSpring2022Fixtures, ref spring2022Exchanges);
    }
}
