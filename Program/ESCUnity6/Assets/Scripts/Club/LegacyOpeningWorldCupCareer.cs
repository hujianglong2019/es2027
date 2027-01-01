using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using Cup = ESportsClub.Club.LegacyOpeningWorldCup;
using Fixture = ESportsClub.Club.LegacyRegularSchedule.Fixture;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        public enum WorldCupEntry { BeforeQualification, AwaitingStandings, AiOnly, PlayerQualified, BeforeSaveMigration }

        public sealed class WorldCupStatus
        {
            private readonly Cup.GroupStage groupStandings;
            public Cup Definition { get; }
            public WorldCupEntry Entry { get; }
            public IReadOnlyDictionary<int, LegacyOpeningStandings> QualificationStandings { get; }
            public IReadOnlyList<IReadOnlyList<LeagueTeam>> Groups { get; }
            public IReadOnlyList<Cup.Match> GroupMatches { get; }
            public IReadOnlyList<Cup.Match> KnockoutMatches { get; }
            public IReadOnlyList<LegacyOpeningAiMatchResult> SettledAiMatches { get; }
            public IReadOnlyList<LegacyOpeningMobaResult> SettledPlayerMatches { get; }
            public IReadOnlyList<LegacyOpeningFpsMatchResult> SettledFpsMaps { get; }
            public int? ChampionTeamId { get; }

            internal WorldCupStatus(Cup definition, WorldCupEntry entry,
                IReadOnlyDictionary<int, LegacyOpeningStandings> qualificationStandings = null,
                IReadOnlyList<IReadOnlyList<LeagueTeam>> groups = null,
                IReadOnlyList<Cup.Match> groupMatches = null, IReadOnlyList<Cup.Match> knockoutMatches = null,
                IReadOnlyList<LegacyOpeningAiMatchResult> settledAiMatches = null, int? championTeamId = null,
                Cup.GroupStage groupStandings = null, IReadOnlyList<LegacyOpeningMobaResult> settledPlayerMatches = null,
                IReadOnlyList<LegacyOpeningFpsMatchResult> settledFpsMaps = null)
            {
                Definition = definition;
                Entry = entry;
                QualificationStandings = qualificationStandings ??
                    new ReadOnlyDictionary<int, LegacyOpeningStandings>(new Dictionary<int, LegacyOpeningStandings>());
                Groups = groups ?? Array.Empty<IReadOnlyList<LeagueTeam>>();
                GroupMatches = groupMatches ?? Array.Empty<Cup.Match>();
                KnockoutMatches = knockoutMatches ?? Array.Empty<Cup.Match>();
                SettledAiMatches = settledAiMatches ?? Array.Empty<LegacyOpeningAiMatchResult>();
                ChampionTeamId = championTeamId;
                SettledPlayerMatches = settledPlayerMatches ?? Array.Empty<LegacyOpeningMobaResult>();
                SettledFpsMaps = settledFpsMaps ?? Array.Empty<LegacyOpeningFpsMatchResult>();
                this.groupStandings = groupStandings;
            }

            public IReadOnlyList<Cup.Standing> GetGroupStandings(int index) =>
                groupStandings?.GetStandings(index) ?? Array.Empty<Cup.Standing>();
        }

        private WorldCupCareer worldCupCareer;
        private WorldCupCareer WorldCups => worldCupCareer ??= new WorldCupCareer(this);
        private DateTime? fpsWorldCupStart;
        internal DateTime FpsWorldCupStart => fpsWorldCupStart ?? OpeningDate;

        internal void RestoreFpsWorldCupStart(long ticks, DateTime day)
        {
            // An earlier FPS checkpoint has no results for editions that had already qualified.
            var start = ticks == 0 ? day.Date.AddDays(1) : new DateTime(ticks);
            if (start < OpeningDate || start > day.Date.AddDays(1) || start != start.Date)
                throw new InvalidDataException("Invalid FPS world cup activation date.");
            fpsWorldCupStart = start;
        }

        internal LegacyOpeningCupRewards.Catalog.Cup WorldCupRewards(int cupId) =>
            config.CupRewards.TryFind(cupId, 1, out var rewards) ? rewards : null;
        public WorldCupStatus GetWorldCupStatus(int cupId, DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            return WorldCups.GetStatus(cupId, day.Date);
        }

        private void AdvanceWorldCupCareerThrough(DateTime day)
        {
            if (day.Date >= new DateTime(OpeningDate.Year, 6, 1))
                WorldCups.AdvanceThrough(day.Date);
        }

        internal IEnumerable<PlayerFixture> GetWorldCupPlayerFixtures(DateTime day) =>
            worldCupCareer?.GetPlayerFixtures(day.Date) ?? Enumerable.Empty<PlayerFixture>();

        internal void PrepareWorldCupPlayerResult(DateTime day, int seasonId) =>
            WorldCups.PreparePlayerResult(day.Date, seasonId);

        internal void RecordWorldCupPlayerResult(PlayerFixture fixture)
        {
            if (fixture.IsWorldCup && (GameType == LegacyOpeningConfig.Game.FPS
                    ? GetFpsMatchResult(fixture) != null : GetMobaResult(fixture) != null))
                WorldCups.PreparePlayerResult(fixture.Date.Date, fixture.SeasonId);
        }

        internal LeagueTeam GetWorldCupOpponent(int teamId) => worldCupCareer?.GetOpponent(teamId);

        internal string GetWorldCupCompetitionName(PlayerFixture fixture) => WorldCups.CompetitionName(fixture);
        internal string GetWorldCupRoundName(PlayerFixture fixture) => WorldCups.RoundName(fixture);
        internal bool WorldCupPlayerOnOriginalFirst(PlayerFixture fixture) => WorldCups.PlayerOnOriginalFirst(fixture);

        internal IEnumerable<(int CupId, int Rank, DateTime Delivery)> GetWorldCupAwardsDue(DateTime day) =>
            worldCupCareer?.AwardsDue(day.Date) ?? Enumerable.Empty<(int, int, DateTime)>();

        internal int StartingLeagueLevel => openingConfig.Level;

        internal bool WonGlobalFinalsOn(DateTime day) => worldCupCareer?.WonGlobalFinalsOn(day.Date) == true;

        internal WorldCupCareer.Saved[] CaptureWorldCupCareer(DateTime day) => worldCupCareer?.Capture(day.Date);

        internal void LoadWorldCupCareer(WorldCupCareer.Saved[] records, DateTime day)
        {
            if (records is { Length: > 0 })
                WorldCups.Load(records, day.Date);
        }

        internal void FinishRestoringWorldCupCareer(DateTime day)
        {
            AdvanceWorldCupCareerThrough(day);
            worldCupCareer?.ValidateRestoredResults();
        }

        // Old callers may still restore an AI-only career in one step.
        internal void RestoreWorldCupCareer(WorldCupCareer.Saved[] records, DateTime day)
        {
            LoadWorldCupCareer(records, day);
            FinishRestoringWorldCupCareer(day);
        }

        internal sealed class WorldCupCareer
        {
            [Serializable]
            internal sealed class Saved
            {
                public int year, cupId;
                public int[] participants;
                public LegacyOpeningAiMatchResult.Saved[] results;
            }

            private readonly struct Series
            {
                internal readonly Cup.Match Match;
                internal readonly int FirstWins, SecondWins;
                internal readonly float FirstRating, SecondRating;

                internal Series(Cup.Match match, int firstWins, int secondWins, float firstRating, float secondRating) =>
                    (Match, FirstWins, SecondWins, FirstRating, SecondRating) =
                    (match, firstWins, secondWins, firstRating, secondRating);

                internal int WinnerSide => FirstWins > SecondWins ? 0 : 1;
            }

            private sealed class Edition
            {
                private readonly LegacyOpeningLeague league;
                private bool IsFps => league.GameType == LegacyOpeningConfig.Game.FPS;
                private readonly Cup definition;
                private readonly Cup.GroupStage groups;
                private readonly IReadOnlyDictionary<int, LegacyOpeningStandings> qualification;
                private readonly IReadOnlyList<IReadOnlyList<LeagueTeam>> teams;
                private readonly Dictionary<int, LeagueTeam> byTeam;
                private readonly Dictionary<int, LegacyOpeningAiMatchResult> aiResults = new();
                private readonly Dictionary<int, LegacyOpeningAiMatchResult.Saved> restoredAi = new();
                private readonly Dictionary<int, Series> results = new();
                private readonly Dictionary<int, (Cup.Match Match, PlayerFixture Fixture)> playerFixtures = new();

                internal Edition(LegacyOpeningLeague league, Cup definition, Cup.GroupStage groups,
                    Dictionary<int, LegacyOpeningStandings> qualification, IEnumerable<LeagueTeam> roster)
                {
                    this.league = league;
                    this.definition = definition;
                    this.groups = groups;
                    this.qualification = new ReadOnlyDictionary<int, LegacyOpeningStandings>(qualification);
                    byTeam = roster.ToDictionary(team => team.Id);
                    teams = Array.AsReadOnly(groups.Participants.Select(group =>
                        (IReadOnlyList<LeagueTeam>)Array.AsReadOnly(group.Select(id => byTeam[id]).ToArray())).ToArray());
                    AddPlayerFixtures(groups.Matches);
                }

                internal int SeasonId => checked(definition.FirstMatch.Year * 1000000 + definition.Id);
                internal DateTime Delivery => definition.KnockoutDates[^1].Date.AddDays(1);

                private void AddPlayerFixtures(IEnumerable<Cup.Match> matches)
                {
                    if (!groups.PlayerMustEnter)
                        return;
                    int player = league.PlayerTeam.Id;
                    foreach (var match in matches)
                    {
                        if ((match.FirstTeamId != player && match.SecondTeamId != player) ||
                            playerFixtures.ContainsKey(match.Id))
                            continue;
                        int opponent = match.FirstTeamId == player ? match.SecondTeamId : match.FirstTeamId;
                        // Club mode represents the player as blue. The bracket keeps its original first and second sides.
                        var fixture = new PlayerFixture(match.Date, player, opponent, match.BestOf, definition.Id,
                            SeasonId, match.Id, cupRound: match.Round, isWorldCup: true);
                        playerFixtures.Add(match.Id, (match, fixture));
                    }
                }

                internal IEnumerable<PlayerFixture> PlayerFixtures(DateTime day) => playerFixtures.Values
                    .Where(entry => entry.Match.Date.Date == day).Select(entry => entry.Fixture);

                internal LeagueTeam GetOpponent(int teamId) => byTeam.GetValueOrDefault(teamId);

                internal string CompetitionName => definition.Name;

                internal string RoundName(PlayerFixture fixture)
                {
                    var match = playerFixtures[fixture.MatchId].Match;
                    if (match.Group >= 0)
                        return groups.Participants.Count == 1 ? "小组赛" : $"小组赛 {(char)('A' + match.Group)} 组";
                    int remainingRounds = definition.KnockoutDates.Count - match.Round;
                    return remainingRounds == 1 ? "决赛" : remainingRounds == 2 ? "半决赛" : "四分之一决赛";
                }

                internal bool PlayerOnOriginalFirst(PlayerFixture fixture) =>
                    playerFixtures[fixture.MatchId].Match.FirstTeamId == fixture.Team1Id;

                private LegacyOpeningAiMatchResult PlayAi(Cup.Match match)
                {
                    var first = byTeam[match.FirstTeamId];
                    var second = byTeam[match.SecondTeamId];
                    var fixture = new Fixture(SeasonId, match.Id, match.Round, match.Slot * 2, match.Slot * 2 + 1,
                        first.OriginalSlotClubId, second.OriginalSlotClubId, match.BestOf, match.Date);
                    var result = restoredAi.Remove(match.Id, out var saved)
                        ? saved.Restore(fixture, IsFps) : league.SimulateAiMatchWithRules(fixture, first, second, IsFps);
                    aiResults.Add(match.Id, result);
                    return result;
                }

                private bool TryGetSeries(Cup.Match match, out Series series)
                {
                    if (playerFixtures.TryGetValue(match.Id, out var entry))
                    {
                        var fixture = entry.Fixture;
                        if (IsFps ? league.GetFpsMatchResult(fixture) == null : league.GetMobaResult(fixture) == null)
                        {
                            series = default;
                            return false;
                        }
                        var (blue, red) = IsFps ? league.GetFpsSeriesScore(fixture) : league.GetMobaSeriesScore(fixture);
                        float player = Rating(fixture, true);
                        float opponent = Rating(fixture, false);
                        bool first = match.FirstTeamId == fixture.Team1Id;
                        series = first ? new Series(match, blue, red, player, opponent) :
                            new Series(match, red, blue, opponent, player);
                        return true;
                    }
                    var ai = PlayAi(match);
                    int target = match.BestOf / 2 + 1;
                    int firstWins = ai.WinnerSide == 0 ? target : ai.LosingWins;
                    int secondWins = ai.WinnerSide == 1 ? target : ai.LosingWins;
                    series = new Series(match, firstWins, secondWins,
                        ai.Team1Players.Sum(row => (row.Kills + row.Assists) / (float)(row.Deaths + 1)),
                        ai.Team2Players.Sum(row => (row.Kills + row.Assists) / (float)(row.Deaths + 1)));
                    return true;
                }

                // The original cup sums each map's player rows in EMMatch.Result.team1/team2.
                private float Rating(PlayerFixture fixture, bool player) => IsFps
                    ? league.GetFpsGames(fixture).Where(game => game.Statistics != null)
                        .SelectMany(game => game.Statistics.Players).Where(row => row.Side == (player ? 0 : 1))
                        .Sum(row => (row.Kills + row.Assists) / (float)(row.Deaths + 1))
                    : PlayerRating(league.GetMobaGames(fixture), player);

                private static float PlayerRating(IReadOnlyList<LegacyOpeningMobaResult> games, bool player) => games
                    .Where(game => game.Statistics != null)
                    .SelectMany(game => player ? game.Statistics.Player : game.Statistics.Opponent)
                    .Sum(row => (row.Kills + row.Assists) / (float)(row.Deaths + 1));

                internal void AdvanceThrough(DateTime day)
                {
                    foreach (var matches in groups.Matches.Where(match => match.Date.Date <= day).GroupBy(match => match.Date.Date))
                        foreach (var match in matches.OrderBy(match => playerFixtures.ContainsKey(match.Id)).ThenBy(match => match.Id))
                        {
                            if (results.ContainsKey(match.Id) || !TryGetSeries(match, out var series))
                                continue;
                            RecordGroupMatch(groups, series);
                            results.Add(match.Id, series);
                        }

                    if (groups.CreateKnockout() is not { } bracket)
                        return;
                    AddPlayerFixtures(bracket.Matches);
                    foreach (var round in definition.KnockoutDates.Where(date => date.Date <= day))
                    {
                        foreach (var match in bracket.Matches.Where(match => match.Date == round).ToArray())
                        {
                            if (results.ContainsKey(match.Id) || !TryGetSeries(match, out var series))
                                continue;
                            RecordKnockoutMatch(bracket, series);
                            results.Add(match.Id, series);
                        }
                        AddPlayerFixtures(bracket.Matches);
                    }
                }

                private static void RecordGroupMatch(Cup.GroupStage stage, Series series)
                {
                    if (!stage.TryRecordMatch(series.Match.Id, series.WinnerSide, series.FirstRating, series.SecondRating))
                        throw new InvalidDataException("A world cup group result does not match its official fixture.");
                }

                private static void RecordKnockoutMatch(Cup.KnockoutStage bracket, Series series)
                {
                    if (!bracket.TryRecordSeries(series.Match.Id, series.FirstWins, series.SecondWins))
                        throw new InvalidDataException("A world cup series result does not match its official fixture.");
                }

                internal WorldCupStatus Status(DateTime day)
                {
                    var datedGroups = new Cup.GroupStage(definition, groups.Participants.Select(group => group.ToArray()).ToArray(),
                        groups.PlayerMustEnter);
                    var history = results.Values.Where(result => result.Match.Date.Date <= day)
                        .OrderBy(result => result.Match.Date).ThenBy(result => playerFixtures.ContainsKey(result.Match.Id))
                        .ThenBy(result => result.Match.Id).ToArray();
                    foreach (var series in history.Where(result => result.Match.Group >= 0))
                        RecordGroupMatch(datedGroups, series);
                    var knockout = datedGroups.CreateKnockout();
                    if (knockout != null)
                        foreach (var series in history.Where(result => result.Match.Group < 0))
                            RecordKnockoutMatch(knockout, series);
                    var matches = knockout?.Matches.ToArray() ?? Array.Empty<Cup.Match>();
                    var completed = history.Where(series => playerFixtures.ContainsKey(series.Match.Id))
                        .Select(series => playerFixtures[series.Match.Id].Fixture).ToArray();
                    var mobaResults = IsFps ? null : Array.AsReadOnly(completed.Select(league.GetMobaResult).ToArray());
                    var fpsResults = IsFps ? Array.AsReadOnly(completed.SelectMany(league.GetFpsGames).ToArray()) : null;
                    return new WorldCupStatus(definition, groups.PlayerMustEnter ? WorldCupEntry.PlayerQualified : WorldCupEntry.AiOnly,
                        qualification, teams, groups.Matches, Array.AsReadOnly(matches),
                        Array.AsReadOnly(AiThrough(day).ToArray()), knockout?.ChampionTeamId, datedGroups, mobaResults, fpsResults);
                }

                internal int? FinalRank()
                {
                    if (!groups.PlayerMustEnter || groups.CreateKnockout() is not { ChampionTeamId: not null } bracket)
                        return null;
                    int player = league.PlayerTeam.Id;
                    var seeds = bracket.Matches.Where(match => match.Round == 0)
                        .SelectMany(match => new[] { match.FirstTeamId, match.SecondTeamId }).ToArray();
                    if (!seeds.Contains(player))
                        return groups.Participants.Sum(group => group.Count);
                    int rank = RankKnockout(seeds).IndexOf(player) + 1;
                    return rank == 4 ? 3 : rank;
                }

                internal LeagueTeam[] Podium()
                {
                    if (groups.CreateKnockout() is not { ChampionTeamId: not null } bracket)
                        throw new InvalidDataException("The final has not been decided.");
                    var seeds = bracket.Matches.Where(match => match.Round == 0)
                        .SelectMany(match => new[] { match.FirstTeamId, match.SecondTeamId }).ToArray();
                    return RankKnockout(seeds).Take(3).Select(id => byTeam[id]).ToArray();
                }

                private List<int> RankKnockout(int[] seeds)
                {
                    var ratings = seeds.ToDictionary(team => team,
                        _ => (Score: 0, Played: 0, Average: 0f));

                    void Add(int team, int score, float rating)
                    {
                        var old = ratings[team];
                        ratings[team] = (score, old.Played + 1, (old.Average * old.Played + rating) / (old.Played + 1));
                    }

                    foreach (var series in results.Values.Where(series => series.Match.Group < 0).OrderBy(series => series.Match.Id))
                    {
                        int round = series.Match.Round;
                        Add(series.Match.FirstTeamId, round + (series.WinnerSide == 0 ? 1 : 0), series.FirstRating);
                        Add(series.Match.SecondTeamId, round + (series.WinnerSide == 1 ? 1 : 0), series.SecondRating);
                    }
                    var ranked = seeds.ToList();
                    LegacyMobaOrdering.Sort(ranked, (left, right) =>
                    {
                        var a = ratings[left];
                        var b = ratings[right];
                        return a.Score == b.Score ? b.Average.CompareTo(a.Average) : b.Score.CompareTo(a.Score);
                    });
                    return ranked;
                }

                internal Saved Capture(DateTime day) => new()
                {
                    year = definition.FirstMatch.Year,
                    cupId = definition.Id,
                    participants = groups.Participants.SelectMany(group => group).ToArray(),
                    results = AiThrough(day).Select(result => new LegacyOpeningAiMatchResult.Saved(result)).ToArray()
                };

                internal void Load(Saved saved)
                {
                    foreach (var result in saved.results ?? Array.Empty<LegacyOpeningAiMatchResult.Saved>())
                        if (!restoredAi.TryAdd(result.matchId, result))
                            throw new InvalidDataException("Duplicate saved world cup match.");
                }

                internal bool HasUnrestoredResults => restoredAi.Count > 0;

                private IEnumerable<LegacyOpeningAiMatchResult> AiThrough(DateTime day) => aiResults.Values
                    .Where(result => result.Fixture.Date.Date <= day).OrderBy(result => result.Fixture.MatchId);
            }

            private static readonly int[] MobaCupIds = { Cup.MidSeason, Cup.GlobalFinals };
            private static readonly int[] FpsCupIds = { Cup.FpsMidSeason, Cup.FpsGlobalFinals };
            private readonly LegacyOpeningLeague league;
            private bool IsFps => league.GameType == LegacyOpeningConfig.Game.FPS;
            private readonly Dictionary<(int Year, int Id), Cup> definitions = new();
            private readonly Dictionary<(int Year, int Id), Edition> editions = new();
            private readonly Dictionary<(int Year, int Id), Saved> pending = new();

            internal WorldCupCareer(LegacyOpeningLeague league) => this.league = league;

            internal Cup Definition(int cupId, int year)
            {
                if (!Cup.Supports(league.GameType, cupId))
                    throw new ArgumentOutOfRangeException(nameof(cupId));
                var key = (year, cupId);
                if (!definitions.TryGetValue(key, out var definition))
                    definitions.Add(key, definition = Cup.Load(cupId, year));
                return definition;
            }

            internal WorldCupStatus GetStatus(int cupId, DateTime day)
            {
                var definition = Definition(cupId, day.Year);
                if (IsFps && definition.QualificationDate < league.FpsWorldCupStart)
                    return new WorldCupStatus(definition, WorldCupEntry.BeforeSaveMigration);
                if (day < definition.QualificationDate)
                    return new WorldCupStatus(definition, WorldCupEntry.BeforeQualification);
                if (TryPrepare(definition, day) is not { } edition)
                    return new WorldCupStatus(definition, WorldCupEntry.AwaitingStandings);
                edition.AdvanceThrough(day);
                return edition.Status(day);
            }

            internal void AdvanceThrough(DateTime day)
            {
                for (int year = league.OpeningDate.Year; year <= day.Year; year++)
                    foreach (int id in IsFps ? FpsCupIds : MobaCupIds)
                        TryPrepare(Definition(id, year), day)?.AdvanceThrough(day);
            }

            internal IEnumerable<PlayerFixture> GetPlayerFixtures(DateTime day) => editions.Values
                .SelectMany(edition => edition.PlayerFixtures(day)).OrderBy(fixture => fixture.SeasonId)
                .ThenBy(fixture => fixture.MatchId);

            internal void PreparePlayerResult(DateTime day, int seasonId)
            {
                var key = (Year: seasonId / 1000000, Id: seasonId % 1000000);
                TryPrepare(Definition(key.Id, key.Year), day)?.AdvanceThrough(day);
            }

            internal LeagueTeam[] Podium(int year, int cupId) => editions[(year, cupId)].Podium();

            internal string CompetitionName(PlayerFixture fixture) => EditionFor(fixture).CompetitionName;
            internal string RoundName(PlayerFixture fixture) => EditionFor(fixture).RoundName(fixture);
            internal bool PlayerOnOriginalFirst(PlayerFixture fixture) => EditionFor(fixture).PlayerOnOriginalFirst(fixture);

            private Edition EditionFor(PlayerFixture fixture) =>
                editions[(fixture.SeasonId / 1000000, fixture.CompetitionId)];

            internal LeagueTeam GetOpponent(int teamId) =>
                editions.Values.Select(edition => edition.GetOpponent(teamId)).FirstOrDefault(team => team != null);

            // Only the calendar crossing the award date can open UIFinal. Rebuilding a
            // past season or collecting an old prize letter must never replay it.
            internal bool WonGlobalFinalsOn(DateTime day) =>
                editions.TryGetValue((day.Year, IsFps ? Cup.FpsGlobalFinals : Cup.GlobalFinals), out var edition) &&
                edition.Delivery == day && edition.FinalRank() == 1;

            internal IEnumerable<(int CupId, int Rank, DateTime Delivery)> AwardsDue(DateTime day)
            {
                foreach (var pair in editions.OrderBy(pair => pair.Key.Year).ThenBy(pair => pair.Key.Id))
                {
                    var edition = pair.Value;
                    if (edition.Delivery <= day && edition.FinalRank() is int rank)
                        yield return (pair.Key.Id, rank, edition.Delivery);
                }
            }

            private Edition TryPrepare(Cup definition, DateTime day)
            {
                if (day < definition.QualificationDate || (IsFps && definition.QualificationDate < league.FpsWorldCupStart))
                    return null;
                var key = (definition.FirstMatch.Year, definition.Id);
                if (editions.TryGetValue(key, out var edition))
                    return edition;

                // EMGame snapshots existing ranks on the first day of the event month, before that day's matches.
                DateTime lastRankDay = definition.QualificationDate.AddDays(-1);
                var standings = new Dictionary<int, LegacyOpeningStandings>();
                foreach (int leagueId in definition.RequiredLeagueRanks.Keys)
                {
                    var table = league.GetWorldTopDivisionStandings(leagueId, lastRankDay);
                    if (table == null || table.Rows.Count == 0 ||
                        table.SettledMatches != league.GetWorldTopDivisionFixtures(leagueId, lastRankDay).Count)
                        return null;
                    standings.Add(leagueId, table);
                }
                var ranks = standings.ToDictionary(standing => standing.Key,
                    standing => (IReadOnlyList<int>)standing.Value.Rows.Select(row => row.TeamId).ToArray());
                IEnumerable<LeagueTeam> roster;
                if (IsFps)
                    roster = ranks.Values.SelectMany(teams => teams).Select(league.GetMatchTeam).ToArray();
                else if (definition.Id == Cup.MidSeason && definition.FirstMatch.Year == league.OpeningDate.Year)
                    roster = league.GetTopRoster().Teams.Concat(league.worldAiDivisions.Values.Where(division => division.Config.Level == 4)
                        .SelectMany(division => division.Teams)).ToArray();
                else
                    roster = league.GetWorldMobaTeams();
                int[] teamIds = roster.Select(team => team.Id).ToArray();
                Cup.GroupStage groups;
                if (pending.TryGetValue(key, out var saved))
                    groups = definition.RestoreGroupStage(saved.participants, league.PlayerTeam.Id, teamIds, ranks);
                else
                {
                    var random = new LegacyMobaRandom(unchecked((league.gameSeed ^ definition.Id ^ definition.FirstMatch.Year) & int.MaxValue));
                    if (!definition.TryCreateGroupStage(definition.QualificationDate, ranks, league.PlayerTeam.Id,
                        teamIds, random, out groups))
                        return null;
                }
                edition = new Edition(league, definition, groups, standings, roster);
                if (saved != null)
                {
                    edition.Load(saved);
                    pending.Remove(key);
                }
                editions.Add(key, edition);
                return edition;
            }

            internal Saved[] Capture(DateTime day) => editions.OrderBy(entry => entry.Key.Year).ThenBy(entry => entry.Key.Id)
                .Where(entry => Definition(entry.Key.Id, entry.Key.Year).QualificationDate <= day)
                .Select(entry => entry.Value.Capture(day)).ToArray();

            internal void Load(Saved[] entries, DateTime day)
            {
                foreach (var saved in entries)
                {
                    if (saved == null || !Cup.Supports(league.GameType, saved.cupId))
                        throw new InvalidDataException("Invalid world cup edition.");
                    int year = saved.year == 0 ? league.OpeningDate.Year : saved.year;
                    var key = (year, saved.cupId);
                    if (year < league.OpeningDate.Year || year > day.Year || Definition(saved.cupId, year).QualificationDate > day ||
                        (IsFps && Definition(saved.cupId, year).QualificationDate < league.FpsWorldCupStart))
                        throw new InvalidDataException("The saved world cup is outside its calendar.");
                    int seasonId = checked(year * 1000000 + saved.cupId);
                    if (saved.results != null && saved.results.Any(result => result.seasonId != seasonId ||
                        new DateTime(result.fixtureTicks).Date > day))
                        throw new InvalidDataException("The saved AI result is outside its world cup edition.");
                    if (!pending.TryAdd(key, saved))
                        throw new InvalidDataException("Duplicate saved world cup edition.");
                }
            }

            internal void ValidateRestoredResults()
            {
                if (pending.Count != 0 || editions.Values.Any(edition => edition.HasUnrestoredResults))
                    throw new InvalidDataException("A saved world cup result has no due official fixture.");
            }
        }
    }
}
