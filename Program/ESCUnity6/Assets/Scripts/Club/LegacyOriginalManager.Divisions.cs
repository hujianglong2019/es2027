using System;
using System.Collections.Generic;
using System.Linq;
using static ESportsClub.Club.LegacyOriginalRecords;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOriginalManager
    {
        // Old seasons' _teams are updated in place for the next registration. The completed
        // round-robin and its ranked clubs, however, still describe the season that was played.
        [Serializable]
        internal sealed class Division
        {
            public int season;
            public int[] clubs, ranking;
            public Game[] regular;
            public int defender, challenger;
            public Game[] playoff;
        }

        public Division[] divisions;
        internal bool HasSeasons => divisions is { Length: > 0 };

        private void ReadClosedSeasons(Row game, Dictionary<int, int> clubs)
        {
            if (project != "MOBA" || day < new DateTime(2017, 6, 1).Ticks ||
                day >= new DateTime(2018, 7, 1).Ticks)
                return;
            int region = registeredCompetition / 100;
            var domestic = Entries(game, "_competition", 256).SelectMany(row => Rows(row, "season", 256))
                .Where(row => row.Integer("_competitionId") / 100 == region &&
                    row.Integer("_competitionId") % 100 is 11 or 21 or 31)
                .Select(row => ReadDivision(row, clubs)).OrderBy(item => item.season).ToArray();
            var player = domestic.Where(item => item.clubs.Contains(int.MaxValue)).ToArray();
            if (player.Length == 0 || domestic.Length != player.Length * 3 ||
                player[0].season % 100 is not (11 or 21) || player[^1].season != registeredSeason)
                throw Invalid("completed domestic seasons");
            competition = player[0].season % 1000;
            firstSlot = Array.IndexOf(player[0].clubs, int.MaxValue);
            seasonSlot = Array.IndexOf(player[^1].clubs, int.MaxValue);
            divisions = domestic;
            history = Array.Empty<Game>();
        }

        private Division ReadDivision(Row season, Dictionary<int, int> clubs)
        {
            int Club(int team) => team == sourceTeam ? int.MaxValue :
                clubs.TryGetValue(team, out int id) && id > 0 && id < int.MaxValue
                    ? id : throw Invalid("domestic club");
            var matches = Rows(season, "_matches", 1024).OrderBy(row => row.Integer("_matchId")).ToArray();
            var regular = matches.Where(row => row.Integer("_phase") == 0).ToArray();
            var playoffs = matches.Where(row => row.Integer("_phase") == 3).ToArray();
            var ranking = Rows(season, "_rankData", 128).Select(row => row.Integer("teamId")).ToArray();
            if (ranking.Length != 12 || ranking.Distinct().Count() != ranking.Length ||
                regular.Length != ranking.Length * (ranking.Length - 1) || playoffs.Length > 1 ||
                matches.Length != regular.Length + playoffs.Length || matches.Any(row => row.Value("_result") == null))
                throw Invalid("incomplete domestic season");

            // The original serialized players on side one even when their index was side two.
            // Only AI vs AI rows unambiguously associate an ID with its registration index.
            var bySlot = new int[ranking.Length];
            void Add(int slot, int team)
            {
                if ((uint)slot >= bySlot.Length || !ranking.Contains(team) || team <= 0 ||
                    bySlot[slot] != 0 && bySlot[slot] != team)
                    throw Invalid("original season slot");
                bySlot[slot] = team;
            }
            foreach (var row in regular)
            {
                int a = row.Integer("_team1Id"), b = row.Integer("_team2Id");
                if (a == sourceTeam || b == sourceTeam)
                    continue;
                Add(row.Integer("_team1IdIndex"), a);
                Add(row.Integer("_team2IdIndex"), b);
            }
            if (ranking.Contains(sourceTeam))
                Add(Array.IndexOf(bySlot, 0), sourceTeam);
            if (bySlot.Contains(0) || bySlot.Distinct().Count() != bySlot.Length)
                throw Invalid("missing original registration");
            int[] pair = playoffs.Length == 0 ? Array.Empty<int>() :
                new[] { playoffs[0].Integer("_team1Id"), playoffs[0].Integer("_team2Id") };
            if (pair.Contains(sourceTeam))
                throw Invalid("player playoff");
            return new Division
            {
                season = regular[0].Integer("_seasonId"),
                clubs = bySlot.Select(Club).ToArray(), ranking = ranking.Select(Club).ToArray(),
                regular = regular.Select(match => ReadGame(match, bySlot)).ToArray(),
                defender = pair.Length == 0 ? 0 : Club(pair[0]),
                challenger = pair.Length == 0 ? 0 : Club(pair[1]),
                playoff = playoffs.Select(match => ReadGame(match, pair)).ToArray()
            };
        }
    }
}
