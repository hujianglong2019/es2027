using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;
using Fixture = ESportsClub.Club.LegacyRegularSchedule.Fixture;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private sealed class WorldAiDivision
        {
            internal readonly LegacyOpeningConfig Config;
            internal readonly LeagueTeam[] Teams;
            internal readonly Dictionary<int, IReadOnlyList<Fixture>> Seasons = new();
            internal readonly Dictionary<(int Season, int Match), LegacyOpeningAiMatchResult> Results = new();

            internal WorldAiDivision(LegacyOpeningConfig config, LeagueTeam[] teams, DateTime openingDate)
            {
                (Config, Teams) = (config, teams);
                Seasons.Add(0, LegacyRegularSchedule.BuildFirstSeason(config, openingDate));
            }
        }

        private sealed class WorldAiRegion
        {
            internal readonly WorldAiDivision[] Divisions;
            internal readonly Dictionary<int, LeagueTeam> Clubs;

            internal WorldAiRegion(WorldAiDivision[] divisions)
            {
                Divisions = divisions;
                Clubs = divisions.SelectMany(division => division.Teams).ToDictionary(team => team.ClubId);
            }
        }

        private readonly Dictionary<string, WorldAiDivision> worldAiDivisions = new();
        private readonly Dictionary<string, WorldAiRegion> worldAiRegions = new();
        private IReadOnlyList<(int Id, string Tag, int Count)> worldLeagueDefinitions;

        private IReadOnlyList<(int Id, string Tag, int Count)> WorldLeagueDefinitions()
        {
            if (worldLeagueDefinitions != null)
                return worldLeagueDefinitions;
            const string resource = "Configuration/LegacyOpening/CfgCompetition.lua";
            using var lua = new LuaEnv();
            using var scope = LuaConfigLoader.LoadScope(lua, Resources.Load<TextAsset>(resource) ??
                throw new InvalidDataException("The original competition definitions are missing."));
            using var rows = LegacyOpeningConfig.Table(scope, "CfgCompetition", resource);
            var definitions = new List<(int Id, string Tag, int Count)>();
            rows.ForEach<int, LuaTable>((id, row) =>
            {
                using (row)
                {
                    if (row.Get<string>("game") != GameType.ToString())
                        return;
                    int tier = LegacyOpeningConfig.Integer(row, "level", resource);
                    string division = row.Get<string>("division");
                    int count = LegacyOpeningConfig.Integer(row, "teamCount", resource);
                    definitions.Add((id, division + tier.ToString(CultureInfo.InvariantCulture), count));
                }
            });
            return worldLeagueDefinitions = definitions.OrderBy(division => division.Id).ToArray();
        }

        private WorldAiDivision GetWorldAiDivision(string tag)
        {
            if (worldAiDivisions.TryGetValue(tag, out var division))
                return division;
            var original = WorldLeagueDefinitions().Single(row => row.Tag == tag);
            string nation = tag[..^1] switch
            {
                "CN" => "CHN", "KR" => "KOR", "EU" => "GER", "NA" => "USA", "WC" => "AUS",
                "AS" => "CHN", "NASA" => "USA", "AFME" => "KSA",
                _ => throw new InvalidDataException($"Unknown original division '{tag}'.")
            };
            int level = tag[^1] - '0';
            var definition = LegacyOpeningConfig.LoadCupOpponentLeague(nation, level, GameType);
            if (definition.LeagueId != original.Id || definition.ClubSlots.Count != original.Count)
                throw new InvalidDataException($"The world league roster does not match its original division '{tag}'.");
            var generator = new LegacyStarterRoster(definition, gameSeed ^ definition.LeagueId, unitySeed ^ definition.LeagueId);
            var identities = generator.CreateLeagueClubIdentity();
            var rosters = generator.CreateAiRosters();
            var teams = definition.ClubSlots.Select((slot, index) =>
            {
                // Level-one club IDs start at 1, which also starts the migrated opening's local team IDs.
                int teamId = level == 1 ? 100000 + slot.ClubId : slot.ClubId;
                var members = rosters[index].Select((member, position) => new LeagueMember(
                    200000 + slot.ClubId * 100 + position, teamId, member.Member, member.Contract,
                    0, member.Member.Growth.Personality, member.Member.Growth.TeamClaims, NoRelations)).ToArray();
                return new LeagueTeam(teamId, slot.ClubId, slot.ClubId, slot.Name, identities[index].Badge,
                    slot.Nation, identities[index].Region, members, GameType == LegacyOpeningConfig.Game.FPS ? null : new LegacyOpeningMobaTactics(
                        definition.MobaTactics[slot.TeamTemplateId], members.Length, definition.StarterRules.Development));
            }).ToArray();
            worldAiDivisions.Add(tag, division = new WorldAiDivision(definition, teams, OpeningDate));
            return division;
        }

        /// <summary>Returns the original club-mode MOBA pool, with the player's club in its inherited slot.</summary>
        public IReadOnlyList<LeagueTeam> GetWorldMobaTeams() => GetWorldClubTeams();

        private IReadOnlyList<LeagueTeam> GetWorldClubTeams()
        {
            RequireStage(OpeningStage.Confirmed);
            var pool = new List<LeagueTeam>();
            foreach (var definition in WorldLeagueDefinitions())
            {
                // EMGame creates one team for each competition slot; promotions move those teams.
                var entrants = definition.Id == config.LeagueId ? bottomTeams :
                    definition.Id == GetMiddleRoster().Config.LeagueId ? GetMiddleRoster().Teams :
                    definition.Id == GetTopRoster().Config.LeagueId ? GetTopRoster().Teams :
                    GetWorldAiDivision(definition.Tag).Teams;
                if (entrants.Count != definition.Count)
                    throw new InvalidDataException($"Missing original world roster slots in league {definition.Id}.");
                pool.AddRange(entrants);
            }
            if (pool.Select(team => team.Id).Distinct().Count() != pool.Count)
                throw new InvalidDataException("The original world pool has duplicate teams.");
            return pool.AsReadOnly();
        }

        public IReadOnlyList<Fixture> GetWorldTopDivisionFixtures(int leagueId, DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            var top = GetTopRoster();
            string tag = WorldTopDivisionTag(leagueId);
            if (day.Year < OpeningDate.Year || day.Date > LastCareerCalendarDate)
                return Array.Empty<Fixture>();
            if (leagueId == top.Config.LeagueId)
            {
                if (GameType == LegacyOpeningConfig.Game.FPS)
                    return GetDomesticFixturesOn(leagueId, day);
                if (day.Date >= FirstCareerSeasonStartDate)
                    return GetCareerSeasonFixtures(leagueId, day);
                if (day.Year == Spring2023StartDate.Year)
                    return day.Date < Summer2023StartDate ? GetSpring2023Fixtures(leagueId, day) : GetSummer2023Fixtures(leagueId, day);
                if (day.Year == Spring2022StartDate.Year)
                    return day.Date < Summer2022StartDate ? GetSpring2022Fixtures(leagueId, day) : GetSummer2022Fixtures(leagueId, day);
                if (day.Year == Spring2021StartDate.Year)
                    return day.Date < Summer2021StartDate ? GetSpring2021Fixtures(leagueId, day) : GetSummer2021Fixtures(leagueId, day);
                if (day.Year == Spring2020StartDate.Year)
                    return day.Date < Summer2020StartDate ? GetSpring2020Fixtures(leagueId, day) : GetSummer2020Fixtures(leagueId, day);
                if (day.Year > WinterSeasonStartDate.Year)
                    return day.Date < Summer2019StartDate ? GetSpring2019Fixtures(leagueId, day) : GetSummer2019Fixtures(leagueId, day);
                if (day.Year == WinterSeasonStartDate.Year)
                    return day.Date < Summer2018StartDate ? GetSpring2018Fixtures(leagueId, day) : GetSummer2018Fixtures(leagueId, day);
                return day.Date < NextSeasonStartDate ? top.Fixtures : GetSummerRegularFixtures(leagueId, day);
            }
            return GetWorldForeignSchedule(tag, day);
        }

        public LegacyOpeningStandings GetWorldTopDivisionStandings(int leagueId, DateTime day)
        {
            var schedule = GetWorldTopDivisionFixtures(leagueId, day);
            if (schedule.Count == 0)
                return null;
            if (leagueId == GetTopRoster().Config.LeagueId)
            {
                if (GameType == LegacyOpeningConfig.Game.FPS)
                {
                    AdvanceFpsAiMatchesThrough(schedule, day);
                    return CalculateStandings(schedule, day.Date);
                }
                if (day.Date >= FirstCareerSeasonStartDate)
                    return GetCareerSeasonStandings(leagueId, day);
                if (day.Year == Spring2023StartDate.Year)
                    return day.Date < Summer2023StartDate ? GetSpring2023Standings(leagueId, day) : GetSummer2023Standings(leagueId, day);
                if (day.Year == Spring2022StartDate.Year)
                    return day.Date < Summer2022StartDate ? GetSpring2022Standings(leagueId, day) : GetSummer2022Standings(leagueId, day);
                if (day.Year == Spring2021StartDate.Year)
                    return day.Date < Summer2021StartDate ? GetSpring2021Standings(leagueId, day) : GetSummer2021Standings(leagueId, day);
                if (day.Year == Spring2020StartDate.Year)
                    return day.Date < Summer2020StartDate ? GetSpring2020Standings(leagueId, day) : GetSummer2020Standings(leagueId, day);
                if (day.Year > WinterSeasonStartDate.Year)
                    return day.Date < Summer2019StartDate ? GetSpring2019Standings(leagueId, day) : GetSummer2019Standings(leagueId, day);
                if (day.Year == WinterSeasonStartDate.Year)
                    return day.Date < Summer2018StartDate ? GetSpring2018Standings(leagueId, day) : GetSummer2018Standings(leagueId, day);
                if (day.Date >= NextSeasonStartDate)
                    return GetSummerStandings(leagueId, day);
                if (StartsInHigherLeague)
                {
                    AdvanceAiMatchesThrough(schedule, day);
                    return CalculateStandings(schedule, day.Date);
                }
                var top = GetTopLeague();
                return WorldAiTable(schedule, day, top.Teams, top.Results);
            }
            return GetWorldForeignStandings(WorldTopDivisionTag(leagueId), day);
        }

        private string WorldTopDivisionTag(int leagueId)
        {
            var tag = WorldLeagueDefinitions().FirstOrDefault(league => league.Id == leagueId).Tag;
            if (tag == null || !tag.EndsWith("4", StringComparison.Ordinal))
                throw new ArgumentOutOfRangeException(nameof(leagueId), leagueId, "Unknown original first-tier league.");
            return tag;
        }

        private IReadOnlyList<Fixture> GetWorldForeignSchedule(string tag, DateTime day)
        {
            var division = GetWorldAiDivision(tag);
            var region = GetWorldAiRegion(division.Config.Division);
            var startDays = division.Config.SeasonStartDays;
            int season = (day.Year - OpeningDate.Year) * startDays.Count + startDays.Count(start => day.DayOfYear >= start) - 1;
            for (int next = 1; next <= season; next++)
                if (!division.Seasons.ContainsKey(next))
                    StartForeignWorldSeason(region, next);
            return division.Seasons[season];
        }

        private IReadOnlyList<Fixture> GetWorldRetirementSchedule(WorldAiDivision division, DateTime day)
        {
            if (division.Config.Level != 1)
                return GetWorldForeignSchedule(division.Config.Division + division.Config.Level, day);

            var days = division.Config.SeasonStartDays;
            int split = days.Count(start => day.DayOfYear >= start) - 1;
            int season = (day.Year - OpeningDate.Year) * days.Count + split;
            if (!division.Seasons.TryGetValue(season, out var schedule))
            {
                // Original level-one leagues keep their registration slots between seasons.
                var signups = GetSignedClubIds(division.Seasons[0]).ToArray();
                division.Seasons.Add(season, schedule = LegacyRegularSchedule.BuildSeason(division.Config, day.Year, split, signups));
            }
            return schedule;
        }

        private LeagueTeam ResolveWorldRetirementClub(WorldAiDivision division, int clubId) => division.Config.Level == 1
            ? division.Teams.Single(team => team.OriginalSlotClubId == clubId)
            : GetWorldAiRegion(division.Config.Division).Clubs[clubId];

        private DateTime WorldRetirementSeasonClose(WorldAiDivision division, IReadOnlyList<Fixture> schedule, DateTime day)
        {
            var lastRound = schedule[^1].Date.Date;
            DateTime close = division.Config.RelegationRoundGaps.Count == 0 ? lastRound.AddDays(1) :
                lastRound.AddDays(division.Config.RelegationRoundGaps.Single());
            if (division.Config.HigherLeagueId == 0 || division.Config.PromotionPlayoffRanks.Count == 0)
                return close;
            var region = GetWorldAiRegion(division.Config.Division);
            var upper = region.Divisions.Single(item => item.Config.LeagueId == division.Config.HigherLeagueId);
            var upperSchedule = GetWorldRetirementSchedule(upper, day);
            DateTime upperEnd = upperSchedule[^1].Date.Date.AddDays(upper.Config.RelegationRoundGaps.Single());
            return upperEnd > close ? upperEnd : close;
        }

        private WorldAiDivision FindWorldRoster(int teamId) =>
            worldAiDivisions.Values.FirstOrDefault(division => division.Teams.Any(team => team.Id == teamId));

        private WorldAiRegion GetWorldAiRegion(string tag)
        {
            if (worldAiRegions.TryGetValue(tag, out var region))
                return region;
            // Original MOBA league levels 2–4 exchange clubs. Level 1 has no active promotion or relegation.
            var divisions = new[] { GetWorldAiDivision(tag + "2"), GetWorldAiDivision(tag + "3"), GetWorldAiDivision(tag + "4") };
            worldAiRegions.Add(tag, region = new WorldAiRegion(divisions));
            return region;
        }

        private LegacyOpeningStandings GetWorldForeignStandings(string tag, DateTime day)
        {
            var schedule = GetWorldForeignSchedule(tag, day);
            var division = GetWorldAiDivision(tag);
            var clubs = GetWorldAiRegion(division.Config.Division).Clubs;
            AdvanceForeignWorldLeague(division, schedule, clubs, day);
            return WorldAiTable(schedule, day, clubs.Values, division.Results.Values);
        }

        private void StartForeignWorldSeason(WorldAiRegion region, int next)
        {
            var divisions = region.Divisions;
            var seasonDays = divisions[^1].Config.SeasonStartDays;
            int year = OpeningDate.Year + next / seasonDays.Count;
            int split = next % seasonDays.Count;
            var firstDay = new DateTime(year, 1, 1).AddDays(seasonDays[split] - 1);
            var prior = divisions.Select(division => division.Seasons[next - 1]).ToArray();
            var rankings = new LegacyOpeningStandings[divisions.Length];
            for (int tier = 0; tier < divisions.Length; tier++)
            {
                var division = divisions[tier];
                var schedule = prior[tier];
                var lastMatch = schedule[^1].Date;
                AdvanceForeignWorldLeague(division, schedule, region.Clubs, lastMatch);
                rankings[tier] = WorldAiTable(schedule, lastMatch, region.Clubs.Values, division.Results.Values);
            }
            var exchanges = new Dictionary<int, int>();
            for (int tier = 1; tier < divisions.Length; tier++)
            {
                var upper = divisions[tier];
                var lower = divisions[tier - 1];
                var upperRanks = rankings[tier].Rows;
                var lowerRanks = rankings[tier - 1].Rows;
                int upperDirect = upperRanks[upper.Config.DirectRelegationRanks.Single() - 1].TeamId;
                int lowerDirect = lowerRanks[lower.Config.DirectPromotionRanks.Single() - 1].TeamId;
                exchanges.Add(upperDirect, lowerDirect);
                exchanges.Add(lowerDirect, upperDirect);

                int upperRank = upper.Config.RelegationPlayoffRanks.Single() - 1;
                int lowerRank = lower.Config.PromotionPlayoffRanks.Single() - 1;
                int upperClub = upperRanks[upperRank].TeamId;
                int lowerClub = lowerRanks[lowerRank].TeamId;
                var lastMatch = prior[tier][^1];
                var kickoff = lastMatch.Date.AddDays(upper.Config.RelegationRoundGaps.Single());
                if (kickoff.Date >= firstDay)
                    throw new InvalidDataException("The original promotion playoff must precede the incoming season.");
                var playoff = new Fixture(lastMatch.SeasonId, prior[tier].Count, 0, upperRank, lowerRank,
                    upperClub, lowerClub, upper.Config.RelegationMatchType, kickoff);
                var result = SimulateAiMatch(playoff, region.Clubs[upperClub], region.Clubs[lowerClub]);
                upper.Results.Add((playoff.SeasonId, playoff.MatchId), result);
                if (result.WinnerSide == 1)
                {
                    exchanges.Add(upperClub, lowerClub);
                    exchanges.Add(lowerClub, upperClub);
                }
            }
            for (int tier = 0; tier < divisions.Length; tier++)
            {
                var division = divisions[tier];
                // EMCompetition.NewSeason retains the previous signed order and fills each outgoing slot.
                var signups = GetSignedClubIds(prior[tier]).Select(club => exchanges.GetValueOrDefault(club, club)).ToArray();
                division.Seasons.Add(next, LegacyRegularSchedule.BuildSeason(division.Config, year, split, signups));
            }
        }

        private void AdvanceForeignWorldLeague(WorldAiDivision division, IReadOnlyList<Fixture> schedule,
            IReadOnlyDictionary<int, LeagueTeam> clubs, DateTime day)
        {
            foreach (var fixture in schedule)
            {
                if (fixture.Date.Date > day.Date)
                    break;
                var key = (fixture.SeasonId, fixture.MatchId);
                if (!division.Results.ContainsKey(key))
                    division.Results.Add(key, SimulateAiMatch(fixture, clubs[fixture.ScheduledClub1Id], clubs[fixture.ScheduledClub2Id]));
            }
        }

        private static LegacyOpeningStandings WorldAiTable(IReadOnlyList<Fixture> schedule, DateTime day,
            IEnumerable<LeagueTeam> teams, IEnumerable<LegacyOpeningAiMatchResult> results)
        {
            var clubs = teams.ToDictionary(team => team.OriginalSlotClubId);
            var participants = schedule.TakeWhile(fixture => fixture.RoundIndex == 0)
                .SelectMany(fixture => new[] { fixture.ScheduledClub1Id, fixture.ScheduledClub2Id }).Distinct().ToArray();
            int seasonId = schedule[0].SeasonId;
            int due = schedule.TakeWhile(fixture => fixture.Date.Date <= day.Date).Count();
            var records = participants.ToDictionary(team => team, _ => (Wins: 0, Draws: 0, Losses: 0));
            var settled = results.Where(result => result.Fixture.SeasonId == seasonId && result.Fixture.MatchId < due).ToArray();
            foreach (var result in settled)
            {
                var fixture = result.Fixture;
                int winner = result.WinnerSide == 0 ? fixture.ScheduledClub1Id : fixture.ScheduledClub2Id;
                int loser = result.WinnerSide == 0 ? fixture.ScheduledClub2Id : fixture.ScheduledClub1Id;
                var won = records[winner];
                var lost = records[loser];
                won.Wins++;
                lost.Losses++;
                records[winner] = won;
                records[loser] = lost;
            }
            var sorted = participants.OrderByDescending(club => records[club].Wins).ThenByDescending(club => clubs[club].Id);
            var rows = sorted.Select((club, index) => new LegacyOpeningStandings.Entry(index + 1, clubs[club], false, records[club])).ToArray();
            return new LegacyOpeningStandings(day.Date, seasonId, due, settled.Length, due, settled.Length, rows);
        }
    }
}
