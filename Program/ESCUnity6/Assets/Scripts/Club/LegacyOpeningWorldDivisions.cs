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
            internal readonly IReadOnlyList<Fixture> Spring;
            internal readonly Dictionary<(int Season, int Match), LegacyOpeningAiMatchResult> Results = new();
            internal IReadOnlyList<Fixture> Summer;

            internal WorldAiDivision(LegacyOpeningConfig config, LeagueTeam[] teams, DateTime openingDate) =>
                (Config, Teams, Spring) = (config, teams, LegacyRegularSchedule.BuildFirstSeason(config, openingDate));
        }

        private readonly Dictionary<string, WorldAiDivision> worldAiDivisions = new();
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
                    if (row.Get<string>("game") != "MOBA")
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
            string nation = tag.Substring(0, 2) switch
            {
                "CN" => "CHN", "KR" => "KOR", "EU" => "GER", "NA" => "USA", "WC" => "AUS",
                _ => throw new InvalidDataException($"Unknown original MOBA division '{tag}'.")
            };
            int level = int.Parse(tag.Substring(2), CultureInfo.InvariantCulture);
            var definition = LegacyOpeningConfig.LoadCupOpponentLeague(nation, level);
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
                    slot.Nation, identities[index].Region, members, new LegacyOpeningMobaTactics(
                        definition.MobaTactics[slot.TeamTemplateId], members.Length, definition.StarterRules.Development));
            }).ToArray();
            worldAiDivisions.Add(tag, division = new WorldAiDivision(definition, teams, OpeningDate));
            return division;
        }

        /// <summary>Returns the original club-mode MOBA pool, with the player's club in its inherited slot.</summary>
        public IReadOnlyList<LeagueTeam> GetWorldMobaTeams()
        {
            RequireStage(OpeningStage.Confirmed);
            var pool = new List<LeagueTeam>();
            foreach (var definition in WorldLeagueDefinitions())
            {
                // EMGame creates one team for each configured MOBA competition slot; promotions move those teams.
                var entrants = definition.Id == config.LeagueId ? Teams :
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
            if (day.Year != OpeningDate.Year)
                return Array.Empty<Fixture>();
            if (leagueId == top.Config.LeagueId)
                return day.Date < NextSeasonStartDate ? top.Fixtures : GetSummerRegularFixtures(leagueId, day);
            return GetWorldForeignSchedule(tag, day);
        }

        public LegacyOpeningStandings GetWorldTopDivisionStandings(int leagueId, DateTime day)
        {
            var schedule = GetWorldTopDivisionFixtures(leagueId, day);
            if (schedule.Count == 0)
                return null;
            if (leagueId == GetTopRoster().Config.LeagueId)
            {
                if (day.Date >= NextSeasonStartDate)
                    return GetSummerStandings(leagueId, day);
                var top = GetTopLeague();
                return WorldAiTable(schedule, day, top.Teams, top.Results);
            }
            var division = GetWorldAiDivision(WorldTopDivisionTag(leagueId));
            var clubs = ForeignSeasonClubs(division, day);
            AdvanceForeignWorldLeague(division, schedule, clubs, day);
            return WorldAiTable(schedule, day, clubs.Values, division.Results.Values);
        }

        private string WorldTopDivisionTag(int leagueId)
        {
            var tag = WorldLeagueDefinitions().FirstOrDefault(league => league.Id == leagueId).Tag;
            if (tag == null || !tag.EndsWith("4", StringComparison.Ordinal))
                throw new ArgumentOutOfRangeException(nameof(leagueId), leagueId, "Unknown original first-tier MOBA league.");
            return tag;
        }

        private IReadOnlyList<Fixture> GetWorldForeignSchedule(string tag, DateTime day)
        {
            var upper = GetWorldAiDivision(tag);
            if (day.Date < NextSeasonStartDate)
                return upper.Spring;
            if (upper.Summer != null)
                return upper.Summer;

            var lower = GetWorldAiDivision(tag.Substring(0, 2) + "3");
            var upperClubs = upper.Teams.ToDictionary(team => team.ClubId);
            var lowerClubs = lower.Teams.ToDictionary(team => team.ClubId);
            AdvanceForeignWorldLeague(upper, upper.Spring, upperClubs, upper.Spring[^1].Date);
            AdvanceForeignWorldLeague(lower, lower.Spring, lowerClubs, lower.Spring[^1].Date);
            var upperRanks = WorldAiTable(upper.Spring, upper.Spring[^1].Date, upper.Teams, upper.Results.Values).Rows;
            var lowerRanks = WorldAiTable(lower.Spring, lower.Spring[^1].Date, lower.Teams, lower.Results.Values).Rows;
            int upperDirect = upperRanks[upper.Config.DirectRelegationRanks.Single() - 1].TeamId;
            int lowerDirect = lowerRanks[lower.Config.DirectPromotionRanks.Single() - 1].TeamId;
            int upperPlayoff = upperRanks[upper.Config.RelegationPlayoffRanks.Single() - 1].TeamId;
            int lowerPlayoff = lowerRanks[lower.Config.PromotionPlayoffRanks.Single() - 1].TeamId;
            var playoffDate = upper.Spring[^1].Date.AddDays(upper.Config.RelegationRoundGaps.Single());
            if (playoffDate.Date >= NextSeasonStartDate)
                throw new InvalidDataException("An original first-tier playoff must precede its summer season.");
            var playoff = new Fixture(upper.Spring[0].SeasonId, upper.Spring.Count, 0,
                upper.Config.RelegationPlayoffRanks.Single() - 1, lower.Config.PromotionPlayoffRanks.Single() - 1,
                upperPlayoff, lowerPlayoff, upper.Config.RelegationMatchType, playoffDate);
            var result = SimulateAiMatch(playoff, upperClubs[upperPlayoff], lowerClubs[lowerPlayoff]);
            upper.Results.Add((playoff.SeasonId, playoff.MatchId), result);

            // The original carries the winning clubs into the exact outgoing slots, not into a new shuffle.
            var signups = upper.Config.ClubSlots.Reverse().Select(slot =>
                slot.ClubId == upperDirect ? lowerDirect : slot.ClubId == upperPlayoff && result.WinnerSide == 1
                    ? lowerPlayoff : slot.ClubId).ToArray();
            int season = upper.Config.SeasonStartDays.ToList().IndexOf(NextSeasonStartDate.DayOfYear);
            return upper.Summer = LegacyRegularSchedule.BuildSeason(upper.Config, day.Year, season, signups);
        }

        private Dictionary<int, LeagueTeam> ForeignSeasonClubs(WorldAiDivision division, DateTime day)
        {
            IEnumerable<LeagueTeam> clubs = division.Teams;
            if (day.Date >= NextSeasonStartDate)
                clubs = clubs.Concat(GetWorldAiDivision(division.Config.Division + "3").Teams);
            return clubs.ToDictionary(team => team.ClubId);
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
