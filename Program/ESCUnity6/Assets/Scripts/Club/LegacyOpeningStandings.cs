using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningStandings
    {
        public readonly struct Entry
        {
            public readonly int Rank, TeamId, Wins, Draws, Losses;
            public readonly string TeamName;
            public readonly bool IsPlayer;
            public int Played => Wins + Draws + Losses;
            public int Points => Wins * 3 + Draws;

            internal Entry(int rank, LegacyOpeningLeague.LeagueTeam team, bool isPlayer,
                (int Wins, int Draws, int Losses) record)
            {
                (Rank, TeamId, TeamName, IsPlayer) = (rank, team.Id, team.Name, isPlayer);
                (Wins, Draws, Losses) = record;
            }
        }

        public DateTime ThroughDate { get; }
        public int SeasonId { get; }
        public int DueMatches { get; }
        public int SettledMatches { get; }
        public int DueAiMatches { get; }
        public int SettledAiMatches { get; }
        public IReadOnlyList<Entry> Rows { get; }

        internal LegacyOpeningStandings(DateTime date, int seasonId, int due, int settled, int dueAi, int settledAi, Entry[] rows)
        {
            (ThroughDate, SeasonId, DueMatches, SettledMatches, DueAiMatches, SettledAiMatches) =
                (date, seasonId, due, settled, dueAi, settledAi);
            Rows = Array.AsReadOnly(rows);
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        public LegacyOpeningStandings GetStandings(DateTime throughDate)
        {
            RequireStage(OpeningStage.Confirmed);
            return CalculateStandings(GetActiveRegularFixtures(throughDate), throughDate.Date);
        }

        public LegacyOpeningStandings GetSummerStandings(int leagueId, DateTime throughDate)
        {
            var schedule = GetSummerRegularFixtures(leagueId, throughDate);
            return schedule.Count > 0 ? CalculateStandings(schedule, throughDate.Date) : null;
        }

        private LegacyOpeningStandings CalculateStandings(IReadOnlyList<LegacyRegularSchedule.Fixture> schedule, DateTime date,
            PlayerFixture beforeResult = null)
        {
            int playerId = PlayerTeam.Id;
            int seasonId = schedule[0].SeasonId;
            var participants = schedule.SelectMany(fixture => new[] { fixture.ScheduledClub1Id, fixture.ScheduledClub2Id })
                .Distinct().Select(ResolveFixtureClub).ToArray();
            var due = schedule.Where(fixture => fixture.Date.Date <= date).ToArray();
            int dueAi = due.Count(IsAiFixture);
            var settled = matchResults.Values.Where(result => result.Fixture.RegularFixture is { } fixture &&
                fixture.SeasonId == seasonId && fixture.Date.Date <= date && result.Fixture != beforeResult).ToArray();
            var settledAi = aiMatchResults.Values.Where(result => result.Fixture.SeasonId == seasonId &&
                result.Fixture.Date.Date <= date).ToArray();

            var records = participants.ToDictionary(team => team.Id, _ => (Wins: 0, Draws: 0, Losses: 0));
            void RecordWin(int winner, int loser)
            {
                var winningRecord = records[winner];
                var losingRecord = records[loser];
                winningRecord.Wins++;
                losingRecord.Losses++;
                records[winner] = winningRecord;
                records[loser] = losingRecord;
            }

            int settledFps = 0, settledFpsAi = 0;
            if (GameType == LegacyOpeningConfig.Game.FPS)
            {
                foreach (var (fixture, winner) in fpsAiWinners)
                    if (fixture.SeasonId == seasonId && fixture.Date.Date <= date)
                    {
                        int first = ResolveFixtureClub(fixture.ScheduledClub1Id).Id;
                        int second = ResolveFixtureClub(fixture.ScheduledClub2Id).Id;
                        RecordWin(winner, winner == first ? second : first);
                        settledFpsAi++;
                    }
                foreach (var (fixture, result) in fpsPlayerResults)
                    if (fixture != beforeResult && fixture.RegularFixture is { } regular && regular.SeasonId == seasonId && fixture.Date.Date <= date)
                    {
                        int winner = result.WinnerTeamId;
                        RecordWin(winner, winner == fixture.Team1Id ? fixture.Team2Id : fixture.Team1Id);
                        settledFps++;
                    }
            }

            foreach (var result in settled)
                RecordWin(result.WinnerTeamId, result.WinnerSide == 0 ? result.Fixture.Team2Id : result.Fixture.Team1Id);
            foreach (var result in settledAi)
            {
                int first = ResolveFixtureClub(result.Fixture.ScheduledClub1Id).Id;
                int second = ResolveFixtureClub(result.Fixture.ScheduledClub2Id).Id;
                if (result.WinnerSide == 0)
                    RecordWin(first, second);
                else
                    RecordWin(second, first);
            }

            int Points(LeagueTeam team) => records[team.Id].Wins * 3 + records[team.Id].Draws;
            // A closed original season already records how ties were resolved. Local team IDs
            // differ from the original IDs and must not change its playoff opponents.
            var ranking = due.Length == schedule.Count ? ArchivedDivision(seasonId)?.ranking : null;
            var order = ranking == null
                ? participants.OrderByDescending(Points).ThenByDescending(team => team.Id).ToArray()
                : participants.OrderByDescending(Points).ThenBy(team => Array.IndexOf(ranking, team.ClubId)).ToArray();
            int playerRank = Array.FindIndex(order, team => team.Id == playerId);
            if (playerRank >= 0 && ranking == null)
            {
                // EMSeason.SortRankData swaps the player with the first club tied on points.
                int firstTied = Array.FindIndex(order, team => Points(team) == Points(order[playerRank]));
                (order[firstTied], order[playerRank]) = (order[playerRank], order[firstTied]);
            }
            var rows = order.Select((team, index) => new LegacyOpeningStandings.Entry(index + 1, team, team.Id == playerId,
                records[team.Id])).ToArray();
            int aiCount = settledAi.Length + settledFpsAi;
            return new LegacyOpeningStandings(date, seasonId, due.Length, settled.Length + settledFps + aiCount, dueAi, aiCount, rows);
        }
    }
}
