using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private readonly Dictionary<int, IReadOnlyList<LegacyRegularSchedule.Fixture>> spring2021Schedules = new();
        private IReadOnlyDictionary<DateTime, PlayerFixture> spring2021PlayerFixtures;
        private Dictionary<int, SeasonExchange> spring2021Exchanges;
        private NextSeasonMembership? confirmedSpring2021Membership;

        public DateTime Spring2021StartDate => new(Summer2020StartDate.Year + 1, 1, 1);

        internal DateTime End2021SpringCalendarDate => Spring2021StartDate
            .AddDays(config.SeasonStartDays.First(day => day > Spring2021StartDate.DayOfYear) - 2);

        public NextSeasonMembership? GetSpring2021Membership(DateTime day)
        {
            bool effective = day.Date >= Spring2021StartDate;
            if (effective && confirmedSpring2021Membership.HasValue)
                return confirmedSpring2021Membership;
            if (GetSummer2020Exchanges(day) is not { } exchanges)
                return null;
            int currentLeague = GetSummer2020ActiveFixtures(day)[0].SeasonId % 1000;
            var membership = GetPostseasonMembership(exchanges, currentLeague, Spring2021StartDate, day);
            if (effective && membership.HasValue)
                confirmedSpring2021Membership = membership;
            return membership;
        }

        public IReadOnlyList<LegacyRegularSchedule.Fixture> GetSpring2021Fixtures(int leagueId, DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            if (day.Date < Spring2021StartDate)
                return Array.Empty<LegacyRegularSchedule.Fixture>();
            if (spring2021Schedules.TryGetValue(leagueId, out var schedule))
                return schedule;

            var middle = GetMiddleRoster().Config;
            var lower = GetSummer2020PromotionExchanges(middle.LeagueId, day);
            var upper = GetSummer2020PromotionExchanges(middle.HigherLeagueId, day);
            if (lower.Count == 0 || upper.Count == 0)
                return Array.Empty<LegacyRegularSchedule.Fixture>();

            schedule = BuildExchangedSeason(leagueId, Spring2021StartDate, GetSummer2020Fixtures, lower, upper);
            spring2021Schedules.Add(leagueId, schedule);
            return schedule;
        }

        public LegacyOpeningStandings GetSpring2021Standings(int leagueId, DateTime day)
        {
            var schedule = GetSpring2021Fixtures(leagueId, day);
            return schedule.Count > 0 ? CalculateStandings(schedule, day.Date) : null;
        }

        private IReadOnlyList<LegacyRegularSchedule.Fixture> GetSpring2021ActiveFixtures(DateTime day) =>
            day.Date >= Spring2021StartDate && GetSpring2021Membership(day) is { } membership
                ? GetSpring2021Fixtures(membership.LeagueId, day)
                : Array.Empty<LegacyRegularSchedule.Fixture>();

        internal PlayerFixture GetSpring2021PlayerFixture(DateTime day)
        {
            var schedule = GetSpring2021ActiveFixtures(day);
            if (schedule.Count == 0)
                return null;
            spring2021PlayerFixtures ??= IndexPlayerFixtures(schedule, PlayerTeam.OriginalSlotClubId, Array.Empty<FriendlyFixture>());
            return spring2021PlayerFixtures.TryGetValue(day.Date, out var fixture) ? fixture : null;
        }

        internal DateTime? GetSpring2021EndDate(DateTime day)
        {
            var schedule = GetSpring2021ActiveFixtures(day);
            return schedule.Count > 0 ? schedule[^1].Date.Date.AddDays(1) : null;
        }

        private IEnumerable<IReadOnlyList<LegacyRegularSchedule.Fixture>> GetSpring2021WorldSchedules(DateTime day) =>
            GetDomesticRegularSchedules(GetSpring2021Fixtures, day);

        internal DateTime? GetSpring2021PlayoffDate(DateTime day) =>
            GetSpring2021Exchanges(day)?.Values.First().Playoff.Date;

        internal PlayerFixture GetSpring2021Playoff() =>
            GetDomesticPlayerPlayoff(GetSpring2021Exchanges(End2021SpringCalendarDate));

        internal IReadOnlyList<PromotionExchange> GetSpring2021PromotionExchanges(int upperLeagueId, DateTime day) =>
            GetCompletedPromotionExchanges(GetSpring2021Exchanges(day), upperLeagueId, day);

        private void AdvanceSpring2021PromotionThrough(DateTime day) =>
            AdvanceDomesticPlayoffs(GetSpring2021Exchanges(day), day);

        internal LegacyOpeningAiMatchResult.Saved[] CaptureSpring2021Playoffs(DateTime day) =>
            CaptureDomesticPlayoffs(spring2021Exchanges, day);

        internal void RestoreSpring2021Playoffs(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day) =>
            RestoreDomesticPlayoffs(GetSpring2021Exchanges(day), saved, day);

        private Dictionary<int, SeasonExchange> GetSpring2021Exchanges(DateTime day) =>
            ResolveDomesticPlayoffs(day, GetSpring2021EndDate(day), GetSpring2021Fixtures, ref spring2021Exchanges);
    }
}
