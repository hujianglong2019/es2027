using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private IReadOnlyList<LegacyRegularSchedule.Fixture> secondSeasonFixtures;
        private IReadOnlyDictionary<DateTime, PlayerFixture> secondSeasonPlayerFixtures;

        public IReadOnlyList<LegacyRegularSchedule.Fixture> GetNextSeasonFixtures(DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            if (day.Date < NextSeasonStartDate)
                return Array.Empty<LegacyRegularSchedule.Fixture>();
            if (secondSeasonFixtures != null)
                return secondSeasonFixtures;
            if (GetNextSeasonMembership(day) is not { } membership || membership.LeagueId != config.LeagueId)
                return Array.Empty<LegacyRegularSchedule.Fixture>();

            var exchanges = GetPromotionExchanges(day);
            if (exchanges.Count == 0)
                return Array.Empty<LegacyRegularSchedule.Fixture>();

            // EMCompetition.NewSeason replaces the outgoing clubs in their existing sign-up slots.
            var relegatedBySlot = exchanges.ToDictionary(exchange => exchange.LowerClubId, exchange => exchange.UpperClubId);
            var signedClubs = config.ClubSlots.Reverse().Select(slot =>
                relegatedBySlot.TryGetValue(slot.ClubId, out int incomingClub) ? incomingClub : slot.ClubId).ToArray();
            int seasonIndex = config.SeasonStartDays.ToList().IndexOf(membership.StartsOn.DayOfYear);
            if (seasonIndex < 1)
                throw new InvalidDataException("The next league season does not match the configured start days.");
            var fixtures = LegacyRegularSchedule.BuildSeason(config, membership.StartsOn.Year, seasonIndex, signedClubs);
            secondSeasonPlayerFixtures = IndexPlayerFixtures(fixtures, PlayerTeam.OriginalSlotClubId, Array.Empty<FriendlyFixture>());
            return secondSeasonFixtures = fixtures;
        }

        internal IReadOnlyList<LegacyRegularSchedule.Fixture> GetActiveRegularFixtures(DateTime day)
        {
            var secondSeason = GetNextSeasonFixtures(day);
            return secondSeason.Count > 0 ? secondSeason : RegularFixtures;
        }

        internal DateTime GetCalendarEndDate(DateTime day)
        {
            var secondSeason = GetNextSeasonFixtures(day);
            if (secondSeason.Count > 0)
                return secondSeason[^1].Date.Date.AddDays(1);
            return GetClosingResult().HasValue ? NextSeasonStartDate : RegularSeasonEndDate;
        }
    }
}
