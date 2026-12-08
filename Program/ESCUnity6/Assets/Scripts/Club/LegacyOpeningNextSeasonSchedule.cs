using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        public IReadOnlyList<LegacyRegularSchedule.Fixture> GetNextSeasonFixtures(DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            if (day.Date < NextSeasonStartDate || GetNextSeasonMembership(day) is not { } membership ||
                membership.LeagueId != config.LeagueId)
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
            return LegacyRegularSchedule.BuildSeason(config, membership.StartsOn.Year, seasonIndex, signedClubs);
        }

        internal string GetNextSeasonClubName(int clubId) =>
            Teams.FirstOrDefault(team => team.OriginalSlotClubId == clubId)?.Name ??
            GetPromotionLeague().Teams.Single(team => team.ClubId == clubId).Name;
    }
}
