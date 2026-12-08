using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private readonly Dictionary<int, IReadOnlyList<LegacyRegularSchedule.Fixture>> spring2023Schedules = new();
        private IReadOnlyDictionary<DateTime, PlayerFixture> spring2023PlayerFixtures;
        private Dictionary<int, SeasonExchange> spring2023Exchanges;
        private NextSeasonMembership? confirmedSpring2023Membership;

        public DateTime Spring2023StartDate => new(Summer2022StartDate.Year + 1, 1, 1);

        internal DateTime End2023SpringCalendarDate => Spring2023StartDate
            .AddDays(config.SeasonStartDays.First(day => day > Spring2023StartDate.DayOfYear) - 2);

        public NextSeasonMembership? GetSpring2023Membership(DateTime day)
        {
            bool effective = day.Date >= Spring2023StartDate;
            if (effective && confirmedSpring2023Membership.HasValue)
                return confirmedSpring2023Membership;
            if (GetSummer2022Exchanges(day) is not { } exchanges)
                return null;
            int currentLeague = GetSummer2022ActiveFixtures(day)[0].SeasonId % 1000;
            var membership = GetPostseasonMembership(exchanges, currentLeague, Spring2023StartDate, day);
            if (effective && membership.HasValue)
                confirmedSpring2023Membership = membership;
            return membership;
        }

        public IReadOnlyList<LegacyRegularSchedule.Fixture> GetSpring2023Fixtures(int leagueId, DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            if (day.Date < Spring2023StartDate)
                return Array.Empty<LegacyRegularSchedule.Fixture>();
            if (spring2023Schedules.TryGetValue(leagueId, out var schedule))
                return schedule;

            var middle = GetMiddleRoster().Config;
            var lower = GetSummer2022PromotionExchanges(middle.LeagueId, day);
            var upper = GetSummer2022PromotionExchanges(middle.HigherLeagueId, day);
            if (lower.Count == 0 || upper.Count == 0)
                return Array.Empty<LegacyRegularSchedule.Fixture>();

            schedule = BuildExchangedSeason(leagueId, Spring2023StartDate, GetSummer2022Fixtures, lower, upper);
            spring2023Schedules.Add(leagueId, schedule);
            return schedule;
        }

        public LegacyOpeningStandings GetSpring2023Standings(int leagueId, DateTime day)
        {
            var schedule = GetSpring2023Fixtures(leagueId, day);
            return schedule.Count > 0 ? CalculateStandings(schedule, day.Date) : null;
        }

        private IReadOnlyList<LegacyRegularSchedule.Fixture> GetSpring2023ActiveFixtures(DateTime day) =>
            day.Date >= Spring2023StartDate && GetSpring2023Membership(day) is { } membership
                ? GetSpring2023Fixtures(membership.LeagueId, day)
                : Array.Empty<LegacyRegularSchedule.Fixture>();

        internal PlayerFixture GetSpring2023PlayerFixture(DateTime day)
        {
            var schedule = GetSpring2023ActiveFixtures(day);
            if (schedule.Count == 0)
                return null;
            spring2023PlayerFixtures ??= IndexPlayerFixtures(schedule, PlayerTeam.OriginalSlotClubId, Array.Empty<FriendlyFixture>());
            return spring2023PlayerFixtures.TryGetValue(day.Date, out var fixture) ? fixture : null;
        }

        internal DateTime? GetSpring2023EndDate(DateTime day)
        {
            var schedule = GetSpring2023ActiveFixtures(day);
            return schedule.Count > 0 ? schedule[^1].Date.Date.AddDays(1) : null;
        }

        private IEnumerable<IReadOnlyList<LegacyRegularSchedule.Fixture>> GetSpring2023WorldSchedules(DateTime day) =>
            GetDomesticRegularSchedules(GetSpring2023Fixtures, day);

        internal DateTime? GetSpring2023PlayoffDate(DateTime day) =>
            GetSpring2023Exchanges(day)?.Values.First().Playoff.Date;

        internal PlayerFixture GetSpring2023Playoff() =>
            GetDomesticPlayerPlayoff(GetSpring2023Exchanges(End2023SpringCalendarDate));

        internal IReadOnlyList<PromotionExchange> GetSpring2023PromotionExchanges(int upperLeagueId, DateTime day) =>
            GetCompletedPromotionExchanges(GetSpring2023Exchanges(day), upperLeagueId, day);

        private void AdvanceSpring2023PromotionThrough(DateTime day) =>
            AdvanceDomesticPlayoffs(GetSpring2023Exchanges(day), day);

        internal LegacyOpeningAiMatchResult.Saved[] CaptureSpring2023Playoffs(DateTime day) =>
            CaptureDomesticPlayoffs(spring2023Exchanges, day);

        internal void RestoreSpring2023Playoffs(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day) =>
            RestoreDomesticPlayoffs(GetSpring2023Exchanges(day), saved, day);

        private Dictionary<int, SeasonExchange> GetSpring2023Exchanges(DateTime day) =>
            ResolveDomesticPlayoffs(day, GetSpring2023EndDate(day), GetSpring2023Fixtures, ref spring2023Exchanges);
    }
}
