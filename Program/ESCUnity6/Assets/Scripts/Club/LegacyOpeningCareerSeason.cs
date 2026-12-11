using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fixture = ESportsClub.Club.LegacyRegularSchedule.Fixture;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private sealed class CareerSeason
        {
            internal readonly DateTime Start, NextStart, RegularEnd;
            internal readonly NextSeasonMembership Membership;
            internal readonly IReadOnlyDictionary<int, IReadOnlyList<Fixture>> Fixtures;
            internal readonly IReadOnlyDictionary<DateTime, PlayerFixture> PlayerFixtures;
            internal Dictionary<int, SeasonExchange> Exchanges;

            internal CareerSeason(DateTime start, DateTime nextStart, NextSeasonMembership membership,
                IReadOnlyDictionary<int, IReadOnlyList<Fixture>> fixtures, IReadOnlyDictionary<DateTime, PlayerFixture> playerFixtures)
            {
                (Start, NextStart, Membership, Fixtures, PlayerFixtures) = (start, nextStart, membership, fixtures, playerFixtures);
                RegularEnd = ActiveFixtures[^1].Date.Date.AddDays(1);
            }

            internal IReadOnlyList<Fixture> ActiveFixtures => Fixtures[Membership.LeagueId];
        }

        private const int LastCareerYear = int.MaxValue / 1000000;
        private readonly Dictionary<DateTime, CareerSeason> careerSeasons = new();
        private DateTime? nextCareerAiSeason;

        public DateTime FirstCareerSeasonStartDate => End2023CalendarDate.AddDays(1);
        internal DateTime LastCareerCalendarDate => new(LastCareerYear, 12, 31);

        public DateTime GetCareerSeasonStart(DateTime day) => new DateTime(day.Year, 1, 1)
            .AddDays(config.SeasonStartDays.Last(ordinal => ordinal <= day.DayOfYear) - 1);

        private DateTime NextCareerSeasonStart(DateTime start)
        {
            int nextOrdinal = config.SeasonStartDays.FirstOrDefault(ordinal => ordinal > start.DayOfYear);
            return nextOrdinal == 0 ? new DateTime(start.Year + 1, 1, 1) :
                new DateTime(start.Year, 1, 1).AddDays(nextOrdinal - 1);
        }

        public NextSeasonMembership? GetCareerSeasonMembership(DateTime day) => ResolveCareerSeason(day)?.Membership;

        public IReadOnlyList<Fixture> GetCareerSeasonFixtures(int leagueId, DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            var season = ResolveCareerSeason(day);
            if (season == null)
                return Array.Empty<Fixture>();
            return season.Fixtures.TryGetValue(leagueId, out var fixtures) ? fixtures :
                throw new ArgumentOutOfRangeException(nameof(leagueId), leagueId, "Unknown domestic league.");
        }

        public LegacyOpeningStandings GetCareerSeasonStandings(int leagueId, DateTime day)
        {
            var fixtures = GetCareerSeasonFixtures(leagueId, day);
            return fixtures.Count == 0 ? null : CalculateStandings(fixtures, day.Date);
        }

        internal DateTime? GetCareerSeasonEndDate(DateTime day) => ResolveCareerSeason(day)?.RegularEnd;

        internal PlayerFixture GetCareerSeasonPlayoff(DateTime day) =>
            CareerSeasonExchanges(ResolveCareerSeason(day), day) is { } exchanges ? GetDomesticPlayerPlayoff(exchanges) : null;

        internal NextSeasonMembership? GetFollowingCareerMembership(DateTime day)
        {
            if (day.Date < FirstCareerSeasonStartDate)
            {
                var lastArchived = GetSummer2023Exchanges(day);
                return lastArchived == null ? null : GetPostseasonMembership(lastArchived,
                    GetSummer2023ActiveFixtures(day)[0].SeasonId % 1000, FirstCareerSeasonStartDate, day);
            }

            var current = ResolveCareerSeason(day);
            var exchanges = CareerSeasonExchanges(current, day);
            return exchanges == null || current.NextStart > LastCareerCalendarDate ? null :
                GetPostseasonMembership(exchanges, current.Membership.LeagueId, current.NextStart, day);
        }

        internal IReadOnlyList<PromotionExchange> GetCareerPromotionExchanges(int upperLeagueId, DateTime day) =>
            GetCompletedPromotionExchanges(CareerSeasonExchanges(ResolveCareerSeason(day), day), upperLeagueId, day);

        private CareerSeason ResolveCareerSeason(DateTime day)
        {
            if (day.Date < FirstCareerSeasonStartDate || day.Date > LastCareerCalendarDate)
                return null;

            DateTime start = GetCareerSeasonStart(day);
            if (careerSeasons.TryGetValue(start, out var existing))
                return existing;

            var previous = ResolveCareerSeason(start.AddDays(-1));
            Dictionary<int, SeasonExchange> exchanges;
            Func<int, DateTime, IReadOnlyList<Fixture>> previousFixtures;
            int previousLeague;
            if (start == FirstCareerSeasonStartDate)
            {
                exchanges = GetSummer2023Exchanges(start);
                previousFixtures = GetSummer2023Fixtures;
                var prior = GetSummer2023ActiveFixtures(start);
                if (prior.Count == 0)
                    return null;
                previousLeague = prior[0].SeasonId % 1000;
            }
            else
            {
                if (previous == null)
                    return null;
                exchanges = CareerSeasonExchanges(previous, start);
                previousFixtures = (id, _) => previous.Fixtures[id];
                previousLeague = previous.Membership.LeagueId;
            }
            if (exchanges == null)
                return null;

            var middle = GetMiddleRoster().Config;
            var lower = GetCompletedPromotionExchanges(exchanges, middle.LeagueId, start);
            var upper = GetCompletedPromotionExchanges(exchanges, middle.HigherLeagueId, start);
            if (lower.Count == 0 || upper.Count == 0 || GetPostseasonMembership(exchanges, previousLeague, start, start) is not { } membership)
                return null;

            var fixtures = new[] { config.LeagueId, middle.LeagueId, middle.HigherLeagueId }.ToDictionary(id => id,
                id => BuildExchangedSeason(id, start, previousFixtures, lower, upper));
            var playerFixtures = IndexPlayerFixtures(fixtures[membership.LeagueId], PlayerTeam.OriginalSlotClubId,
                Array.Empty<FriendlyFixture>());
            var season = new CareerSeason(start, NextCareerSeasonStart(start), membership, fixtures, playerFixtures);
            careerSeasons.Add(start, season);
            return season;
        }

        private Dictionary<int, SeasonExchange> CareerSeasonExchanges(CareerSeason season, DateTime day) =>
            season == null ? null : ResolveDomesticPlayoffs(day, season.RegularEnd,
                (id, _) => season.Fixtures[id], ref season.Exchanges);

        private PlayerFixture GetCareerSeasonPlayerFixture(DateTime day)
        {
            var season = ResolveCareerSeason(day);
            if (season == null)
                return null;
            if (season.PlayerFixtures.TryGetValue(day.Date, out var fixture))
                return fixture;
            var playoff = GetDomesticPlayerPlayoff(CareerSeasonExchanges(season, day));
            return playoff?.Date.Date == day.Date ? playoff : null;
        }

        private int AdvanceCareerAiMatchesThrough(DateTime day)
        {
            int counted = 0;
            for (var start = nextCareerAiSeason ?? FirstCareerSeasonStartDate; start <= day.Date;)
            {
                var season = ResolveCareerSeason(start);
                if (season == null)
                    break;

                foreach (var schedule in season.Fixtures.Values)
                {
                    int advanced = GameType == LegacyOpeningConfig.Game.FPS ? AdvanceFpsAiMatchesThrough(schedule, day) :
                        AdvanceAiMatchesThrough(schedule, day);
                    if (day.Date < season.NextStart && ReferenceEquals(schedule, season.ActiveFixtures))
                        counted += advanced;
                }
                AdvanceDomesticPlayoffs(CareerSeasonExchanges(season, day), day);
                if (day.Date < season.NextStart || ResolveCareerSeason(season.NextStart) == null)
                    break;
                start = season.NextStart;
                nextCareerAiSeason = start;
            }
            return counted;
        }

        internal IEnumerable<(DateTime Start, DateTime NextStart, int SeasonKey)> CareerSeasonBoundaries(DateTime through)
        {
            for (var start = FirstCareerSeasonStartDate; start <= through.Date; start = NextCareerSeasonStart(start))
            {
                int index = config.SeasonStartDays.ToList().IndexOf(start.DayOfYear);
                yield return (start, NextCareerSeasonStart(start), checked(start.Year * 1000 + index));
            }
        }

        internal LegacyOpeningAiMatchResult.Saved[] CaptureCareerPlayoffs(DateTime day) =>
            careerSeasons.Values.OrderBy(season => season.Start)
                .SelectMany(season => CaptureDomesticPlayoffs(season.Exchanges, day) ?? Array.Empty<LegacyOpeningAiMatchResult.Saved>())
                .ToArray();

        internal void RestoreCareerAiResults(DateTime start, IEnumerable<LegacyOpeningAiMatchResult.Saved> saved, DateTime day)
        {
            var season = ResolveCareerSeason(start) ??
                throw new InvalidDataException("The saved season is missing its real preceding promotion or relegation results.");
            RestoreWorldAiResults(season.Fixtures.Values, saved, day);
        }

        internal void RestoreCareerPlayoffs(DateTime start, LegacyOpeningAiMatchResult.Saved[] saved, DateTime day)
        {
            var season = ResolveCareerSeason(start);
            RestoreDomesticPlayoffs(CareerSeasonExchanges(season, day), saved, day);
        }
    }
}
