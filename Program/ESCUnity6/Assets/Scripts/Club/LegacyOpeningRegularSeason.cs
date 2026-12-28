using System;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        public enum PromotionQualification { None, Direct, Playoff }

        public readonly struct RegularSeasonResult
        {
            public readonly int PlayerRank;
            public readonly PromotionQualification Qualification;

            internal RegularSeasonResult(int playerRank, PromotionQualification qualification) =>
                (PlayerRank, Qualification) = (playerRank, qualification);
        }

        // EMSeason.RegularEndDay is the day after the final regular-season round.
        public DateTime RegularSeasonEndDate => RegularFixtures[^1].Date.Date.AddDays(1);

        internal RegularSeasonResult? GetRegularSeasonResult(LegacyOpeningStandings standings)
        {
            if (standings.SeasonId != RegularFixtures[0].SeasonId || standings.ThroughDate < RegularSeasonEndDate ||
                standings.SettledMatches != RegularFixtures.Count)
                return null;

            int playerRank = standings.Rows.Single(row => row.IsPlayer).Rank;
            var qualification = openingConfig.DirectPromotionRanks.Contains(playerRank) ? PromotionQualification.Direct :
                openingConfig.PromotionPlayoffRanks.Contains(playerRank) ? PromotionQualification.Playoff : PromotionQualification.None;
            return new RegularSeasonResult(playerRank, qualification);
        }
    }
}
