using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using Cup = ESportsClub.Club.LegacyOpeningWorldCup;
using Fixture = ESportsClub.Club.LegacyRegularSchedule.Fixture;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningWorldCupValidation
    {
        private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        private const BindingFlags HiddenStatic = BindingFlags.NonPublic | BindingFlags.Static;
        private const int GameSeed = 32001, UnitySeed = 17301;
        private static readonly MethodInfo Simulate = typeof(LegacyOpeningLeague).GetMethod("SimulateAiMatch", Hidden, null,
            new[] { typeof(Fixture), typeof(Team), typeof(Team) }, null);

        public static void Run()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("World Cup Probe", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var simulator = new LegacyOpeningLeague(config, identity, GameSeed, UnitySeed);
            int openingClub = simulator.Teams[config.PlayerSlotIndex].ClubId;
            // The AI aging rules distinguish players from opponents by the confirmed team ID.
            simulator.SelectLeague(config.LeagueId);
            simulator.ConfirmTeam();
            var divisions = new[] { "CHN", "KOR", "GER", "USA", "AUS" }.Select(BuildDivision).ToArray();
            var teams = divisions.SelectMany(division => division.Rosters).ToDictionary(team => team.ClubId);
            var pool = teams.Keys.ToArray();
            foreach (int cupId in new[] { Cup.MidSeason, Cup.GlobalFinals })
            {
                var cup = Cup.Load(cupId, 2017);
                bool midSeason = cup.Id == Cup.MidSeason;
                Require(cup.RequiredLeagueRanks.Keys.OrderBy(id => id).SequenceEqual(Enumerable.Range(211, 5)) &&
                    cup.RequiredLeagueRanks.Values.All(rank => rank == (midSeason ? 2 : 3)) &&
                    cup.QualificationDate == new DateTime(2017, midSeason ? 6 : 12, 1) &&
                    cup.FirstMatch == new DateTime(2017, midSeason ? 6 : 12, midSeason ? 9 : 11, 11, 0, 0),
                    "The original cup must use all five top divisions at the start of its qualifying month.");
                int[] knockoutDays = midSeason ? new[] { 14, 16 } : new[] { 18, 19, 21 };
                Require(cup.KnockoutDates.SequenceEqual(knockoutDays.Select(day =>
                    new DateTime(2017, midSeason ? 6 : 12, day, 11, 0, 0))), "The original BO5 dates and kickoff times must match.");
                var partial = new Dictionary<int, IReadOnlyList<int>> { { 231, simulator.Teams.Select(team => team.ClubId).ToArray() } };
                Require(!cup.TryCreateGroupStage(cup.QualificationDate, partial, openingClub, pool, null, out _),
                    "A real 231 table cannot substitute for the five first-tier league tables.");

                // The test runs the original configured teams through the migrated AI match rules.
                // Its ranks are competition results delivered to the resolver, rather than fixed names or canned placings.
                var ranks = divisions.ToDictionary(division => division.Config.LeagueId,
                    division => CurrentRanks(division, cup.QualificationDate, simulator));
                int chineseFirst = ranks[211][0];
                var random = new LegacyMobaRandom(40102);
                Require(cup.TryCreateGroupStage(cup.QualificationDate, ranks, chineseFirst, pool, random, out var groups) &&
                    groups.PlayerMustEnter && groups.Participants[0][0] == chineseFirst,
                    "The first-ranked Chinese top-division side must enter by its original compulsory slot.");
                Require(cup.TryCreateGroupStage(cup.QualificationDate, ranks, openingClub, pool,
                    new LegacyMobaRandom(40102), out var openingGroups) && !openingGroups.PlayerMustEnter &&
                    openingGroups.Participants.All(group => !group.Contains(openingClub)),
                    "An ordinary 231 career cannot insert its club into either world cup.");
                int[] teamOrder = !midSeason ? VerifyGlobalWildcard(groups, ranks, pool, chineseFirst, random) :
                    new[] { ranks[211][0], ranks[212][0], ranks[213][0], ranks[214][0], ranks[215][0],
                        ranks[211][1], ranks[212][1], ranks[213][1], ranks[214][1], ranks[215][1] };
                Require(groups.Participants.SelectMany(group => group).SequenceEqual(teamOrder) &&
                    groups.Matches.Count == (midSeason ? 45 : 48) && groups.CreateKnockout() == null &&
                    groups.Matches.All(match => match.BestOf == 1 && match.Date.Hour == 11),
                    "The actual seeds must enter the original round-robin group schedule before a knockout exists.");
                Require(groups.Matches.Where(match => match.Group == 0 && match.Round == 0)
                    .SelectMany(match => new[] { match.FirstTeamId, match.SecondTeamId }).SequenceEqual(
                        Enumerable.Range(0, groups.Participants[0].Count / 2)
                            .SelectMany(slot => new[] { teamOrder[slot], teamOrder[groups.Participants[0].Count - 1 - slot] })),
                    "The original opening round must pair the entrants in the exact configured rotation.");
                var results = new Dictionary<int, LegacyOpeningAiMatchResult>();
                foreach (var match in groups.Matches)
                {
                    var result = RunMatch(simulator, cup.Id, match, teams);
                    results.Add(match.Id, result);
                    float blue = result.Team1Players.Sum(Rating);
                    float red = result.Team2Players.Sum(Rating);
                    Require(groups.TryRecordMatch(match.Id, result.WinnerSide, blue, red) &&
                        !groups.TryRecordMatch(match.Id, result.WinnerSide, blue, red),
                        "A completed real group result must be counted exactly once.");
                }
                VerifyRatings(groups, results);
                VerifyKnockout(cup, groups, simulator, teams);
                Debug.Log($"World cup {cup.Id} {cup.Name}: {groups.Matches.Count} actual group simulations and " +
                    $"{(midSeason ? 3 : 7)} original BO5 knockout fixtures verified.");
            }
        }

        private static void VerifyRatings(Cup.GroupStage stage, Dictionary<int, LegacyOpeningAiMatchResult> results)
        {
            for (int group = 0; group < stage.Participants.Count; group++)
            {
                var table = stage.GetStandings(group);
                foreach (var standing in table)
                {
                    var games = stage.Matches.Where(match => match.FirstTeamId == standing.TeamId ||
                        match.SecondTeamId == standing.TeamId).Select(match =>
                    {
                        var result = results[match.Id];
                        bool first = match.FirstTeamId == standing.TeamId;
                        return (Won: result.WinnerSide == (first ? 0 : 1),
                            Rating: (first ? result.Team1Players : result.Team2Players).Sum(Rating));
                    }).ToArray();
                    Require(standing.Points == games.Count(game => game.Won) &&
                        Mathf.Abs(standing.AverageRating - games.Average(game => game.Rating)) < 0.00001f,
                        "Each group's points and rating must come from the actual matches played by that team.");
                }
                for (int i = 1; i < table.Count; i++)
                    Require(table[i - 1].Points > table[i].Points ||
                        table[i - 1].Points == table[i].Points && table[i - 1].AverageRating >= table[i].AverageRating,
                        "The original higher average team rating must break group-stage points ties.");
            }
        }

        private static int[] VerifyGlobalWildcard(Cup.GroupStage stage, Dictionary<int, IReadOnlyList<int>> ranks,
            int[] pool, int player, LegacyMobaRandom actual)
        {
            int[] ranked =
            {
                ranks[211][0], ranks[213][1], ranks[214][0], ranks[215][1],
                ranks[211][2], ranks[212][0], ranks[214][2], ranks[213][2],
                ranks[211][1], ranks[215][0], ranks[214][1], ranks[212][2],
                ranks[212][1], ranks[215][2], ranks[213][0]
            };
            var expected = new LegacyMobaRandom(40102);
            var candidates = pool.ToList();
            int selected;
            do
            {
                int index = expected.Next() % candidates.Count;
                selected = candidates[index];
                candidates.RemoveAt(index);
            }
            while (selected == player || ranked.Contains(selected));
            Require(stage.Participants[3][3] == selected && actual.Next() == expected.Next(),
                "RAND-ALL must consume rejected player and prior entrants in the original draw order.");
            return ranked.Append(selected).ToArray();
        }

        private static void VerifyKnockout(Cup cup, Cup.GroupStage stage, LegacyOpeningLeague simulator,
            Dictionary<int, Team> teams)
        {
            var ranks = stage.Participants.Select((_, group) => stage.GetStandings(group)).ToArray();
            Require(ranks.SelectMany(group => group).All(row => row.Played == (cup.Id == Cup.MidSeason ? 9 : 6)) &&
                ranks.SelectMany(group => group).Sum(row => row.Points) == stage.Matches.Count,
                "The original group phases must award a single point per win and complete every round.");
            int Rank(int group, int position) => ranks[group][position].TeamId;
            var expected = cup.Id == Cup.MidSeason ? new[] { Rank(0, 0), Rank(0, 3), Rank(0, 1), Rank(0, 2) } :
                new[] { Rank(0, 0), Rank(1, 1), Rank(2, 0), Rank(3, 1), Rank(0, 1), Rank(1, 0), Rank(2, 1), Rank(3, 0) };
            var bracket = stage.CreateKnockout();
            Require(bracket.Matches.SelectMany(match => new[] { match.FirstTeamId, match.SecondTeamId }).SequenceEqual(expected),
                "The actual qualifying ranks must fill the original APS or GPS knockout order.");
            var winners = new Dictionary<(int Round, int Slot), int>();
            while (bracket.ChampionTeamId == null)
            {
                var match = bracket.Matches.First(entry => bracket.GetSeriesScore(entry.Id) == null);
                Require(match.Date == cup.KnockoutDates[match.Round] && match.BestOf == 5 &&
                    !bracket.TryRecordSeries(match.Id, 2, 1), "An original BO5 pair must reach three wins before it can advance.");
                if (match.Round > 0)
                    Require(match.FirstTeamId == winners[(match.Round - 1, match.Slot * 2)] &&
                        match.SecondTeamId == winners[(match.Round - 1, match.Slot * 2 + 1)],
                        "The knockout must take the winners of exactly its two feeder series.");
                var result = RunMatch(simulator, cup.Id, match, teams);
                int blue = result.WinnerSide == 0 ? 3 : result.LosingWins;
                int red = result.WinnerSide == 1 ? 3 : result.LosingWins;
                Require(bracket.TryRecordSeries(match.Id, blue, red) && bracket.GetSeriesScore(match.Id) == (blue, red) &&
                    !bracket.TryRecordSeries(match.Id, blue, red), "Record each played BO5 and its actual score only once.");
                winners.Add((match.Round, match.Slot), result.WinnerSide == 0 ? match.FirstTeamId : match.SecondTeamId);
            }
            Require(winners.Count == (cup.Id == Cup.MidSeason ? 3 : 7) &&
                bracket.ChampionTeamId == winners[(cup.KnockoutDates.Count - 1, 0)] &&
                ReferenceEquals(stage.CreateKnockout(), bracket),
                "The actual final result, with no automatic bye, must award the world cup winner.");
        }

        private static (LegacyOpeningConfig Config, Team[] Rosters) BuildDivision(string nation)
        {
            var config = (LegacyOpeningConfig)typeof(LegacyOpeningConfig).GetMethod("LoadCupOpponentLeague", HiddenStatic)
                .Invoke(null, new object[] { nation, 4, LegacyOpeningConfig.Game.MOBA });
            var roster = new LegacyStarterRoster(config, GameSeed ^ config.LeagueId, UnitySeed ^ config.LeagueId);
            var squads = ((LegacyStarterRoster.Starter Member, LegacyOpeningContracts.Terms Contract)[][])
                typeof(LegacyStarterRoster).GetMethod("CreateAiRosters", Hidden).Invoke(roster, null);
            var identity = ((string Badge, string Region)[])typeof(LegacyStarterRoster).GetMethod("CreateLeagueClubIdentity", Hidden)
                .Invoke(roster, null);
            var profiles = (IDictionary)typeof(LegacyOpeningConfig).GetProperty("MobaTactics", Hidden).GetValue(config);
            object rules = typeof(LegacyOpeningConfig).GetProperty("StarterRules", Hidden).GetValue(config);
            object development = rules.GetType().GetField("Development", BindingFlags.Public | BindingFlags.Instance).GetValue(rules);
            var teams = new Team[squads.Length];
            for (int i = 0; i < teams.Length; i++)
            {
                var slot = config.ClubSlots[i];
                int id = slot.ClubId;
                var members = squads[i].Select((entry, position) => New<Member>(200000 + id * 100 + position, id, entry.Member,
                    entry.Contract, 0, entry.Member.Growth.Personality, entry.Member.Growth.TeamClaims,
                    new Dictionary<int, float>())).ToArray();
                var tactics = New<LegacyOpeningMobaTactics>(profiles[slot.TeamTemplateId], members.Length, development);
                teams[i] = New<Team>(id, id, id, slot.Name, identity[i].Badge, slot.Nation, identity[i].Region, members, tactics);
            }
            return (config, teams);
        }

        private static IReadOnlyList<int> CurrentRanks((LegacyOpeningConfig Config, Team[] Rosters) division, DateTime day,
            LegacyOpeningLeague simulator)
        {
            var (config, teams) = division;
            int season = config.SeasonStartDays.TakeWhile(start => start <= day.DayOfYear).Count() - 1;
            var signed = teams.Reverse().Select(team => team.ClubId).ToArray();
            var fixtures = (IReadOnlyList<Fixture>)typeof(LegacyRegularSchedule).GetMethod("BuildSeason", HiddenStatic)
                .Invoke(null, new object[] { config, day.Year, season, signed });
            var byId = teams.ToDictionary(team => team.ClubId);
            var points = signed.ToDictionary(id => id, _ => 0);
            foreach (var fixture in fixtures.Where(fixture => fixture.Date < day))
            {
                var result = (LegacyOpeningAiMatchResult)Simulate.Invoke(simulator, new object[]
                {
                    fixture, byId[fixture.ScheduledClub1Id], byId[fixture.ScheduledClub2Id]
                });
                points[result.WinnerSide == 0 ? fixture.ScheduledClub1Id : fixture.ScheduledClub2Id] += 3;
            }
            return points.Keys.OrderByDescending(id => points[id]).ThenByDescending(id => id).ToArray();
        }

        private static LegacyOpeningAiMatchResult RunMatch(LegacyOpeningLeague simulator, int cupId, Cup.Match match,
            Dictionary<int, Team> teams)
        {
            var fixture = New<Fixture>(match.Date.Year * 1000000 + cupId, match.Id, match.Round, 0, 1,
                match.FirstTeamId, match.SecondTeamId, match.BestOf, match.Date);
            return (LegacyOpeningAiMatchResult)Simulate.Invoke(simulator,
                new object[] { fixture, teams[match.FirstTeamId], teams[match.SecondTeamId] });
        }

        private static float Rating(LegacyOpeningAiMatchResult.MemberKda player) =>
            (player.Kills + player.Assists) / (float)(player.Deaths + 1);

        private static T New<T>(params object[] arguments) =>
            (T)Activator.CreateInstance(typeof(T), Hidden, null, arguments, null);

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
