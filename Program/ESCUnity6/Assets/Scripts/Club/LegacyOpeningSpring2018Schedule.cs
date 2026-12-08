using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private readonly Dictionary<int, IReadOnlyList<LegacyRegularSchedule.Fixture>> spring2018Schedules = new();
        private IReadOnlyDictionary<DateTime, PlayerFixture> spring2018PlayerFixtures;

        public IReadOnlyList<LegacyRegularSchedule.Fixture> GetSpring2018Fixtures(int leagueId, DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            if (day.Date < WinterSeasonStartDate)
                return Array.Empty<LegacyRegularSchedule.Fixture>();
            if (spring2018Schedules.TryGetValue(leagueId, out var schedule))
                return schedule;

            var middle = GetMiddleRoster().Config;
            var lowerExchanges = GetWinterPromotionExchanges(middle.LeagueId, day);
            var upperExchanges = GetWinterPromotionExchanges(middle.HigherLeagueId, day);
            if (lowerExchanges.Count == 0 || upperExchanges.Count == 0)
                return Array.Empty<LegacyRegularSchedule.Fixture>();

            LegacyOpeningConfig division;
            IEnumerable<(int Outgoing, int Incoming)> exchanges;
            if (leagueId == config.LeagueId)
            {
                division = config;
                exchanges = lowerExchanges.Select(pair => (pair.LowerClubId, pair.UpperClubId));
            }
            else if (leagueId == middle.LeagueId)
            {
                division = middle;
                exchanges = lowerExchanges.Select(pair => (pair.UpperClubId, pair.LowerClubId))
                    .Concat(upperExchanges.Select(pair => (pair.LowerClubId, pair.UpperClubId)));
            }
            else if (leagueId == middle.HigherLeagueId)
            {
                division = GetTopRoster().Config;
                exchanges = upperExchanges.Select(pair => (pair.UpperClubId, pair.LowerClubId));
            }
            else
                throw new ArgumentOutOfRangeException(nameof(leagueId), leagueId, "Unknown domestic league.");

            // Preserve the actual previous sign-up order, including clubs that already changed division in July.
            var replacements = exchanges.ToDictionary(pair => pair.Outgoing, pair => pair.Incoming);
            var summer = GetSummerRegularFixtures(leagueId, day);
            var signups = GetSignedClubIds(summer)
                .Select(club => replacements.TryGetValue(club, out int incoming) ? incoming : club).ToArray();
            if (division.SeasonStartDays[0] != WinterSeasonStartDate.DayOfYear)
                throw new InvalidDataException("The original spring season does not start on January 1.");
            schedule = LegacyRegularSchedule.BuildSeason(division, WinterSeasonStartDate.Year, 0, signups);
            spring2018Schedules.Add(leagueId, schedule);
            return schedule;
        }

        public LegacyOpeningStandings GetSpring2018Standings(int leagueId, DateTime day)
        {
            var schedule = GetSpring2018Fixtures(leagueId, day);
            return schedule.Count > 0 ? CalculateStandings(schedule, day.Date) : null;
        }

        private static IEnumerable<int> GetSignedClubIds(IReadOnlyList<LegacyRegularSchedule.Fixture> schedule) =>
            schedule.TakeWhile(fixture => fixture.RoundIndex == 0).SelectMany(fixture => new[]
                { (fixture.Team1Index, fixture.ScheduledClub1Id), (fixture.Team2Index, fixture.ScheduledClub2Id) })
                .OrderBy(club => club.Item1).Select(club => club.Item2);

        private IReadOnlyList<LegacyRegularSchedule.Fixture> GetSpring2018ActiveFixtures(DateTime day) =>
            day.Date >= WinterSeasonStartDate && GetWinterMembership(day) is { } membership
                ? GetSpring2018Fixtures(membership.LeagueId, day)
                : Array.Empty<LegacyRegularSchedule.Fixture>();

        internal PlayerFixture GetSpring2018PlayerFixture(DateTime day)
        {
            var schedule = GetSpring2018ActiveFixtures(day);
            if (schedule.Count == 0)
                return null;
            spring2018PlayerFixtures ??= IndexPlayerFixtures(schedule, PlayerTeam.OriginalSlotClubId, Array.Empty<FriendlyFixture>());
            return spring2018PlayerFixtures.TryGetValue(day.Date, out var fixture) ? fixture : null;
        }

        internal DateTime? GetSpring2018EndDate(DateTime day)
        {
            var schedule = GetSpring2018ActiveFixtures(day);
            return schedule.Count > 0 ? schedule[^1].Date.Date.AddDays(1) : null;
        }

        private IEnumerable<IReadOnlyList<LegacyRegularSchedule.Fixture>> GetSpring2018WorldSchedules(DateTime day)
        {
            var bottom = GetSpring2018Fixtures(config.LeagueId, day);
            if (bottom.Count == 0)
                yield break;
            var middle = GetMiddleRoster().Config;
            yield return bottom;
            yield return GetSpring2018Fixtures(middle.LeagueId, day);
            yield return GetSpring2018Fixtures(middle.HigherLeagueId, day);
        }
    }
}
