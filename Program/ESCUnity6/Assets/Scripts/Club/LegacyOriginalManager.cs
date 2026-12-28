using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using static ESportsClub.Club.LegacyOriginalRecords;

namespace ESportsClub.Club
{
    // Inputs for the initial club, independent of the original object graph. A resumed slot does not
    // depend on the source file. Later season transactions are still recorded by the normal journals.
    [Serializable]
    internal sealed partial class LegacyOriginalManager
    {
        [Serializable]
        internal sealed class Skill
        {
            public int effect, hero, character, stars, hidden;
        }

        [Serializable]
        internal sealed class Contract
        {
            public long start, salary, penalty, matchBonus, seasonBonus, fee;
            public int days, seasons, roster;
        }

        [Serializable]
        internal sealed class Player
        {
            public int id, template, nation, potential, fans, endurance, maximum, experienceLimit, attitude,
                patience, conversation, capacity;
            public float body, mind, experience, personality;
            public long birth;
            public string first, last, nickname, display, figure, customFigure, region;
            public string[] positions, styles;
            public float[] abilities, aging;
            public int[] traits, claims, targets, potentialClaims, relationIds;
            public float[] relationValues;
            public Contract[] contracts;
            public Skill[] skills;
            public Development development;
        }

        public string originalCopyId, project, clubName, manager, badge, nation, region;
        public long day, start, funds;
        public int competition, firstSlot, seasonSlot, finance, followers, credit, cupPoints, sourceTeam;
        public bool hasCredit;
        public Player[] squad;

        private static InvalidDataException Invalid(string field) =>
            new("Invalid original manager data (" + field + ").");

        private static DateTime Date(Row row, string field)
        {
            if (row.Value(field) is not long raw)
                throw Invalid(field);
            return new DateTime(raw & 0x3fffffffffffffffL);
        }

        private static long Money(Row row, string field) =>
            row.Value(field) is long amount ? amount : throw Invalid(field);

        private static string Optional(Row row, string field) =>
            row.Has(field) && row.Value(field) != null ? row.Text(field) : "";

        private static int[] Numbers(Row row, string field, int limit) =>
            row.Value(field) == null ? Array.Empty<int>() : row.ArrayOf(field, limit).Select(Number).ToArray();

        private static string[] Codes(Row row, string field) =>
            row.Value(field) == null ? Array.Empty<string>() : row.ArrayOf(field, 64).Select(item =>
                item is string code && code.Length <= 64 && !code.Any(char.IsControl) ? code : throw Invalid(field)).ToArray();

        private static float[] Ratings(Row row, string field) =>
            row.Value(field) == null ? Array.Empty<float>() : row.ArrayOf(field, 16).Select(value =>
                value is float rating && float.IsFinite(rating) ? rating : throw Invalid(field)).ToArray();

        private static IEnumerable<Row> Rows(Row parent, string field, int limit)
        {
            foreach (var item in parent.List(field, limit))
                yield return item as Row ?? throw Invalid(field);
        }

        private static IEnumerable<Row> Entries(Row parent, string field, int limit)
        {
            foreach (var pair in parent.Pairs(field, limit))
                yield return pair.Value("value") as Row ?? throw Invalid(field);
        }

        private static Contract ReadContract(Row row, int member)
        {
            if (row.Type != "ContractPlayerData" || row.Integer("memberId") != member)
                throw Invalid("contract owner");
            return new Contract
            {
                start = Date(row, "startDate").Date.Ticks, salary = Money(row, "salary"),
                days = row.Integer("daylength"), seasons = row.Integer("seasons"), penalty = Money(row, "penalty"),
                matchBonus = Money(row, "matchBonus"), seasonBonus = Money(row, "seasonBonus"),
                fee = Money(row, "signOnFee"), roster = row.Integer("lineUpType")
            };
        }

        private static Player ReadPlayer(Row member, int team)
        {
            var data = member.Child("_data", "TeamMemberData");
            int id = data.Integer("id");
            if (member.Integer("_teamId") != team || !DateTime.TryParseExact(data.Text("birth", 10),
                    "yyyy.M.d", CultureInfo.InvariantCulture, DateTimeStyles.None, out var born))
                throw Invalid("player identity");
            var relations = member.Pairs("_relationValue", 1024).ToArray();
            return new Player
            {
                id = id, template = data.Integer("dataRandomId"), nation = data.Integer("nation"),
                birth = born.Ticks, region = data.Text("region"), first = data.Text("firstName"),
                last = data.Text("lastName"), nickname = data.Text("nickName"), display = data.Text("name"),
                figure = data.Text("figure"), customFigure = Optional(data, "customfigure"),
                positions = Codes(data, "position"), styles = Codes(data, "style"),
                abilities = Ratings(data, data.Has("_ability") ? "_ability" : "ability"),
                potential = data.Integer("potential"), fans = data.Integer("fans"),
                body = data.Real("bodyEndurance"), mind = data.Real("mentalEndurance"),
                maximum = data.Integer("endurance"), endurance = member.Integer("_enduranceCurrent"),
                experienceLimit = data.Integer("experienceMax"), experience = member.Real("_experienceCurrent"),
                personality = data.Real("personality"), attitude = data.Integer("contractAttitude"),
                patience = data.Integer("patience"), conversation = data.Integer("conversationPoolID"),
                claims = Numbers(data, "teamClaim", 128), traits = Numbers(data, "characteristic", 64),
                targets = Numbers(data, "upgradePotential", 64), potentialClaims = Numbers(data, "upgradeClaim", 64),
                capacity = data.Has("_skillLimit") ? data.Integer("_skillLimit") : 0,
                aging = Ratings(member, "abilityAging"),
                relationIds = relations.Select(pair => pair.Integer("key")).ToArray(),
                relationValues = relations.Select(pair => pair.Real("value")).ToArray(),
                contracts = Rows(member, "_contracts", 128).Select(row => ReadContract(row, id)).ToArray(),
                skills = !member.Has("_skills") ? Array.Empty<Skill>() :
                    Rows(member, "_skills", 128).Select(skill => new Skill
                    {
                        effect = skill.Integer("skill"), hero = skill.Integer("hero"), character = skill.Integer("character"),
                        stars = skill.Integer("star"), hidden = skill.Integer("hideTimes")
                    }).ToArray()
            };
        }

        internal static bool TryRead(string path, out LegacyOriginalManager source)
        {
            source = null;
            try
            {
                var state = Read(path);
                if (state.day < state.start || !state.HasSeasons && (state.day >= new DateTime(2017, 6, 1).Ticks ||
                    state.competition != state.registeredCompetition || state.firstSlot != state.seasonSlot) ||
                    state.squad.Length != 5 || state.squad.Any(player => player.contracts.Length == 0) ||
                    state.history.Any(game => game.phase != 0 || game.score.Length != 2 || game.score.Sum() != 1) ||
                    state.project == "FPS" && state.history.Length != 0)
                    return false;
                source = state;
                return true;
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
                or ArgumentException or InvalidOperationException or OverflowException or KeyNotFoundException)
            {
                return false;
            }
        }

        internal static LegacyOriginalManager Read(string path)
        {
            using var guard = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var preview = LegacyOriginalSavePreview.Read(path);
            if (preview.Story)
                throw Invalid("mode");
            var game = LegacyOriginalRecords.Read(path, false, out string identity);
            var opening = game.Child("_newData", "NewGameData");
            var finance = game.Child("_finance", "EMFinance");
            var club = Entries(game, "_club", 2048).Select(row => row.Child("_data", "ClubData"))
                .Single(row => row.Integer("id") == preview.PlayerClubId);
            var teams = club.List("teams", 16).Select(Number).ToArray();
            if ((uint)preview.TeamIndex >= teams.Length)
                throw Invalid("club teams");
            int teamId = teams[preview.TeamIndex];
            var team = Entries(game, "_team", 2048).Select(row => row.Child("_data", "TeamData"))
                .Single(row => row.Integer("id") == teamId);
            if (team.Integer("clubId") != preview.PlayerClubId || team.Integer("game") != opening.Integer("gameType") ||
                Date(game, "_currentData").Date != preview.Day || Money(finance, "_circulatingFund") != preview.Funds ||
                game.Has("_bUseMod") && game.Value("_bUseMod") is not false)
                throw Invalid("club and summary");
            var entries = Entries(game, "_teamMember", 65536).Where(row => row.Integer("_teamId") == teamId)
                .ToDictionary(row => row.Child("_data", "TeamMemberData").Integer("id"));
            var players = team.List("members", 64).Select(Number).ToArray();
            if (players.Length != entries.Count || !players.All(entries.ContainsKey) ||
                players.Distinct().Count() != players.Length)
                throw Invalid("registered squad");
            var seasons = Entries(game, "_competition", 256).SelectMany(row => Rows(row, "season", 256))
                .Where(row => row.List("_teams", 128).Select(Number).Contains(teamId))
                .OrderBy(row => row.Integer("_startYear")).ThenBy(row => row.Integer("_startDayIndex")).ToArray();
            if (seasons.Length == 0)
                throw Invalid("season registration");
            int Slot(Row season) => Array.IndexOf(season.List("_teams", 128).Select(Number).ToArray(), teamId);
            var state = new LegacyOriginalManager
            {
                originalCopyId = identity, project = preview.Project, day = preview.Day.Ticks, start = preview.StartDay.Ticks,
                clubName = club.Text("name"), manager = Optional(opening, "nickName"), badge = club.Text("figure"),
                nation = preview.NationCode, region = club.Text("region"), followers = preview.Followers,
                competition = seasons[0].Integer("_competitionId"), sourceTeam = teamId, firstSlot = Slot(seasons[0]),
                seasonSlot = Slot(seasons[^1]), finance = (int)preview.OpeningFinance, funds = preview.Funds,
                credit = preview.Credit, cupPoints = preview.CupPoints, hasCredit = preview.HasFinanceStatus,
                squad = players.Select(id => ReadPlayer(entries[id], teamId)).ToArray()
            };
            state.ReadFinance(finance);
            state.ReadDevelopment(game, entries);
            state.ReadSeason(game, team, seasons[^1]);
            state.ReadAdministration(game, preview.PlayerClubId);
            state.ReadClubCalendar(game, seasons[^1], opening.Integer("gameType"));
            return state;
        }
    }
}
