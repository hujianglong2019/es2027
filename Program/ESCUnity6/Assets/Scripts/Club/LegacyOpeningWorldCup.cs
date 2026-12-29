using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using ESportsClub.Configuration;
using ESportsClub.Simulation;
using UnityEngine;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;

namespace ESportsClub.Club
{
    /// <summary>Original world cup calendar, qualification and bracket. The caller supplies actual league rankings and results.</summary>
    public sealed class LegacyOpeningWorldCup
    {
        public const int MidSeason = 37, GlobalFinals = 38;
        public const int FpsMidSeason = 1037, FpsGlobalFinals = 1038;

        internal static bool Supports(Game game, int id) => game == Game.FPS
            ? id is FpsMidSeason or FpsGlobalFinals : id is MidSeason or GlobalFinals;

        public readonly struct Match
        {
            public readonly int Id, Round, Group, Slot, FirstTeamId, SecondTeamId, BestOf;
            public readonly DateTime Date;

            internal Match(int id, DateTime date, int round, int group, int slot, int first, int second, int bestOf) =>
                (Id, Date, Round, Group, Slot, FirstTeamId, SecondTeamId, BestOf) =
                (id, date, round, group, slot, first, second, bestOf);
        }

        private enum Source { LeagueRank, Wildcard, OverallRank, GroupRank }

        private readonly struct Seed
        {
            internal readonly Source Source;
            internal readonly int Pool, Rank;

            internal Seed(Source source, int pool, int rank) => (Source, Pool, Rank) = (source, pool, rank);
        }

        private sealed class Phase
        {
            internal readonly Seed[] Seeds;
            internal readonly int[] Days, Formats;
            internal readonly int TeamCount;

            internal Phase(LuaTable row, bool groups, int knockoutFormat, IReadOnlyDictionary<string, int> leagues)
            {
                const string context = "CfgCupPhase for a world cup";
                var seeds = Strings(row, "teams", context);
                Seeds = seeds.Select(seed => ReadSeed(seed, groups, leagues)).ToArray();
                Days = Integers(row, "roundDay", context);
                Formats = Strings(row, "system", context).Select(format => format switch
                {
                    "BO1" => 1,
                    "BO3" => 3,
                    "BO5" => 5,
                    _ => throw new InvalidDataException("Unexpected original world cup format.")
                }).ToArray();
                TeamCount = Integer(row, "teamCount", context);
                int cycles = Integer(row, "rounds", context);
                if (row.Get<string>("type") != (groups ? "RoundRobin" : "KnockOut") ||
                    Integer(row, "forceEntry", context) != (groups ? 1 : 0) ||
                    TeamCount < 2 || TeamCount % 2 != 0 || Seeds.Length != TeamCount ||
                    Days.Length == 0 || Days.Length != Formats.Length || Days[0] < 0 ||
                    !Days.SequenceEqual(Days.OrderBy(day => day)) ||
                    Formats.Any(format => format != (groups ? 1 : knockoutFormat)) ||
                    (groups ? Days.Length != Math.Max(1, cycles) * (TeamCount - 1) :
                        cycles != 0 || Days.Length > 3 || TeamCount != (1 << Days.Length) ||
                        Integer(row, "randomBye", context) != 0 || Days.Distinct().Count() != Days.Length))
                    throw new InvalidDataException("Invalid original world cup phase.");
            }
        }

        private readonly Phase[] groups;
        private readonly Phase knockout;

        public int Id { get; }
        public string Name { get; }
        public DateTime FirstMatch { get; }
        public DateTime QualificationDate { get; }
        public IReadOnlyDictionary<int, int> RequiredLeagueRanks { get; }
        public IReadOnlyList<DateTime> KnockoutDates { get; }
        internal int KnockoutBestOf => knockout.Formats[0];
        internal bool HasWildcard => groups.Any(group => group.Seeds.Any(seed => seed.Source == Source.Wildcard));
        internal readonly float BonusLevel, ChallengeLevel, FansLevel;
        internal int DrawSize => groups.Sum(phase => phase.TeamCount);
        internal int PoolCount => groups.Length;
        internal int PoolSize(int group) => groups[group].TeamCount;
        internal int PoolGames(int group) => groups[group].Days.Length;
        internal int Qualifiers(int group) => knockout.Seeds.Count(seed =>
            seed.Source == Source.OverallRank || seed.Pool == group);
        internal IEnumerable<DateTime> PoolDates(int group)
        {
            var phase = groups[group];
            foreach (int day in phase.Days)
                for (int pair = 0; pair < phase.TeamCount / 2; pair++)
                    yield return FirstMatch.AddDays(day);
        }

        private LegacyOpeningWorldCup(int id, int year, Game game, LuaTable cup, LuaTable phases, IReadOnlyDictionary<string, int> leagues)
        {
            Id = id;
            Name = cup.Get<string>("nameCN");
            const string context = "CfgCup for a world cup";
            BonusLevel = cup.Get<float>("bonusLevel");
            ChallengeLevel = cup.Get<float>("challengeLevel");
            FansLevel = cup.Get<float>("fansLevel");
            bool fps = game == Game.FPS;
            using var layout = Table(cup, "phase", context);
            using var groupIds = Table(layout, 1, context);
            using var knockoutIds = Table(layout, 2, context);
            int[] cycle = Integers(cup, "cycle", context);
            if (cup.Get<string>("game") != game.ToString() || cup.Get<string>("type") != "WORLD" || string.IsNullOrWhiteSpace(Name) ||
                layout.Length != 2 || groupIds.Length == 0 || knockoutIds.Length != 1 ||
                cycle.Length != 2 || cycle[1] <= 0 || year < cycle[0] || (year - cycle[0]) % cycle[1] != 0)
                throw new InvalidDataException("Invalid original world cup edition.");

            Phase ReadPhase(LuaTable ids, int slot, bool group)
            {
                using var row = Table(phases, Integer(ids, slot, context), "CfgCupPhase");
                return new Phase(row, group, fps ? 3 : 5, leagues);
            }

            groups = Enumerable.Range(1, groupIds.Length).Select(slot => ReadPhase(groupIds, slot, true)).ToArray();
            knockout = ReadPhase(knockoutIds, 1, false);
            var groupSeeds = groups.SelectMany(group => group.Seeds).ToArray();
            if (groupSeeds.Count(seed => seed.Source == Source.Wildcard) > (groupSeeds[^1].Source == Source.Wildcard ? 1 : 0) ||
                knockout.Seeds.Any(seed => seed.Source == Source.OverallRank ? seed.Rank > groupSeeds.Length :
                    seed.Pool >= groups.Length || seed.Rank > groups[seed.Pool].TeamCount))
                throw new InvalidDataException("Invalid original world cup qualification slots.");
            FirstMatch = new DateTime(year, 1, 1, fps ? 8 : 11, 0, 0).AddDays(Integer(cup, "date", context));
            // EMGame builds the forced entrants on the first day of the cup's month, before the first match date.
            QualificationDate = new DateTime(year, FirstMatch.Month, 1);
            var knockoutStart = FirstMatch.AddDays(groups.Max(group => group.Days[^1]) + 1);
            KnockoutDates = Array.AsReadOnly(knockout.Days.Select(day => knockoutStart.AddDays(day)).ToArray());
            RequiredLeagueRanks = new ReadOnlyDictionary<int, int>(groupSeeds
                .Where(seed => seed.Source == Source.LeagueRank).GroupBy(seed => seed.Pool)
                .ToDictionary(league => league.Key, league => league.Max(seed => seed.Rank)));
        }

        public static LegacyOpeningWorldCup Load(int cupId, int year)
        {
            Game game = cupId is FpsMidSeason or FpsGlobalFinals ? Game.FPS : Game.MOBA;
            if (!Supports(game, cupId))
                throw new ArgumentOutOfRangeException(nameof(cupId));
            const string resource = "Configuration/LegacyOpening/CfgCompetition.lua";
            using var lua = new LuaEnv();
            using var scope = LuaConfigLoader.LoadScope(lua, Resources.Load<TextAsset>(resource) ??
                throw new InvalidDataException("The original competition configuration is missing."));
            using var leagueTable = Table(scope, "CfgCompetition", resource);
            using var cups = Table(scope, "CfgCup", resource);
            using var cup = Table(cups, cupId, "CfgCup");
            using var phases = Table(scope, "CfgCupPhase", resource);
            var leagues = new Dictionary<string, int>();
            leagueTable.ForEach<int, LuaTable>((id, row) =>
            {
                using (row)
                {
                    if (row.Get<string>("type") != game + "LEAGUE")
                        return;
                    string division = row.Get<string>("division");
                    if (game == Game.FPS)
                        division = division switch { "NASA" => "NA", "AFME" => "AF", _ => division };
                    int level = Integer(row, "level", "CfgCompetition");
                    leagues.Add(division + level.ToString(CultureInfo.InvariantCulture), id);
                }
            });
            return new LegacyOpeningWorldCup(cupId, year, game, cup, phases, leagues);
        }

        private static Seed ReadSeed(string seed, bool groups, IReadOnlyDictionary<string, int> leagues)
        {
            var parts = seed.Split('-');
            if (parts.Length == 3 && int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int rank) && rank > 0)
            {
                if (groups && parts[0] == "SPR" && leagues.TryGetValue(parts[1], out int league))
                    return new Seed(Source.LeagueRank, league, rank);
                if (groups && parts[0] == "RAND" && parts[1] == "ALL" && rank == 1)
                    return new Seed(Source.Wildcard, 0, 1);
                if (!groups && parts[0] == "APS" && parts[1] == "NO")
                    return new Seed(Source.OverallRank, 0, rank);
                if (!groups && parts[0] == "GPS" &&
                    int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int group) && group > 0)
                    return new Seed(Source.GroupRank, group - 1, rank);
            }
            throw new InvalidDataException($"Unsupported original world cup seeding rule '{seed}'.");
        }

        /// <summary>Returns false until the original ranked slots and, where required, a real wildcard pool are available.</summary>
        public bool TryCreateGroupStage(DateTime rankingDate, IReadOnlyDictionary<int, IReadOnlyList<int>> leagueRanks,
            int playerTeamId, IReadOnlyList<int> allMobaTeams, LegacyMobaRandom random, out GroupStage stage)
        {
            if (leagueRanks == null)
                throw new ArgumentNullException(nameof(leagueRanks));
            stage = null;
            if (rankingDate.Date != QualificationDate ||
                RequiredLeagueRanks.Any(league => !leagueRanks.TryGetValue(league.Key, out var ranks) ||
                    ranks == null || ranks.Count < league.Value))
                return false;

            var ranked = groups.SelectMany(group => group.Seeds).Where(seed => seed.Source == Source.LeagueRank)
                .Select(seed => leagueRanks[seed.Pool][seed.Rank - 1]).ToArray();
            var entered = new HashSet<int>(ranked);
            if (ranked.Any(team => team < 0) || entered.Count != ranked.Length)
                throw new ArgumentException("World cup ranked slots must refer to distinct real teams.", nameof(leagueRanks));

            bool usesWildcard = HasWildcard;
            var pool = usesWildcard ? allMobaTeams?.ToList() : null;
            if (usesWildcard)
            {
                if (pool == null || !pool.Any(team => team != playerTeamId && !entered.Contains(team)))
                    return false;
                if (pool.Any(team => team < 0) || pool.Distinct().Count() != pool.Count || !ranked.All(pool.Contains))
                    throw new ArgumentException("The wildcard requires the original ordered MOBA team pool.", nameof(allMobaTeams));
                if (random == null)
                    throw new ArgumentNullException(nameof(random));
            }

            int Resolve(Seed seed)
            {
                if (seed.Source == Source.LeagueRank)
                    return leagueRanks[seed.Pool][seed.Rank - 1];
                // RAND-ALL consumes each draw, including players or existing entrants it then rejects.
                while (pool.Count > 0)
                {
                    int index = random.Next() % pool.Count;
                    int team = pool[index];
                    pool.RemoveAt(index);
                    if (team != playerTeamId && entered.Add(team))
                        return team;
                }
                throw new InvalidDataException("The original world cup wildcard pool is exhausted.");
            }

            var participants = groups.Select(group => group.Seeds.Select(Resolve).ToArray()).ToArray();
            stage = new GroupStage(this, participants, ranked.Contains(playerTeamId));
            return true;
        }

        internal GroupStage RestoreGroupStage(int[] saved, int playerTeamId, IReadOnlyCollection<int> roster,
            IReadOnlyDictionary<int, IReadOnlyList<int>> leagueRanks)
        {
            if (saved == null || saved.Length != groups.Sum(group => group.Seeds.Length) ||
                saved.Distinct().Count() != saved.Length || saved.Any(team => !roster.Contains(team)))
                throw new InvalidDataException("Invalid saved world cup entrants.");
            int offset = 0;
            var entrants = new int[groups.Length][];
            bool playerQualified = false;
            for (int groupIndex = 0; groupIndex < groups.Length; groupIndex++)
            {
                var seeds = groups[groupIndex].Seeds;
                entrants[groupIndex] = new int[seeds.Length];
                for (int slot = 0; slot < seeds.Length; slot++)
                {
                    int team = saved[offset++];
                    var seed = seeds[slot];
                    if (seed.Source == Source.LeagueRank)
                    {
                        if (!leagueRanks.TryGetValue(seed.Pool, out var registered) || !registered.Contains(team))
                            throw new InvalidDataException("A saved world cup entrant was not registered in its qualifying division.");
                        playerQualified |= team == playerTeamId;
                    }
                    else if (team == playerTeamId)
                        throw new InvalidDataException("The player cannot enter via the world cup wildcard.");
                    entrants[groupIndex][slot] = team;
                }
            }
            return new GroupStage(this, entrants, playerQualified);
        }

        public sealed class GroupStage
        {
            private readonly LegacyOpeningWorldCup cup;
            private readonly Dictionary<int, Match> byId = new();
            private readonly Dictionary<int, Standing> standings = new();
            private readonly HashSet<int> settled = new();
            private KnockoutStage bracket;

            public bool PlayerMustEnter { get; }
            public IReadOnlyList<IReadOnlyList<int>> Participants { get; }
            public IReadOnlyList<Match> Matches { get; }

            internal GroupStage(LegacyOpeningWorldCup cup, int[][] entrants, bool playerMustEnter)
            {
                this.cup = cup;
                PlayerMustEnter = playerMustEnter;
                Participants = Array.AsReadOnly(entrants.Select(group => (IReadOnlyList<int>)Array.AsReadOnly(group)).ToArray());
                var dateSlots = new Dictionary<DateTime, int>();
                var matches = new List<Match>();
                for (int g = 0; g < entrants.Length; g++)
                {
                    var phase = cup.groups[g];
                    var teams = entrants[g];
                    foreach (int team in teams)
                        standings.Add(team, new Standing(team));
                    int cycleRounds = teams.Length - 1;
                    int pairs = teams.Length / 2;
                    for (int round = 0; round < phase.Days.Length; round++)
                    {
                        var date = cup.FirstMatch.AddDays(phase.Days[round]);
                        int roundInCycle = round % cycleRounds;
                        int head = roundInCycle * pairs % cycleRounds;
                        for (int slot = 0; slot < pairs; slot++)
                        {
                            int first = teams[(head + slot) % cycleRounds];
                            int second = teams[slot == 0 ? cycleRounds : (head + cycleRounds - slot) % cycleRounds];
                            if (slot == 0 && roundInCycle % 2 != 0)
                                (first, second) = (second, first);
                            int matchId = date.DayOfYear * 1000 + dateSlots.GetValueOrDefault(date) + 1;
                            dateSlots[date] = dateSlots.GetValueOrDefault(date) + 1;
                            var match = new Match(matchId, date, round, g, slot, first, second, phase.Formats[0]);
                            matches.Add(match);
                            byId.Add(match.Id, match);
                        }
                    }
                }
                Matches = Array.AsReadOnly(matches.OrderBy(match => match.Id).ToArray());
            }

            public bool TryRecordMatch(int matchId, int winnerSide, float firstRating, float secondRating)
            {
                if (!byId.TryGetValue(matchId, out var match) || winnerSide is < 0 or > 1 ||
                    !float.IsFinite(firstRating) || firstRating < 0f || !float.IsFinite(secondRating) || secondRating < 0f ||
                    !settled.Add(matchId))
                    return false;

                standings[match.FirstTeamId].Record(winnerSide == 0, firstRating);
                standings[match.SecondTeamId].Record(winnerSide == 1, secondRating);
                return true;
            }

            public IReadOnlyList<Standing> GetStandings(int group) =>
                Array.AsReadOnly(Rank(Participants[group]).Select(row => row.Copy()).ToArray());

            private List<Standing> Rank(IEnumerable<int> teams)
            {
                var ranked = teams.Select(team => standings[team]).ToList();
                // APS and GPS use the older Unity List.Sort tie order after points and average team rating.
                LegacyMobaOrdering.Sort(ranked, (left, right) => left.Points == right.Points
                    ? right.AverageRating.CompareTo(left.AverageRating) : right.Points.CompareTo(left.Points));
                return ranked;
            }

            public KnockoutStage CreateKnockout()
            {
                if (settled.Count != Matches.Count)
                    return null;
                if (bracket != null)
                    return bracket;
                var overall = Rank(Participants.SelectMany(group => group));
                var groups = Participants.Select(Rank).ToArray();
                var entrants = cup.knockout.Seeds.Select(seed =>
                    (seed.Source == Source.OverallRank ? overall : groups[seed.Pool])[seed.Rank - 1].TeamId).ToArray();
                return bracket = new KnockoutStage(cup, entrants);
            }
        }

        public sealed class Standing
        {
            public int TeamId { get; }
            public int Played { get; private set; }
            public int Points { get; private set; }
            public float AverageRating { get; private set; }

            internal Standing(int teamId) => TeamId = teamId;
            internal void Record(bool won, float rating)
            {
                AverageRating = (AverageRating * Played + rating) / (Played + 1);
                Played++;
                if (won)
                    Points++;
            }
            internal Standing Copy() => (Standing)MemberwiseClone();
        }

        public sealed class KnockoutStage
        {
            private readonly LegacyOpeningWorldCup cup;
            private readonly Match?[][] rounds;
            private readonly Dictionary<int, Match> byId = new();
            private readonly Dictionary<int, (int FirstWins, int SecondWins)> results = new();

            internal KnockoutStage(LegacyOpeningWorldCup cup, int[] entrants)
            {
                this.cup = cup;
                rounds = cup.KnockoutDates.Select((_, round) => new Match?[entrants.Length >> (round + 1)]).ToArray();
                for (int slot = 0; slot < rounds[0].Length; slot++)
                    Pair(0, slot, entrants[slot * 2], entrants[slot * 2 + 1]);
            }

            public IEnumerable<Match> Matches => rounds.SelectMany(round => round).Where(match => match.HasValue)
                .Select(match => match.Value);
            public int? ChampionTeamId => WinnerOf(rounds[^1][0]);
            public (int FirstWins, int SecondWins)? GetSeriesScore(int matchId) =>
                results.TryGetValue(matchId, out var score) ? score : null;

            public bool TryRecordSeries(int matchId, int firstWins, int secondWins)
            {
                if (!byId.TryGetValue(matchId, out var match))
                    return false;
                int target = match.BestOf / 2 + 1;
                if (firstWins < 0 || secondWins < 0 ||
                    Math.Max(firstWins, secondWins) != target || Math.Min(firstWins, secondWins) >= target ||
                    !results.TryAdd(matchId, (firstWins, secondWins)))
                    return false;

                int nextRound = match.Round + 1;
                int slot = match.Slot / 2;
                if (nextRound < rounds.Length &&
                    WinnerOf(rounds[match.Round][slot * 2]) is int first &&
                    WinnerOf(rounds[match.Round][slot * 2 + 1]) is int second)
                    Pair(nextRound, slot, first, second);
                return true;
            }

            private int? WinnerOf(Match? match) => match.HasValue && results.TryGetValue(match.Value.Id, out var score)
                ? score.FirstWins > score.SecondWins ? match.Value.FirstTeamId : match.Value.SecondTeamId : null;

            private void Pair(int round, int slot, int first, int second)
            {
                var date = cup.KnockoutDates[round];
                var match = new Match(date.DayOfYear * 1000 + slot + 1, date, round, -1, slot, first, second,
                    cup.knockout.Formats[round]);
                rounds[round][slot] = match;
                byId.Add(match.Id, match);
            }
        }
    }
}
