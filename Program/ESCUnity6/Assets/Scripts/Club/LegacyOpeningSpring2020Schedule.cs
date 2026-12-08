using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private readonly Dictionary<int, IReadOnlyList<LegacyRegularSchedule.Fixture>> spring2020Schedules = new();
        private IReadOnlyDictionary<DateTime, PlayerFixture> spring2020PlayerFixtures;
        private Dictionary<int, SeasonExchange> spring2020Exchanges;

        public DateTime Spring2020StartDate => new(Summer2019StartDate.Year + 1, 1, 1);

        // The original season offsets are ordinal days, so summer starts on June 30 in this leap year.
        internal DateTime End2020SpringCalendarDate => Spring2020StartDate
            .AddDays(config.SeasonStartDays.First(day => day > Spring2020StartDate.DayOfYear) - 2);

        public NextSeasonMembership? GetSpring2020Membership(DateTime day)
        {
            if (GetSummer2019Exchanges(day) is not { } exchanges)
                return null;
            int currentLeague = GetSummer2019ActiveFixtures(day)[0].SeasonId % 1000;
            return GetPostseasonMembership(exchanges, currentLeague, Spring2020StartDate, day);
        }

        public IReadOnlyList<LegacyRegularSchedule.Fixture> GetSpring2020Fixtures(int leagueId, DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            if (day.Date < Spring2020StartDate)
                return Array.Empty<LegacyRegularSchedule.Fixture>();
            if (spring2020Schedules.TryGetValue(leagueId, out var schedule))
                return schedule;

            var middle = GetMiddleRoster().Config;
            var lower = GetSummer2019PromotionExchanges(middle.LeagueId, day);
            var upper = GetSummer2019PromotionExchanges(middle.HigherLeagueId, day);
            if (lower.Count == 0 || upper.Count == 0)
                return Array.Empty<LegacyRegularSchedule.Fixture>();

            schedule = BuildExchangedSeason(leagueId, Spring2020StartDate, GetSummer2019Fixtures, lower, upper);
            spring2020Schedules.Add(leagueId, schedule);
            return schedule;
        }

        public LegacyOpeningStandings GetSpring2020Standings(int leagueId, DateTime day)
        {
            var schedule = GetSpring2020Fixtures(leagueId, day);
            return schedule.Count > 0 ? CalculateStandings(schedule, day.Date) : null;
        }

        private IReadOnlyList<LegacyRegularSchedule.Fixture> GetSpring2020ActiveFixtures(DateTime day) =>
            day.Date >= Spring2020StartDate && GetSpring2020Membership(day) is { } membership
                ? GetSpring2020Fixtures(membership.LeagueId, day)
                : Array.Empty<LegacyRegularSchedule.Fixture>();

        internal PlayerFixture GetSpring2020PlayerFixture(DateTime day)
        {
            var schedule = GetSpring2020ActiveFixtures(day);
            if (schedule.Count == 0)
                return null;
            spring2020PlayerFixtures ??= IndexPlayerFixtures(schedule, PlayerTeam.OriginalSlotClubId, Array.Empty<FriendlyFixture>());
            return spring2020PlayerFixtures.TryGetValue(day.Date, out var fixture) ? fixture : null;
        }

        internal DateTime? GetSpring2020EndDate(DateTime day)
        {
            var schedule = GetSpring2020ActiveFixtures(day);
            return schedule.Count > 0 ? schedule[^1].Date.Date.AddDays(1) : null;
        }

        private IEnumerable<IReadOnlyList<LegacyRegularSchedule.Fixture>> GetSpring2020WorldSchedules(DateTime day) =>
            GetDomesticRegularSchedules(GetSpring2020Fixtures, day);

        internal DateTime? GetSpring2020PlayoffDate(DateTime day) =>
            GetSpring2020Exchanges(day)?.Values.First().Playoff.Date;

        internal PlayerFixture GetSpring2020Playoff() =>
            GetDomesticPlayerPlayoff(GetSpring2020Exchanges(End2020SpringCalendarDate));

        internal IReadOnlyList<PromotionExchange> GetSpring2020PromotionExchanges(int upperLeagueId, DateTime day) =>
            GetCompletedPromotionExchanges(GetSpring2020Exchanges(day), upperLeagueId, day);

        private void AdvanceSpring2020PromotionThrough(DateTime day) =>
            AdvanceDomesticPlayoffs(GetSpring2020Exchanges(day), day);

        internal LegacyOpeningAiMatchResult.Saved[] CaptureSpring2020Playoffs(DateTime day) =>
            CaptureDomesticPlayoffs(spring2020Exchanges, day);

        internal void RestoreSpring2020Playoffs(LegacyOpeningAiMatchResult.Saved[] saved, DateTime day) =>
            RestoreDomesticPlayoffs(GetSpring2020Exchanges(day), saved, day);

        private Dictionary<int, SeasonExchange> GetSpring2020Exchanges(DateTime day) =>
            ResolveDomesticPlayoffs(day, GetSpring2020EndDate(day), GetSpring2020Fixtures, ref spring2020Exchanges);
    }
}
