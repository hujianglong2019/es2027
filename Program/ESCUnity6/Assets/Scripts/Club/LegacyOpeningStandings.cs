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
        public int DueMatches { get; }
        public int SettledMatches { get; }
        public int DueAiMatches { get; }
        public int SettledAiMatches { get; }
        public IReadOnlyList<Entry> Rows { get; }

        internal LegacyOpeningStandings(DateTime date, int due, int settled, int dueAi, int settledAi, Entry[] rows)
        {
            (ThroughDate, DueMatches, SettledMatches, DueAiMatches, SettledAiMatches) = (date, due, settled, dueAi, settledAi);
            Rows = Array.AsReadOnly(rows);
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        public LegacyOpeningStandings GetStandings(DateTime throughDate)
        {
            RequireStage(OpeningStage.Confirmed);
            var date = throughDate.Date;
            int playerId = PlayerTeam.Id;
            var due = RegularFixtures.Where(fixture => fixture.Date.Date <= date).ToArray();
            int dueAi = due.Count(IsAiFixture);
            var settled = matchResults.Values.Where(result => result.Fixture.RegularFixture.HasValue &&
                result.Fixture.Date.Date <= date).ToArray();
            var settledAi = aiMatchResults.Values.Where(result => result.Fixture.Date.Date <= date).ToArray();

            var records = Teams.ToDictionary(team => team.Id, _ => (Wins: 0, Draws: 0, Losses: 0));
            void RecordWin(int winner, int loser)
            {
                var winningRecord = records[winner];
                var losingRecord = records[loser];
                winningRecord.Wins++;
                losingRecord.Losses++;
                records[winner] = winningRecord;
                records[loser] = losingRecord;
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
            var order = Teams.OrderByDescending(Points).ThenByDescending(team => team.Id).ToArray();
            int playerRank = Array.FindIndex(order, team => team.Id == playerId);
            int firstTied = Array.FindIndex(order, team => Points(team) == Points(order[playerRank]));

            // EMSeason.SortRankData swaps the player with the first club tied on points.
            (order[firstTied], order[playerRank]) = (order[playerRank], order[firstTied]);
            var rows = order.Select((team, index) => new LegacyOpeningStandings.Entry(index + 1, team, team.Id == playerId,
                records[team.Id])).ToArray();
            return new LegacyOpeningStandings(date, due.Length, settled.Length + settledAi.Length, dueAi, settledAi.Length, rows);
        }
    }
}
