using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using Cup = ESportsClub.Club.LegacyOpeningWorldCup;
using MatchResult = ESportsClub.Club.LegacyOpeningMobaResult;
using PlayerFixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningWorldCupPlayerValidation
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly DateTime FirstDay = new(2018, 6, 9);

        public static void Run()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("World Cup Player", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, 17729, 38467);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            var player = league.Teams[config.PlayerSlotIndex];
            var pool = league.GetWorldMobaTeams();
            var definition = Cup.Load(Cup.MidSeason, 2018);
            Require(definition.FirstMatch == FirstDay.AddHours(11) && definition.KnockoutDates.Count == 2,
                "Use the original 2018 calendar and two-round BO5 bracket.");

            // Supply the qualification boundary deliberately: the test club takes the first 211 rank.
            // All seeded identities, the group draw, fixtures and AI games use the production data and rules.
            var ranks = new Dictionary<int, IReadOnlyList<int>>();
            string[] topNations = { "CHN", "KOR", "GER", "USA", "AUS" };
            for (int i = 0; i < topNations.Length; i++)
            {
                var division = (LegacyOpeningConfig)typeof(LegacyOpeningConfig).GetMethod("LoadCupOpponentLeague",
                    BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { topNations[i], 4 });
                var teams = division.ClubSlots.Select(slot => pool.Single(team => team.OriginalSlotClubId == slot.ClubId).Id).ToArray();
                if (i == 0)
                    teams[0] = player.Id;
                ranks.Add(division.LeagueId, teams);
            }
            var reporting = new Dictionary<int, LegacyOpeningStandings>();
            Require(definition.TryCreateGroupStage(definition.QualificationDate, ranks, player.Id,
                pool.Select(team => team.Id).ToArray(), new LegacyMobaRandom(1729), out var groups),
                "The original qualification rules admit the 211 winner.");
            object edition = InstallEdition(league, definition, groups, reporting, pool);

            var openingFixtures = PlayerFixtures(league, FirstDay);
            Require(openingFixtures.Length == 3 && openingFixtures.SequenceEqual(PlayerFixtures(league, FirstDay)) &&
                openingFixtures.All(fixture => fixture.Date == FirstDay.AddHours(11) && fixture.Team1Id == player.Id &&
                    fixture.BestOf == 1 && fixture.IsWorldCup),
                "The player has three stable, distinct same-day BO1 fixtures and no altered start time.");
            int[] ids = openingFixtures.Select(fixture => (int)Read(fixture, "MatchId")).ToArray();
            Require(ids.SequenceEqual(ids.Distinct().OrderBy(id => id)) && ids.All(id => id / 1000 == FirstDay.DayOfYear),
                "The date query keeps the original match IDs and their order.");
            var first = openingFixtures[0];
            var opponent = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetWorldCupOpponent", first.Team2Id);
            Require(opponent.Id == first.Team2Id &&
                (string)Invoke(league, "GetWorldCupCompetitionName", first) == definition.Name &&
                (string)Invoke(league, "GetWorldCupRoundName", first) == "小组赛" &&
                (bool)Invoke(league, "WorldCupPlayerOnOriginalFirst", first) ==
                    (groups.Matches.Single(match => match.Id == ids[0]).FirstTeamId == player.Id) &&
                (int)Read(groups.GetStandings(0).Single(row => row.TeamId == player.Id), "Played") == 0,
                "The fixture query resolves the actual foreign opponent and original side without simulating.");
            Require(!Awards(league, FirstDay.AddDays(8)).Any(), "A preview cannot trigger world cup awards.");

            RestoreGame(league, first, player, opponent, 1);
            var groupProgress = groups.GetStandings(0).Single(row => row.TeamId == player.Id);
            Require(groupProgress.Played == 1 && groupProgress.Points == 1 && groupProgress.AverageRating == 7.5f &&
                PlayerFixtures(league, FirstDay).SequenceEqual(openingFixtures),
                "The terminal BO1 records its actual scorecard KDA once and keeps all same-day identities.");
            Invoke(league, "RecordWorldCupPlayerResult", first);
            Require(groups.GetStandings(0).Single(row => row.TeamId == player.Id).Played == 1,
                "A repeated completion callback cannot count the result twice.");

            foreach (var day in groups.Matches.Select(match => match.Date.Date).Distinct())
            {
                Invoke(league, "PrepareWorldCupPlayerResult", day, 2018000037);
                foreach (var fixture in PlayerFixtures(league, day).Where(fixture => league.GetMobaResult(fixture) == null))
                    RestoreGame(league, fixture, player, (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetWorldCupOpponent", fixture.Team2Id), 1);
            }
            var semiDay = definition.KnockoutDates[0].Date;
            var finalDay = definition.KnockoutDates[1].Date;
            var semifinal = PlayerFixtures(league, semiDay).Single();
            Require(semifinal.BestOf == 5 && (string)Invoke(league, "GetWorldCupRoundName", semifinal) == "半决赛",
                "Group results seed the original BO5 semifinal.");
            Invoke(league, "PrepareWorldCupPlayerResult", semiDay, 2018000037);
            var contender = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetWorldCupOpponent", semifinal.Team2Id);
            RestoreGame(league, semifinal, player, contender, 1);
            RestoreGame(league, semifinal, player, contender, 2);
            Require(league.GetMobaResult(semifinal) == null && PlayerFixtures(league, finalDay).Length == 0,
                "A BO5 cannot advance the player on two wins.");
            RestoreGame(league, semifinal, player, contender, 3);
            var series = ((IDictionary)Read(edition, "results"))[(int)Read(semifinal, "MatchId")];
            string ratingField = (bool)Invoke(league, "WorldCupPlayerOnOriginalFirst", semifinal) ? "FirstRating" : "SecondRating";
            Require((float)Read(series, ratingField) == 22.5f,
                "The official BO5 tiebreak sums ratings from each completed map's player rows.");

            var final = PlayerFixtures(league, finalDay).Single();
            Require(final.BestOf == 5 && (string)Invoke(league, "GetWorldCupRoundName", final) == "决赛",
                "The third actual win advances the player to the BO5 final.");
            Invoke(league, "PrepareWorldCupPlayerResult", finalDay, 2018000037);
            contender = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetWorldCupOpponent", final.Team2Id);
            for (int game = 1; game <= 3; game++)
                RestoreGame(league, final, player, contender, game);
            var status = league.GetWorldCupStatus(Cup.MidSeason, finalDay);
            Require(status.ChampionTeamId == player.Id && status.SettledPlayerMatches.Count == 11 &&
                status.SettledAiMatches.Count == 37 && !Awards(league, finalDay).Any() &&
                Awards(league, finalDay.AddDays(1)).SequenceEqual(new[] { (Cup.MidSeason, 1, finalDay.AddDays(1)) }),
                "Only the real completed edition produces the next-day championship award.");
            var save = ((IEnumerable)Invoke(league, "CaptureWorldCupCareer", finalDay)).Cast<object>().Single();
            Require((int)Read(save, "year") == 2018 && ((Array)Read(save, "participants")).Length == 10 &&
                ((Array)Read(save, "results")).Length == 37,
                "The edition key and real AI results are saved separately from the generic player game log.");
            Debug.Log("Qualified 2018 world cup player passed: identical-time BO1s, original side/KDA, three-win BO5 advancement and next-day award.");
        }

        private static object InstallEdition(LegacyOpeningLeague league, Cup definition, Cup.GroupStage groups,
            Dictionary<int, LegacyOpeningStandings> rankings, IEnumerable<LegacyOpeningLeague.LeagueTeam> roster)
        {
            object career = Read(league, "WorldCups");
            var type = career.GetType().GetNestedType("Edition", BindingFlags.NonPublic);
            var edition = Activator.CreateInstance(type, Instance, null, new object[] { league, definition, groups, rankings, roster }, null);
            ((IDictionary)Read(career, "editions")).Add((2018, definition.Id), edition);
            return edition;
        }

        private static void RestoreGame(LegacyOpeningLeague league, PlayerFixture fixture,
            LegacyOpeningLeague.LeagueTeam player, LegacyOpeningLeague.LeagueTeam opponent, int game)
        {
            MatchResult.PlayerStatistics[] Stats(LegacyOpeningLeague.LeagueTeam team, int kills, int deaths, int assists) =>
                team.Members.Take(5).Select(member => (MatchResult.PlayerStatistics)Activator.CreateInstance(
                    typeof(MatchResult.PlayerStatistics), Instance, null,
                    new object[] { member.Id, member.Draft.PlayerIdentity.Nickname, 1, kills, deaths, assists, 0, 0f }, null)).ToArray();
            var stats = (MatchResult.Scorecard)Activator.CreateInstance(typeof(MatchResult.Scorecard), Instance, null,
                new object[] { Stats(player, 2, 1, 1), Stats(opponent, 1, 2, 0) }, null);
            var result = (MatchResult)Activator.CreateInstance(typeof(MatchResult), Instance, null,
                new object[] { fixture, 1729, 0, 300, LegacyMobaMatchClock.EndReason.NexusDestroyed,
                    new MatchResult.TeamTotals(10, 4, 0), new MatchResult.TeamTotals(5, 2, 0), stats, game }, null);
            Require((bool)Invoke(league, "RestoreMobaResult", result), "A valid completed game enters the normal result log.");
            Invoke(league, "RecordWorldCupPlayerResult", fixture);
        }

        private static PlayerFixture[] PlayerFixtures(LegacyOpeningLeague league, DateTime day) =>
            ((IEnumerable<PlayerFixture>)Invoke(league, "GetWorldCupPlayerFixtures", day)).ToArray();

        private static IEnumerable<(int, int, DateTime)> Awards(LegacyOpeningLeague league, DateTime day) =>
            (IEnumerable<(int, int, DateTime)>)Invoke(league, "GetWorldCupAwardsDue", day);

        private static object Read(object target, string name) =>
            target.GetType().GetProperty(name, Instance) is { } property ? property.GetValue(target) :
                target.GetType().GetField(name, Instance).GetValue(target);

        private static object Invoke(object target, string name, params object[] values) => target.GetType().GetMethods(Instance)
            .Single(method => method.Name == name && method.GetParameters().Length == values.Length &&
                method.GetParameters().Select(parameter => parameter.ParameterType).Zip(values,
                    (type, value) => type.IsInstanceOfType(value)).All(matches => matches)).Invoke(target, values);

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
