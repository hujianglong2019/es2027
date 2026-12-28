using System;
using System.Linq;
using static ESportsClub.Club.LegacyOriginalRecords;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOriginalManager
    {
        [Serializable]
        internal sealed class Cup
        {
            public int id, firstDay, seed;
            public int[] groupSizes, clubs;
            public bool finished, locked;
        }

        [Serializable]
        internal sealed class Invitation
        {
            public int club, position, role, days, status;
            public string name;
            public bool read, deferred;
        }

        [Serializable]
        internal sealed class Letter
        {
            public long date;
            public int type, club, cup, season;
            public bool read, required, answered;
        }

        public Cup[] cups;
        public Letter[] mail;
        public Game[] friendlies;
        public Invitation[] training;
        public int[] deals, remaining, firstOffers, secondOffers;
        public int sponsor, tradeDay, trainingDay, week;
        public long signedOn, expires;

        private static Letter ReadLetter(Row row)
        {
            int type = row.Integer("tpye");
            var message = new Letter
            {
                type = type, date = Date(row, "time").Date.Ticks,
                read = row.Value("bRead") is true, required = row.Value("bMustResponed") is true,
                answered = row.Value("bResponed") is true
            };
            if (type == 800 && row.Value("data") is Row match)
                message.season = match.Integer("_seasonID");
            if (type == 1501 && row.Value("data") is Row invite)
                message.club = invite.Integer("_club");
            if (type is 1000 or 1001 or 1003 or 1004 && row.Value("data") is object[] &&
                row.ArrayOf("data", 8) is { Length: > 1 } parts && parts[1] is Row cup)
                message.cup = cup.Integer("cupID");
            return message;
        }

        private void ReadClubCalendar(Row game, Row season, int gameId)
        {
            var teams = season.List("_teams", 128).Select(Number).ToArray();
            var friend = game.Pairs("_friendlyMatch", 8).SingleOrDefault(pair => pair.Integer("key") == gameId);
            friendlies = friend == null || day >= new DateTime(2017, 6, 1).Ticks ? Array.Empty<Game>() :
                Rows(friend, "value", 128).Where(row => row.Value("_result") != null)
                    .Select(row => ReadGame(row, teams)).ToArray();
            var department = game.Child("_emailManager", "EMEmail");
            mail = Rows(department, "_email", 4096).Select(ReadLetter).ToArray();
            var clubs = Entries(game, "_team", 2048).Select(team => team.Child("_data", "TeamData"))
                .ToDictionary(team => team.Integer("id"), team => team.Integer("clubId"));
            int Club(Row participant)
            {
                int id = participant.Integer("_teamId");
                if (id == sourceTeam)
                    return 0;
                return clubs.TryGetValue(id, out int club) && club > 0 ? club : throw Invalid("unknown cup team");
            }
            cups = Rows(game, "_cup", 256).Where(cup => cup.Value("playerJoin") is true).Select(cup =>
            {
                var phase = Rows(cup, "phases", 16).FirstOrDefault() ?? throw Invalid("empty cup draw");
                var groups = Rows(phase, "_group", 32).Select(group => Rows(group, "_team", 64)
                    .Select(Club).ToArray()).ToArray();
                var draw = groups.SelectMany(group => group).ToArray();
                if (!draw.Contains(0) || draw.Distinct().Count() != draw.Length)
                    throw Invalid("invalid cup draw");
                return new Cup
                {
                    id = cup.Integer("cupID"), firstDay = cup.Integer("day"), seed = cup.Integer("seed"),
                    finished = cup.Value("finished") is true, locked = cup.Value("sponsorLocked") is true,
                    groupSizes = groups.Select(group => group.Length).ToArray(), clubs = draw
                };
            }).ToArray();

            var brands = game.Child("_sponsorManager", "EMSponsorManager");
            sponsor = brands.Integer("_sponsorContractId");
            if (sponsor > 0)
                sponsor = checked(brands.Integer("_sponsorContractLevel") * 1000 + sponsor);
            signedOn = Date(brands, "_sponsorStartDate").Date.Ticks;
            expires = Date(brands, "_sponsorEndDate").Date.Ticks;
            firstOffers = brands.List("_refreshCupsponsors1", 8).Select(Number).ToArray();
            secondOffers = brands.List("_refreshCupsponsors2", 8).Select(Number).ToArray();
            var contracts = brands.ArrayOf("_cupSponsors", 2).Select(item =>
                item as Row ?? throw Invalid("cup sponsor")).ToArray();
            deals = contracts.Select(row => row.Integer("id")).ToArray();
            remaining = contracts.Select(row => row.Integer("_leftCount")).ToArray();

            training = Array.Empty<Invitation>();
            if (game.Has("_communication") && game.Value("_communication") is Row contacts)
            {
                week = contacts.Integer("_trainWeek");
                tradeDay = contacts.Integer("_tradeDay");
                trainingDay = contacts.Integer("_trainDay");
                var names = Entries(game, "_club", 2048).Select(row => row.Child("_data", "ClubData"))
                    .ToDictionary(row => row.Integer("id"));
                training = Rows(contacts, "_trains", 128).Select(row =>
                {
                    int club = row.Integer("_club");
                    var message = mail.FirstOrDefault(letter => letter.type == 1501 && letter.club == club);
                    return new Invitation
                    {
                        club = club, name = names[club].Text("name"), position = row.Integer("_trainPosition"),
                        role = row.Integer("_trainHero"), status = row.Integer("_state"), days = row.Integer("_time"),
                        read = message?.read == true || row.Value("_beRead") is true, deferred = message?.answered == true
                    };
                }).ToArray();
            }
        }
    }
}
