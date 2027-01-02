using System;
using System.Linq;
using static ESportsClub.Club.LegacyOriginalRecords;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOriginalManager
    {
        [Serializable]
        internal sealed class Line
        {
            public int[] values;
        }

        [Serializable]
        internal sealed class Performance
        {
            public int member, kills, deaths, assists, economy;
        }

        [Serializable]
        internal sealed class Game
        {
            public long date;
            public int season, number, round, phase, first, second, winType, revenue;
            public int[] score, history, ticks, rounds;
            public Performance[] one, two;
        }

        public int registeredCompetition, registeredSeason, draftMode;
        public int[] instructions, lineup, bans, rooms;
        // Converted slots written before facility import must keep their Unity 6 order history.
        public bool hasFacilities;
        public int buildingRoom, buildingDays;
        public Line[] preferences;
        public Game[] history;

        private static Performance[] Results(Row result, string field, int team)
        {
            return result.ArrayOf(field, 16).Select(value =>
            {
                if (value is not Row row || row.Integer("teamId") != team)
                    throw Invalid("result lineup");
                return new Performance
                {
                    member = row.Integer("teamMemberId"), kills = row.Integer("kill"),
                    deaths = row.Integer("dead"), assists = row.Integer("assist"), economy = row.Integer("eco")
                };
            }).ToArray();
        }

        private static Game ReadGame(Row match, int[] teams)
        {
            var result = match.Child("_result", "EMMatch+DMatchResult");
            int team1 = match.Integer("_team1Id"), team2 = match.Integer("_team2Id");
            int first = Array.IndexOf(teams, team1), second = Array.IndexOf(teams, team2);
            if ((first < 0 || second < 0 || first == second) && match.Integer("_phase") == 0)
                throw Invalid("season teams");
            return new Game
            {
                date = Date(match, "_date").Date.Ticks, season = match.Integer("_seasonId"),
                number = match.Integer("_matchId"), round = match.Integer("_round"), phase = match.Integer("_phase"),
                first = first, second = second, winType = result.Integer("winType"), revenue = result.Integer("matchRevenue"),
                // Unity 5 wrote this field as "scroe". The player side was always moved to team1.
                score = Numbers(result, "scroe", 2), history = result.List("history", 16).Select(Number).ToArray(),
                ticks = result.List("totalTickCount", 16).Select(Number).ToArray(),
                rounds = result.Has("detailScore") && result.List("detailScore", 16).FirstOrDefault() is object[] values &&
                    values.Length == 2 ? values.Select(Number).ToArray() : Array.Empty<int>(),
                one = Results(result, "team1", team1), two = Results(result, "team2", team2)
            };
        }

        private void ReadSeason(Row game, Row team, Row season)
        {
            registeredCompetition = season.Integer("_competitionId");
            var teams = season.List("_teams", 128).Select(Number).ToArray();
            var matches = Rows(season, "_matches", 1024).ToArray();
            registeredSeason = matches.Length == 0 ? 0 : matches[0].Integer("_seasonId");
            history = matches.Where(row => row.Value("_result") != null).Select(row => ReadGame(row, teams)).ToArray();
            bool moba = project == "MOBA";
            var tactics = moba ? team.Child("mobaLineupData", "MobaLineupData") :
                team.Child("fpsLineupData", "FpsLineupData");
            instructions = Numbers(tactics, "teamInstruction", 16);
            lineup = Numbers(tactics, "lineup", 16);
            draftMode = game.Has("_bpStep") ? game.Integer("_bpStep") : 0;
            bans = moba ? Numbers(team, "banList", 6) : Array.Empty<int>();
            preferences = moba ? new[] { "top", "jug", "mid", "adc", "sup" }
                .Select(role => new Line { values = Numbers(team, role + "PickList", 9) }).ToArray() : Array.Empty<Line>();
            rooms = new int[10];
            hasFacilities = game.Has("_facilityLevel");
            if (hasFacilities)
            {
                buildingRoom = game.Integer("_roomBuilding");
                buildingDays = game.Integer("_roomBuildingDays");
            }
            foreach (var pair in game.Pairs("_roomLevel", 32))
            {
                int number = pair.Integer("key");
                if (number < 1 || number >= rooms.Length)
                    throw Invalid("room number");
                rooms[number] = pair.Integer("value");
            }
            if (hasFacilities && rooms[1] != game.Integer("_facilityLevel"))
                throw Invalid("facility base level");
        }
    }
}
