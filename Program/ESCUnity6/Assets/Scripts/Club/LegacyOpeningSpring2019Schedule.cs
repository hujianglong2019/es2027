using System;
using System.Collections.Generic;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private readonly Dictionary<int, IReadOnlyList<LegacyRegularSchedule.Fixture>> spring2019Schedules = new();
        private IReadOnlyDictionary<DateTime, PlayerFixture> spring2019PlayerFixtures;

        public DateTime Spring2019StartDate => new(Summer2018StartDate.Year + 1, 1, 1);

        public NextSeasonMembership? GetSpring2019Membership(DateTime day)
        {
            if (GetSummer2018EndDate(day) is not { } close || day.Date < close ||
                GetSummer2018Exchanges(close) is not { } exchanges)
                return null;
            int currentLeague = GetSummer2018ActiveFixtures(day)[0].SeasonId % 1000;
            return GetPostseasonMembership(exchanges, currentLeague, Spring2019StartDate, day);
        }

        public IReadOnlyList<LegacyRegularSchedule.Fixture> GetSpring2019Fixtures(int leagueId, DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            if (day.Date < Spring2019StartDate)
                return Array.Empty<LegacyRegularSchedule.Fixture>();
            if (spring2019Schedules.TryGetValue(leagueId, out var schedule))
                return schedule;

            var middle = GetMiddleRoster().Config;
            var lower = GetSummer2018PromotionExchanges(middle.LeagueId, day);
            var upper = GetSummer2018PromotionExchanges(middle.HigherLeagueId, day);
            if (lower.Count == 0 || upper.Count == 0)
                return Array.Empty<LegacyRegularSchedule.Fixture>();

            schedule = BuildExchangedSeason(leagueId, Spring2019StartDate, GetSummer2018Fixtures, lower, upper);
            spring2019Schedules.Add(leagueId, schedule);
            return schedule;
        }

        public LegacyOpeningStandings GetSpring2019Standings(int leagueId, DateTime day)
        {
            var schedule = GetSpring2019Fixtures(leagueId, day);
            return schedule.Count > 0 ? CalculateStandings(schedule, day.Date) : null;
        }

        private IReadOnlyList<LegacyRegularSchedule.Fixture> GetSpring2019ActiveFixtures(DateTime day) =>
            day.Date >= Spring2019StartDate && GetSpring2019Membership(day) is { } membership
                ? GetSpring2019Fixtures(membership.LeagueId, day)
                : Array.Empty<LegacyRegularSchedule.Fixture>();

        internal PlayerFixture GetSpring2019PlayerFixture(DateTime day)
        {
            var schedule = GetSpring2019ActiveFixtures(day);
            if (schedule.Count == 0)
                return null;
            spring2019PlayerFixtures ??= IndexPlayerFixtures(schedule, PlayerTeam.OriginalSlotClubId, Array.Empty<FriendlyFixture>());
            return spring2019PlayerFixtures.TryGetValue(day.Date, out var fixture) ? fixture : null;
        }

        internal DateTime? GetSpring2019EndDate(DateTime day)
        {
            var schedule = GetSpring2019ActiveFixtures(day);
            return schedule.Count > 0 ? schedule[^1].Date.Date.AddDays(1) : null;
        }

        private IEnumerable<IReadOnlyList<LegacyRegularSchedule.Fixture>> GetSpring2019WorldSchedules(DateTime day) =>
            GetDomesticRegularSchedules(GetSpring2019Fixtures, day);
    }
}
