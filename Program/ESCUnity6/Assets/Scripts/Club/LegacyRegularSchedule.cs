using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    public static class LegacyRegularSchedule
    {
        public readonly struct Fixture
        {
            public readonly int SeasonId, MatchId, RoundIndex, Team1Index, Team2Index, ScheduledClub1Id, ScheduledClub2Id, MatchType;
            public readonly DateTime Date;

            internal Fixture(int seasonId, int matchId, int roundIndex, int team1Index, int team2Index,
                int club1Id, int club2Id, int matchType, DateTime date)
            {
                SeasonId = seasonId;
                MatchId = matchId;
                RoundIndex = roundIndex;
                Team1Index = team1Index;
                Team2Index = team2Index;
                ScheduledClub1Id = club1Id;
                ScheduledClub2Id = club2Id;
                MatchType = matchType;
                Date = date;
            }

            public (int Club1Id, int Club2Id) GetClubModeSides(int playerSlotClubId) =>
                ScheduledClub2Id == playerSlotClubId
                    ? (ScheduledClub2Id, ScheduledClub1Id)
                    : (ScheduledClub1Id, ScheduledClub2Id);
        }

        public static IReadOnlyList<Fixture> BuildFirstSeason(LegacyOpeningConfig config, DateTime openingDate)
        {
            if (config == null)
                throw new ArgumentNullException(nameof(config));

            int seasonIndex = 0;
            for (int i = 0; i < config.SeasonStartDays.Count; i++)
                if (openingDate.DayOfYear >= config.SeasonStartDays[i])
                    seasonIndex = i;
            // EMCompetition.NewSeason signs up the first season in reverse configuration order.
            var signedClubs = config.ClubSlots.Reverse().Select(slot => slot.ClubId).ToArray();
            return BuildSeason(config, openingDate.Year, seasonIndex, signedClubs);
        }

        internal static DateTime GetLastRoundDate(LegacyOpeningConfig config, DateTime seasonStart)
        {
            int rounds = config.RegularLoops * (config.ClubSlots.Count - 1);
            int days = config.RoundGaps.Take(rounds).Sum();
            if (rounds > config.RoundGaps.Count)
                days += (rounds - config.RoundGaps.Count) * config.RoundGaps[^1];
            return seasonStart.Date.AddDays(days);
        }

        internal static IReadOnlyList<Fixture> BuildSeason(LegacyOpeningConfig config, int year, int seasonIndex,
            IReadOnlyList<int> signedClubs)
        {
            if (signedClubs.Count != config.ClubSlots.Count || signedClubs.Distinct().Count() != signedClubs.Count)
                throw new ArgumentException("A season needs one club for every signed slot.", nameof(signedClubs));
            int seasonId = checked(year * 1000000 + seasonIndex * 1000 + config.LeagueId);
            int day = config.SeasonStartDays[seasonIndex];
            int hour = config.GameType == LegacyOpeningConfig.Game.FPS ? 8 : 11;
            var yearStart = new DateTime(year, 1, 1, hour, 0, 0);

            int teamCount = signedClubs.Count;
            var teamOrder = new List<int>(teamCount);
            for (int i = 0; i < teamCount; i++)
                teamOrder.Add(i);

            var matches = new List<Fixture>();
            int rounds = config.RegularLoops * (teamCount - 1);
            for (int round = 0; round < rounds; round++)
            {
                day += config.RoundGaps[Math.Min(round, config.RoundGaps.Count - 1)];
                DateTime date = yearStart.AddDays(day - 1);
                for (int i = 0; i < teamCount / 2; i++)
                {
                    int team1 = teamOrder[i];
                    int team2 = teamOrder[teamCount - i - 1];
                    matches.Add(new Fixture(seasonId, matches.Count, round, team1, team2, signedClubs[team1], signedClubs[team2],
                        config.MatchType, date));
                }
                teamOrder.Insert(1, teamOrder[teamCount - 1]);
                teamOrder.RemoveAt(teamCount);
            }
            return matches.AsReadOnly();
        }
    }
}
