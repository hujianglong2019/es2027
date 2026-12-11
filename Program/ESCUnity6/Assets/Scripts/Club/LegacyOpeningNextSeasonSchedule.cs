using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private readonly Dictionary<int, IReadOnlyList<LegacyRegularSchedule.Fixture>> summerRegularFixtures = new();
        private IReadOnlyList<LegacyRegularSchedule.Fixture> secondSeasonFixtures;
        private IReadOnlyDictionary<DateTime, PlayerFixture> secondSeasonPlayerFixtures;

        public IReadOnlyList<LegacyRegularSchedule.Fixture> GetNextSeasonFixtures(DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            if (day.Date < NextSeasonStartDate)
                return Array.Empty<LegacyRegularSchedule.Fixture>();
            if (secondSeasonFixtures != null)
                return secondSeasonFixtures;
            if (GetNextSeasonMembership(day) is not { } membership)
                return Array.Empty<LegacyRegularSchedule.Fixture>();

            var fixtures = GetSummerRegularFixtures(membership.LeagueId, day);
            if (fixtures.Count == 0)
                return fixtures;
            secondSeasonPlayerFixtures = IndexPlayerFixtures(fixtures, PlayerTeam.OriginalSlotClubId, Array.Empty<FriendlyFixture>());
            return secondSeasonFixtures = fixtures;
        }

        public IReadOnlyList<LegacyRegularSchedule.Fixture> GetSummerRegularFixtures(int leagueId, DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            if (day.Date < NextSeasonStartDate)
                return Array.Empty<LegacyRegularSchedule.Fixture>();
            if (summerRegularFixtures.TryGetValue(leagueId, out var schedule))
                return schedule;

            var lower = GetPromotionExchanges(day);
            if (lower.Count == 0)
                return Array.Empty<LegacyRegularSchedule.Fixture>();
            var division = config;
            IEnumerable<(int Outgoing, int Incoming)> replacements = lower.Select(pair => (pair.LowerClubId, pair.UpperClubId));
            if (leagueId != config.LeagueId)
            {
                var middle = GetMiddleRoster().Config;
                var upper = GetUpperPromotionExchanges(day);
                if (upper.Count == 0)
                    return Array.Empty<LegacyRegularSchedule.Fixture>();
                if (leagueId == middle.LeagueId)
                {
                    division = middle;
                    replacements = lower.Select(pair => (pair.UpperClubId, pair.LowerClubId))
                        .Concat(upper.Select(pair => (pair.LowerClubId, pair.UpperClubId)));
                }
                else if (leagueId == middle.HigherLeagueId)
                {
                    division = GetTopRoster().Config;
                    replacements = upper.Select(pair => (pair.UpperClubId, pair.LowerClubId));
                }
                else
                    throw new ArgumentOutOfRangeException(nameof(leagueId), leagueId, "Unknown domestic league.");
            }

            // EMCompetition.NewSeason replaces every outgoing club in its existing sign-up slot.
            var incomingBySlot = replacements.ToDictionary(pair => pair.Outgoing, pair => pair.Incoming);
            var signedClubs = division.ClubSlots.Reverse().Select(slot =>
                incomingBySlot.TryGetValue(slot.ClubId, out int incomingClub) ? incomingClub : slot.ClubId).ToArray();
            int seasonIndex = division.SeasonStartDays.ToList().IndexOf(NextSeasonStartDate.DayOfYear);
            if (seasonIndex < 1)
                throw new InvalidDataException("The next league season does not match the configured start days.");
            var fixtures = LegacyRegularSchedule.BuildSeason(division, NextSeasonStartDate.Year, seasonIndex, signedClubs);
            summerRegularFixtures.Add(leagueId, fixtures);
            return fixtures;
        }

        internal IEnumerable<LeagueTeam> GetCupDomesticTeams(int level, DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            var companion = level == config.Level ? null : level == config.Level + 1 ? GetMiddleRoster() :
                level == config.Level + 2 ? GetTopRoster() : throw new ArgumentOutOfRangeException(nameof(level));
            if (day.Date < NextSeasonStartDate)
                return (companion?.Teams ?? Teams).Reverse();

            int leagueId = companion?.Config.LeagueId ?? config.LeagueId;
            return GetSignedClubIds(GetDomesticFixturesOn(leagueId, day)).Select(ResolveFixtureClub);
        }

        private IReadOnlyList<LegacyRegularSchedule.Fixture> GetDomesticFixturesOn(int leagueId, DateTime day) =>
            day.Date >= FirstCareerSeasonStartDate ? GetCareerSeasonFixtures(leagueId, day) :
                day.Date >= Summer2023StartDate ? GetSummer2023Fixtures(leagueId, day) :
                day.Date >= Spring2023StartDate ? GetSpring2023Fixtures(leagueId, day) :
                day.Date >= Summer2022StartDate ? GetSummer2022Fixtures(leagueId, day) :
                day.Date >= Spring2022StartDate ? GetSpring2022Fixtures(leagueId, day) :
                day.Date >= Summer2021StartDate ? GetSummer2021Fixtures(leagueId, day) :
                day.Date >= Spring2021StartDate ? GetSpring2021Fixtures(leagueId, day) :
                day.Date >= Summer2020StartDate ? GetSummer2020Fixtures(leagueId, day) :
                day.Date >= Spring2020StartDate ? GetSpring2020Fixtures(leagueId, day) :
                day.Date >= Summer2019StartDate ? GetSummer2019Fixtures(leagueId, day) :
                day.Date >= Spring2019StartDate ? GetSpring2019Fixtures(leagueId, day) :
                day.Date >= Summer2018StartDate ? GetSummer2018Fixtures(leagueId, day) :
                day.Date >= WinterSeasonStartDate ? GetSpring2018Fixtures(leagueId, day) :
                day.Date >= NextSeasonStartDate ? GetSummerRegularFixtures(leagueId, day) :
                leagueId == config.LeagueId ? RegularFixtures :
                leagueId == GetMiddleRoster().Config.LeagueId ? GetMiddleRoster().Fixtures : GetTopRoster().Fixtures;

        private IEnumerable<IReadOnlyList<LegacyRegularSchedule.Fixture>> GetSummerWorldSchedules(DateTime day) =>
            GetDomesticRegularSchedules(GetSummerRegularFixtures, day);

        private IEnumerable<IReadOnlyList<LegacyRegularSchedule.Fixture>> GetDomesticRegularSchedules(
            Func<int, DateTime, IReadOnlyList<LegacyRegularSchedule.Fixture>> getSchedule, DateTime day)
        {
            var bottom = getSchedule(config.LeagueId, day);
            if (bottom.Count == 0)
                yield break;
            var middle = GetMiddleRoster().Config;
            yield return bottom;
            yield return getSchedule(middle.LeagueId, day);
            yield return getSchedule(middle.HigherLeagueId, day);
        }

        internal IReadOnlyList<LegacyRegularSchedule.Fixture> GetActiveRegularFixtures(DateTime day)
        {
            if (GameType == LegacyOpeningConfig.Game.FPS)
            {
                var summer = GetNextSeasonFixtures(day);
                return summer.Count > 0 ? summer : RegularFixtures;
            }
            if (ResolveCareerSeason(day) is { } career)
                return career.ActiveFixtures;
            var summer2023 = GetSummer2023ActiveFixtures(day);
            if (summer2023.Count > 0)
                return summer2023;
            var spring2023 = GetSpring2023ActiveFixtures(day);
            if (spring2023.Count > 0)
                return spring2023;
            var summer2022 = GetSummer2022ActiveFixtures(day);
            if (summer2022.Count > 0)
                return summer2022;
            var spring2022 = GetSpring2022ActiveFixtures(day);
            if (spring2022.Count > 0)
                return spring2022;
            var summer2021 = GetSummer2021ActiveFixtures(day);
            if (summer2021.Count > 0)
                return summer2021;
            var spring2021 = GetSpring2021ActiveFixtures(day);
            if (spring2021.Count > 0)
                return spring2021;
            var summer2020 = GetSummer2020ActiveFixtures(day);
            if (summer2020.Count > 0)
                return summer2020;
            var spring2020 = GetSpring2020ActiveFixtures(day);
            if (spring2020.Count > 0)
                return spring2020;
            var summer2019 = GetSummer2019ActiveFixtures(day);
            if (summer2019.Count > 0)
                return summer2019;
            var spring2019 = GetSpring2019ActiveFixtures(day);
            if (spring2019.Count > 0)
                return spring2019;
            var summer2018 = GetSummer2018ActiveFixtures(day);
            if (summer2018.Count > 0)
                return summer2018;
            var spring2018 = GetSpring2018ActiveFixtures(day);
            if (spring2018.Count > 0)
                return spring2018;
            var secondSeason = GetNextSeasonFixtures(day);
            return secondSeason.Count > 0 ? secondSeason : RegularFixtures;
        }

        internal DateTime GetCalendarEndDate(DateTime day)
        {
            if (GameType == LegacyOpeningConfig.Game.FPS)
            {
                if (day < RegularSeasonEndDate || !GetClosingResult().HasValue)
                    return RegularSeasonEndDate;
                DateTime retirementClose = FpsPostseasonClose.AddDays(5);
                if (day < retirementClose)
                    return retirementClose;
                if (GetSummerSeasonEndDate(day) is not { } fpsSummerEnd)
                    return NextSeasonStartDate;
                if (!GetWinterPlayoffDate(day).HasValue)
                    return fpsSummerEnd;
                return GetFpsSummerPostseasonClose(GetEnrolledLeagueId(day), day).Value.AddDays(5);
            }
            if (ResolveCareerSeason(day) is { } career)
                return CareerSeasonExchanges(career, day) == null ? career.RegularEnd :
                    career.NextStart <= LastCareerCalendarDate ? career.NextStart : LastCareerCalendarDate;
            if (GetSummer2023EndDate(day) is { } summer2023End)
                return GetSummer2023PlayoffDate(day).HasValue ? FirstCareerSeasonStartDate : summer2023End;
            if (GetSpring2023EndDate(day) is { } spring2023End)
                return GetSpring2023PlayoffDate(day).HasValue ? Summer2023StartDate : spring2023End;
            if (GetSummer2022EndDate(day) is { } summer2022End)
                return GetSummer2022PlayoffDate(day).HasValue ? Spring2023StartDate : summer2022End;
            if (GetSpring2022EndDate(day) is { } spring2022End)
                return GetSpring2022PlayoffDate(day).HasValue ? Summer2022StartDate : spring2022End;
            if (GetSummer2021EndDate(day) is { } summer2021End)
                return GetSummer2021PlayoffDate(day).HasValue ? Spring2022StartDate : summer2021End;
            if (GetSpring2021EndDate(day) is { } spring2021End)
                return GetSpring2021PlayoffDate(day).HasValue ? Summer2021StartDate : spring2021End;
            if (GetSummer2020EndDate(day) is { } summer2020End)
                return GetSummer2020PlayoffDate(day).HasValue ? Spring2021StartDate : summer2020End;
            if (GetSpring2020EndDate(day) is { } spring2020End)
                return GetSpring2020PlayoffDate(day).HasValue ? Summer2020StartDate : spring2020End;
            if (GetSummer2019EndDate(day) is { } summer2019End)
                return GetSummer2019PlayoffDate(day).HasValue ? Spring2020StartDate : summer2019End;
            if (GetSpring2019EndDate(day) is { } spring2019End)
                return GetSpring2019PlayoffDate(day).HasValue ? Summer2019StartDate : spring2019End;
            if (GetSummer2018EndDate(day) is { } summer2018End)
                return GetSummer2018PlayoffDate(day).HasValue ? Spring2019StartDate : summer2018End;
            if (GetSpring2018EndDate(day) is { } springEnd)
                return GetSpring2018PlayoffDate(day).HasValue ? Summer2018StartDate : springEnd;
            if (GetSummerSeasonEndDate(day) is { } summerEnd)
                return GetWinterPlayoffDate(day).HasValue ? WinterSeasonStartDate : summerEnd;
            return GetClosingResult().HasValue ? NextSeasonStartDate : RegularSeasonEndDate;
        }
    }
}
