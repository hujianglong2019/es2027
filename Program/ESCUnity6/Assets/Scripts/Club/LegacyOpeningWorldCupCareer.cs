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
        public enum WorldCupEntry { BeforeQualification, AwaitingStandings, AiOnly, PlayerQualified }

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
            public int? ChampionTeamId { get; }

            internal WorldCupStatus(Cup definition, WorldCupEntry entry,
                IReadOnlyDictionary<int, LegacyOpeningStandings> qualificationStandings = null,
                IReadOnlyList<IReadOnlyList<LeagueTeam>> groups = null,
                IReadOnlyList<Cup.Match> groupMatches = null, IReadOnlyList<Cup.Match> knockoutMatches = null,
                IReadOnlyList<LegacyOpeningAiMatchResult> settledAiMatches = null, int? championTeamId = null,
                Cup.GroupStage groupStandings = null)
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
                this.groupStandings = groupStandings;
            }

            public IReadOnlyList<Cup.Standing> GetGroupStandings(int index) =>
                groupStandings?.GetStandings(index) ?? Array.Empty<Cup.Standing>();
        }

        private WorldCupCareer worldCupCareer;
        private WorldCupCareer WorldCups => worldCupCareer ??= new WorldCupCareer(this);

        public WorldCupStatus GetWorldCupStatus(int cupId, DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            return WorldCups.GetStatus(cupId, day.Date);
        }

        private void AdvanceWorldCupCareerThrough(DateTime day)
        {
            // The first original title does not resolve its entrants until June.
            if (day.Date >= new DateTime(OpeningDate.Year, 6, 1))
                WorldCups.AdvanceThrough(day.Date);
        }

        internal WorldCupCareer.Saved[] CaptureWorldCupCareer(DateTime day) => worldCupCareer?.Capture(day.Date);

        internal void RestoreWorldCupCareer(WorldCupCareer.Saved[] records, DateTime day)
        {
            if (records is { Length: > 0 })
                WorldCups.Restore(records, day.Date);
            AdvanceWorldCupCareerThrough(day);
        }

        internal sealed class WorldCupCareer
        {
            [Serializable]
            internal sealed class Saved
            {
                public int cupId;
                public int[] participants;
                public LegacyOpeningAiMatchResult.Saved[] results;
            }

            private sealed class Edition
            {
                private readonly LegacyOpeningLeague league;
                private readonly Cup definition;
                private readonly Cup.GroupStage groups;
                private readonly IReadOnlyDictionary<int, LegacyOpeningStandings> qualification;
                private readonly IReadOnlyList<IReadOnlyList<LeagueTeam>> teams;
                private readonly Dictionary<int, LeagueTeam> byTeam;
                private readonly Dictionary<int, LegacyOpeningAiMatchResult> results = new();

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
                }

                private LegacyOpeningAiMatchResult Play(Cup.Match match,
                    Dictionary<int, LegacyOpeningAiMatchResult.Saved> restored)
                {
                    var first = byTeam[match.FirstTeamId];
                    var second = byTeam[match.SecondTeamId];
                    var fixture = new Fixture(checked(match.Date.Year * 1000000 + definition.Id), match.Id, match.Round,
                        match.Slot * 2, match.Slot * 2 + 1, first.OriginalSlotClubId, second.OriginalSlotClubId,
                        match.BestOf, match.Date);
                    var result = restored != null && restored.Remove(match.Id, out var saved)
                        ? saved.Restore(fixture) : league.SimulateAiMatch(fixture, first, second);
                    results.Add(match.Id, result);
                    return result;
                }

                internal void AdvanceThrough(DateTime day, Dictionary<int, LegacyOpeningAiMatchResult.Saved> restored = null)
                {
                    bool CanSimulate(Cup.Match match) => match.Date.Date <= day && !results.ContainsKey(match.Id) &&
                        match.FirstTeamId != league.PlayerTeam.Id && match.SecondTeamId != league.PlayerTeam.Id;

                    foreach (var match in groups.Matches.Where(CanSimulate))
                        RecordGroupMatch(groups, Play(match, restored));
                    if (groups.CreateKnockout() is not { } bracket)
                        return;
                    foreach (var round in definition.KnockoutDates.Where(date => date.Date <= day))
                        foreach (var match in bracket.Matches.Where(match => match.Date == round && CanSimulate(match)).ToArray())
                        {
                            var result = Play(match, restored);
                            int target = match.BestOf / 2 + 1;
                            int firstWins = result.WinnerSide == 0 ? target : result.LosingWins;
                            int secondWins = result.WinnerSide == 1 ? target : result.LosingWins;
                            if (!bracket.TryRecordSeries(match.Id, firstWins, secondWins))
                                throw new InvalidDataException("A world cup BO5 result does not match its official fixture.");
                        }
                }

                internal WorldCupStatus Status(DateTime day)
                {
                    var history = MatchesThrough(day).ToArray();
                    var datedGroups = new Cup.GroupStage(definition, groups.Participants.Select(group => group.ToArray()).ToArray(),
                        groups.PlayerMustEnter);
                    int lastGroupMatch = groups.Matches[^1].Id;
                    foreach (var result in history.Where(result => result.Fixture.MatchId <= lastGroupMatch))
                        RecordGroupMatch(datedGroups, result);
                    var knockout = day >= groups.Matches[^1].Date.Date ? groups.CreateKnockout() : null;
                    // A historical query may not expose a future series winner or a future knockout seed.
                    var due = knockout?.Matches.Where(match => match.Round == 0 ||
                        definition.KnockoutDates[match.Round - 1].Date <= day).ToArray() ?? Array.Empty<Cup.Match>();
                    return new WorldCupStatus(definition, groups.PlayerMustEnter ? WorldCupEntry.PlayerQualified : WorldCupEntry.AiOnly,
                        qualification, teams, groups.Matches, Array.AsReadOnly(due), Array.AsReadOnly(history),
                        day >= definition.KnockoutDates[^1].Date ? knockout?.ChampionTeamId : null, datedGroups);
                }

                private static void RecordGroupMatch(Cup.GroupStage stage, LegacyOpeningAiMatchResult result)
                {
                    static float Rating(LegacyOpeningAiMatchResult.MemberKda row) =>
                        (row.Kills + row.Assists) / (float)(row.Deaths + 1);
                    if (!stage.TryRecordMatch(result.Fixture.MatchId, result.WinnerSide,
                            result.Team1Players.Sum(Rating), result.Team2Players.Sum(Rating)))
                        throw new InvalidDataException("A world cup group result does not match its official fixture.");
                }

                internal Saved Capture(DateTime day) => new()
                {
                    cupId = definition.Id,
                    participants = groups.Participants.SelectMany(group => group).ToArray(),
                    results = MatchesThrough(day).Select(result => new LegacyOpeningAiMatchResult.Saved(result)).ToArray()
                };

                internal void Restore(Saved saved, DateTime day)
                {
                    if (saved.participants == null ||
                        !groups.Participants.SelectMany(group => group).SequenceEqual(saved.participants))
                        throw new InvalidDataException("The saved world cup no longer matches its qualifying tables.");
                    var records = new Dictionary<int, LegacyOpeningAiMatchResult.Saved>();
                    foreach (var result in saved.results ?? Array.Empty<LegacyOpeningAiMatchResult.Saved>())
                        if (!records.TryAdd(result.matchId, result))
                            throw new InvalidDataException("Duplicate saved world cup match.");
                    AdvanceThrough(day, records);
                    if (records.Count > 0)
                        throw new InvalidDataException("A saved world cup result has no due AI fixture.");
                }

                private IEnumerable<LegacyOpeningAiMatchResult> MatchesThrough(DateTime day) => results.Values
                    .Where(result => result.Fixture.Date.Date <= day).OrderBy(result => result.Fixture.MatchId);
            }

            private static readonly int[] CupIds = { Cup.MidSeason, Cup.GlobalFinals };
            private readonly LegacyOpeningLeague league;
            private readonly Dictionary<(int Year, int Id), Cup> definitions = new();
            private readonly Dictionary<int, Edition> editions = new();

            internal WorldCupCareer(LegacyOpeningLeague league) => this.league = league;

            private Cup Definition(int cupId, int year)
            {
                var key = (year, cupId);
                if (!definitions.TryGetValue(key, out var definition))
                    definitions.Add(key, definition = Cup.Load(cupId, year));
                return definition;
            }

            internal WorldCupStatus GetStatus(int cupId, DateTime day)
            {
                var definition = Definition(cupId, day.Year);
                if (day < definition.QualificationDate)
                    return new WorldCupStatus(definition, WorldCupEntry.BeforeQualification);
                if (TryPrepare(definition, day) is not { } edition)
                    return new WorldCupStatus(definition, WorldCupEntry.AwaitingStandings);
                edition.AdvanceThrough(day);
                return edition.Status(day);
            }

            internal void AdvanceThrough(DateTime day)
            {
                int seasonYear = league.OpeningDate.Year;
                foreach (int id in CupIds)
                    TryPrepare(Definition(id, seasonYear), day)?.AdvanceThrough(day);
            }

            private Edition TryPrepare(Cup definition, DateTime day)
            {
                if (definition.FirstMatch.Year != league.OpeningDate.Year || day < definition.QualificationDate)
                    return null;
                if (editions.TryGetValue(definition.Id, out var edition))
                    return edition;

                // EMGame snapshots the existing ranks at the start of day one, before any matches that day.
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
                var roster = definition.Id == Cup.GlobalFinals ? league.GetWorldMobaTeams() :
                    league.GetTopRoster().Teams.Concat(league.worldAiDivisions.Values.Where(division => division.Config.Level == 4)
                        .SelectMany(division => division.Teams)).ToArray();
                // Isolate the new championship draw from the existing league, player and cup random streams.
                var random = new LegacyMobaRandom(unchecked((league.gameSeed ^ definition.Id ^ definition.FirstMatch.Year) & int.MaxValue));
                if (!definition.TryCreateGroupStage(definition.QualificationDate, ranks, league.PlayerTeam.Id,
                    roster.Select(team => team.Id).ToArray(), random, out var groups))
                    return null;
                editions.Add(definition.Id, edition = new Edition(league, definition, groups, standings, roster));
                return edition;
            }

            internal Saved[] Capture(DateTime day) => editions.OrderBy(entry => entry.Key)
                .Where(entry => Definition(entry.Key, league.OpeningDate.Year).QualificationDate <= day)
                .Select(entry => entry.Value.Capture(day)).ToArray();

            internal void Restore(Saved[] entries, DateTime day)
            {
                var seen = new HashSet<int>();
                foreach (var saved in entries)
                {
                    if (saved == null || !CupIds.Contains(saved.cupId) || !seen.Add(saved.cupId) ||
                        TryPrepare(Definition(saved.cupId, league.OpeningDate.Year), day) is not { } edition)
                        throw new InvalidDataException("The saved world cup edition has no real qualifying tables.");
                    edition.Restore(saved, day);
                }
            }
        }
    }
}
