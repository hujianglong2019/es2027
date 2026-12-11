using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using Fixture = ESportsClub.Club.LegacyRegularSchedule.Fixture;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        internal static readonly string[] CupRoundNames = { "资格赛", "半决赛", "决赛" };
        private readonly Dictionary<(int Year, int Id), OpeningCup> openingCups = new();

        internal IEnumerable<OpeningCup> OpeningCups => GetOpeningCups(OpeningDate.Year);
        internal OpeningCup GetOpeningCup(int id) => GetOpeningCupEdition(id, OpeningDate.Year);

        internal IEnumerable<OpeningCup> GetOpeningCups(int year) => config.OpeningCups.Values
            .Where(cup => year >= OpeningDate.Year && cup.OccursIn(year))
            .OrderBy(cup => cup.BaseDay).Select(cup => GetOpeningCupEdition(cup.Id, year));

        internal IEnumerable<OpeningCup> GetOpeningCupsForBrowser(DateTime day) =>
            openingCups.Values.Where(cup => cup.Year < day.Year && cup.Entered).OrderBy(cup => cup.FirstDay).ToArray()
                .Concat(GetOpeningCups(day.Year));

        internal OpeningCup GetOpeningCupEdition(int id, int year)
        {
            if (!openingCups.TryGetValue((year, id), out var cup))
            {
                if (!config.OpeningCups.TryGetValue(id, out var definition) ||
                    year < OpeningDate.Year || !definition.OccursIn(year))
                    throw new InvalidDataException($"Cup {id} is not available in {year}.");
                openingCups.Add((year, id), cup = new OpeningCup(this, definition, year));
            }
            return cup;
        }

        internal OpeningCup.Saved[] CaptureOpeningCups(DateTime day) => openingCups.Values
            .Select(cup => cup.Capture(day)).Where(record => record != null)
            .OrderBy(record => record.registrationTicks).ThenBy(record => record.cupId).ToArray();

        internal void RestoreOpeningCups(OpeningCup.Saved legacy, OpeningCup.Saved[] saved, DateTime day, bool spring) =>
            RestoreOpeningCupRegistrations(legacy, saved, day,
                spring ? OpeningDate : NextSeasonStartDate, spring ? NextSeasonStartDate : day.Date.AddDays(1));

        internal void RestoreOpeningCupRegistrations(OpeningCup.Saved legacy, OpeningCup.Saved[] saved,
            DateTime checkpointDay, DateTime startInclusive, DateTime endExclusive)
        {
            IEnumerable<OpeningCup.Saved> records = saved ?? Array.Empty<OpeningCup.Saved>();
            if (legacy is { registrationTicks: > 0 })
                records = records.Append(legacy);
            foreach (var record in records)
            {
                if (record == null || record.registrationTicks <= 0 || record.registrationTicks > checkpointDay.Date.Ticks)
                    throw new InvalidDataException("Invalid saved cup registration.");
                var entered = new DateTime(record.registrationTicks);
                int year = record.year == 0 ? entered.Year : record.year;
                if (entered != entered.Date || entered < OpeningDate || entered.Year != year ||
                    (record.cupId == 0 && year != OpeningDate.Year))
                    throw new InvalidDataException("Invalid saved cup edition.");
                if (entered < startInclusive.Date || entered >= endExclusive.Date)
                    continue;
                var cup = GetOpeningCupEdition(record.cupId == 0 ? OpeningCup.YouthCupId : record.cupId, year);
                cup.Restore(record, checkpointDay);
            }
        }

        internal void FinishRestoringOpeningCups(DateTime day)
        {
            foreach (var cup in openingCups.Values.Where(cup => cup.Entered))
                cup.FinishRestore(day);
            AdvanceOpeningCupThrough(day);
        }

        internal (string Name, string Round) GetCupMatchLabels(PlayerFixture fixture)
        {
            if (fixture.IsWorldCup)
                return (GetWorldCupCompetitionName(fixture), GetWorldCupRoundName(fixture));
            var cup = GetOpeningCupEdition(fixture.CompetitionId, fixture.SeasonId / 1000000);
            return (cup.Name, cup.RoundName(fixture.CupRound));
        }

        internal void PrepareOpeningCupResult(DateTime day, int seasonId) =>
            GetOpeningCupEdition(seasonId % 1000000, seasonId / 1000000).AdvanceThrough(day.Date);

        internal IEnumerable<PlayerFixture> GetOpeningCupFixtures(DateTime day) => openingCups.Values
            .Where(cup => cup.Year == day.Year && cup.Entered)
            .SelectMany(cup => cup.GetPlayerFixtures(day)).OrderBy(fixture => fixture.MatchId);

        private LeagueTeam GetOpeningCupOpponent(int teamId) => openingCups.Values
            .Select(cup => cup.GetOpponent(teamId)).FirstOrDefault(team => team != null);

        internal void AdvanceOpeningCupThrough(DateTime day)
        {
            foreach (var cup in openingCups.Values.Where(cup => cup.Entered && cup.FirstDay <= day.Date))
            {
                cup.AdvanceThrough(day.Date);
                var delivery = cup.LastDay.AddDays(1);
                if (day.Date >= delivery && cup.FinalRank() is int rank)
                    QueueCupRewards(cup.Id, rank, delivery);
            }
        }

        private IEnumerable<LeagueTeam> GetRegisteredCupTeams(string division, DateTime day)
        {
            if (division is "CN" or "KR")
                return new[] { 4, 3, 2, 1 }.SelectMany(tier => GetRegisteredCupTeams(division + tier, day));
            int level = division[2] - '0';
            if (level == 1)
                return GetWorldAiDivision(division).Teams;
            if (division.StartsWith("CN", StringComparison.Ordinal))
                return GetCupDomesticTeams(level, day);
            if (day.Year == OpeningDate.Year)
                return GetWorldAiDivision(division).Teams;
            var schedule = GetWorldForeignSchedule(division, day);
            var region = GetWorldAiRegion(division.Substring(0, 2));
            return GetSignedClubIds(schedule).Select(clubId => region.Clubs[clubId]);
        }

        internal sealed partial class OpeningCup
        {
            internal const int YouthCupId = 501;

            internal sealed class Match
            {
                internal readonly Fixture Fixture;
                internal readonly LeagueTeam First, Second;
                internal readonly PlayerFixture Player;
                internal readonly int GroupIndex;
                internal LegacyOpeningAiMatchResult AiResult;

                internal Match(Fixture fixture, LeagueTeam first, LeagueTeam second, LeagueTeam player, int cupId, int groupIndex = -1)
                {
                    (Fixture, First, Second, GroupIndex) = (fixture, first, second, groupIndex);
                    if (first.Id == player.Id || second.Id == player.Id)
                    {
                        int opponent = first.Id == player.Id ? second.Id : first.Id;
                        Player = new PlayerFixture(fixture.Date, player.Id, opponent, fixture.MatchType, cupId,
                            fixture.SeasonId, fixture.MatchId, fixture.RoundIndex);
                    }
                }

                internal LeagueTeam Winner(LegacyOpeningLeague league)
                {
                    if (Player != null)
                    {
                        if (league.GetMobaResult(Player) is not { } result)
                            return null;
                        return result.WinnerSide == 0 ? league.PlayerTeam : First.Id == league.PlayerTeam.Id ? Second : First;
                    }
                    return AiResult == null ? null : AiResult.WinnerSide == 0 ? First : Second;
                }

                internal float RatingFor(LegacyOpeningLeague league, int teamId)
                {
                    static float Rating(int kills, int deaths, int assists) => (kills + assists) / (float)(deaths + 1);
                    if (Player != null)
                    {
                        bool onPlayerTeam = teamId == Player.Team1Id;
                        return league.GetMobaGames(Player).Where(game => game.Statistics != null)
                            .SelectMany(game => onPlayerTeam ? game.Statistics.Player : game.Statistics.Opponent)
                            .Sum(row => Rating(row.Kills, row.Deaths, row.Assists));
                    }
                    var aiPlayers = teamId == First.Id ? AiResult.Team1Players : AiResult.Team2Players;
                    return aiPlayers.Sum(row => Rating(row.Kills, row.Deaths, row.Assists));
                }
            }

            [Serializable]
            internal sealed class Saved
            {
                public int cupId;
                public int year;
                public long registrationTicks;
                public int[] entrants;
                public LegacyOpeningAiMatchResult.Saved[] opponents;
            }

            private readonly LegacyOpeningLeague league;
            private readonly DateTime[] rounds;
            private readonly LegacyOpeningCupDefinition definition;
            private readonly Match[][] bracket;
            private readonly Dictionary<int, LeagueTeam> guests = new();
            private readonly Dictionary<int, LegacyOpeningAiMatchResult.Saved> savedAi = new();
            private DateTime? registration;
            private int[] originalEntrants;

            internal int Id => definition.Id;
            internal int Year { get; }
            internal int SeasonId => checked(Year * 1000000 + Id);
            internal string Name => definition.Name;
            internal bool IsCityCup => definition.IsCityCup;
            internal DateTime RegistrationOpen { get; }
            internal DateTime FirstDay => rounds[0].Date;
            internal DateTime LastDay => rounds[^1].Date;
            internal bool Entered => registration.HasValue;

            internal OpeningCup(LegacyOpeningLeague league, LegacyOpeningCupDefinition definition, int year)
            {
                this.league = league;
                this.definition = definition;
                Year = year;
                var first = new DateTime(year, 1, 1, 11, 0, 0).AddDays(definition.BaseDay);
                rounds = definition.Days.Select(day => first.AddDays(day)).ToArray();
                bracket = new Match[definition.PlayoffRoundCount][];
                // GetCupsForMonth treats the configured date as a one-based day of year.
                var configuredDay = first.AddDays(-1);
                RegistrationOpen = new DateTime(year, configuredDay.Month, 1);
            }

            internal int RoundCount => rounds.Length;
            internal DateTime RoundDate(int index) => rounds[index];
            internal int SeriesFormat(int index) => definition.Systems[index];
            internal string RoundName(int index)
            {
                if (bracket.Length == 0)
                    return "循环赛";
                int playoffRound = index - definition.PlayoffRoundOffset;
                if (playoffRound < 0)
                    return "小组赛";
                if (bracket.Length == 2)
                    return CupRoundNames[playoffRound + 1];
                return playoffRound == 0 && !definition.ReseedSemifinals ? "四分之一决赛" : CupRoundNames[playoffRound];
            }

            internal bool CanRegister(DateTime day) => !Entered && day.Date >= RegistrationOpen && day.Date < FirstDay &&
                !league.openingCups.Values.Any(other => other.Entered && FirstDay <= other.LastDay && LastDay >= other.FirstDay);

            internal bool Register(DateTime day) => Register(day, null);

            private bool Register(DateTime day, int[] entrantIds)
            {
                int aiSlots = definition.Invitations.Sum(invitation => invitation.Count);
                if (!CanRegister(day) || (entrantIds != null && entrantIds.Length != aiSlots))
                    return false;
                int editionSeed = unchecked((Year - league.OpeningDate.Year) * 397);
                var random = new LegacyMobaRandom((league.gameSeed ^ Id ^ editionSeed) & int.MaxValue);
                var invitees = new List<LeagueTeam>();
                int playerSlot = definition.PlayerSlot;
                if (definition.FixedReplacements != null)
                {
                    playerSlot = DrawFixedClubs(invitees, aiSlots);
                    if (entrantIds != null && !invitees.Select(team => team.Id).SequenceEqual(entrantIds))
                        throw new InvalidDataException("The saved cup entrants do not match its fixed club draw.");
                }
                else
                {
                    foreach (var invitation in definition.Invitations)
                    {
                        var pool = league.GetRegisteredCupTeams(invitation.Division, day)
                            .Where(team => team.Id != league.PlayerTeam.Id && invitees.All(invited => invited.Id != team.Id)).ToList();
                        if (pool.Count < invitation.Count)
                            throw new InvalidDataException($"Not enough eligible cup opponents from {invitation.Division}.");
                        for (int draw = 0; draw < invitation.Count; draw++)
                        {
                            int picked = entrantIds == null ? random.Next() % pool.Count :
                                pool.FindIndex(team => team.Id == entrantIds[invitees.Count]);
                            if (picked < 0)
                                throw new InvalidDataException("The saved cup entrant is outside its invitation pool.");
                            invitees.Add(pool[picked]);
                            pool.RemoveAt(picked);
                        }
                    }
                }
                originalEntrants = invitees.Select(team => team.Id).ToArray();
                foreach (var guest in invitees)
                    guests.Add(guest.Id, guest);
                invitees.Insert(playerSlot, league.PlayerTeam);
                if (HasGroups)
                    groupStage = new GroupStage(this, invitees);
                else
                    bracket[0] = Pair(0, invitees);
                registration = day.Date;
                return true;
            }

            private int DrawFixedClubs(List<LeagueTeam> invitees, int aiSlots)
            {
                // A club that gave up its MOBA team when the player was created has no SPC entry.
                var clubs = league.GetWorldMobaTeams().ToDictionary(team => team.ClubId);
                foreach (var invitation in definition.Invitations)
                    if (clubs.TryGetValue(invitation.ClubId, out var team))
                        invitees.Add(team);
                int playerSlot = invitees.Count;
                foreach (int clubId in definition.FixedReplacements)
                {
                    if (invitees.Count == aiSlots)
                        break;
                    if (clubs.TryGetValue(clubId, out var team) && !invitees.Contains(team))
                        invitees.Add(team);
                }
                if (invitees.Count != aiSlots)
                    throw new InvalidDataException("The fixed cup draw has no eligible club for a vacant slot.");
                return playerSlot;
            }

            private Match[] Pair(int round, IReadOnlyList<LeagueTeam> participants)
            {
                int phaseRound = round + definition.PlayoffRoundOffset;
                var date = rounds[phaseRound];
                int dayMatchOffset = 0;
                for (int previous = round - 1; previous >= 0 && rounds[previous + definition.PlayoffRoundOffset] == date; previous--)
                    dayMatchOffset += bracket[previous].Length;
                var matches = new Match[participants.Count / 2];
                for (int i = 0; i < matches.Length; i++)
                {
                    var first = participants[i * 2];
                    var second = participants[i * 2 + 1];
                    int matchId = date.DayOfYear * 1000 + dayMatchOffset + i + 1;
                    var fixture = new Fixture(SeasonId, matchId, phaseRound, i * 2, i * 2 + 1,
                        first.OriginalSlotClubId, second.OriginalSlotClubId, SeriesFormat(phaseRound), date);
                    matches[i] = new Match(fixture, first, second, league.PlayerTeam, Id);
                }
                return matches;
            }

            internal void AdvanceThrough(DateTime day)
            {
                if (!Entered)
                    return;
                if (groupStage != null && (bracket.Length == 0 || bracket[0] == null))
                {
                    foreach (var match in groupStage.Matches)
                        if (match.Fixture.Date.Date <= day.Date)
                            SettleAiMatch(match);
                    if (bracket.Length == 0 || !groupStage.IsComplete(league))
                        return;
                    bracket[0] = Pair(0, groupStage.SeedPlayoffs(this));
                }

                for (int round = 0; round < bracket.Length; round++)
                {
                    if (round > 0 && bracket[round] == null)
                    {
                        var previous = bracket[round - 1];
                        if (previous.Any(match => match.Winner(league) == null))
                            break;
                        // APT-NO-4 sorts the qualifying winners by the original summed player-rating tiebreak.
                        var ordered = round == 1 && definition.ReseedSemifinals
                            ? previous.OrderByDescending(match => match.RatingFor(league, match.Winner(league).Id)) : previous.AsEnumerable();
                        bracket[round] = Pair(round, ordered.Select(match => match.Winner(league)).ToArray());
                    }
                    if (rounds[round + definition.PlayoffRoundOffset].Date > day.Date)
                        break;
                    foreach (var match in bracket[round])
                        SettleAiMatch(match);
                }
            }

            private void SettleAiMatch(Match match)
            {
                if (match.Player == null && match.AiResult == null)
                    match.AiResult = savedAi.Remove(match.Fixture.MatchId, out var saved)
                        ? saved.Restore(match.Fixture) : league.SimulateAiMatch(match.Fixture,
                            league.GetMatchTeam(match.First.Id), league.GetMatchTeam(match.Second.Id));
            }

            internal IEnumerable<PlayerFixture> GetPlayerFixtures(DateTime day) => Matches
                .Where(match => match.Player != null && match.Fixture.Date.Date == day.Date).Select(match => match.Player);

            internal LeagueTeam GetOpponent(int teamId) => guests.TryGetValue(teamId, out var team) ? team : null;
            internal IEnumerable<Match> Matches => (groupStage?.Matches ?? Enumerable.Empty<Match>())
                .Concat(bracket.Where(round => round != null).SelectMany(round => round));

            internal int? FinalRank()
            {
                if (bracket.Length == 0)
                    return groupStage?.IsComplete(league) == true
                        ? groupStage.Standings(league, 0).FindIndex(row => row.Team.Id == league.PlayerTeam.Id) + 1
                        : null;
                if (bracket[^1]?[0] is not { } final || final.Winner(league) is not { } winner)
                    return null;
                // Retain the rank that already determined the archived prize and sponsor outcome.
                var recorded = league.cupRewards?.RecordedRank(Id, Year) ??
                    league.cupSponsors?.RecordedRank(Id, LastDay.AddDays(1));
                if (recorded.HasValue)
                    return recorded;
                if (final.Player != null)
                    return winner.Id == league.PlayerTeam.Id ? 1 : 2;
                if (groupStage != null && !bracket[0].Any(match => match.Player != null))
                    return groupStage.TeamCount;
                if (bracket.Length == 2)
                    return RankEliminatedClubs(0, 3);
                if (bracket[1].Any(match => match.Player != null))
                    return RankEliminatedClubs(1, 3);
                return RankEliminatedClubs(0, 5);
            }

            private int RankEliminatedClubs(int round, int firstRank)
            {
                var eliminated = bracket[round].Select(match =>
                    match.Winner(league).Id == match.First.Id ? match.Second.Id : match.First.Id).ToList();
                // Original EMCup appends the non-promoted qualifier teams in their starting order.
                if (!definition.ReseedSemifinals || round > 0)
                {
                    var phaseMatches = round > 0 && !definition.ReseedSemifinals
                        ? bracket.Take(round + 1).SelectMany(matches => matches).ToArray()
                        : bracket[round];
                    float PhaseRating(int teamId) => phaseMatches
                        .Where(match => match.First.Id == teamId || match.Second.Id == teamId)
                        .Average(match => match.RatingFor(league, teamId));
                    eliminated = eliminated.OrderByDescending(PhaseRating).ToList();
                }
                return firstRank + eliminated.IndexOf(league.PlayerTeam.Id);
            }

            internal Saved Capture(DateTime day) => registration is { } entered && entered <= day.Date ? new Saved
            {
                cupId = Id,
                year = Year,
                registrationTicks = entered.Ticks,
                entrants = originalEntrants,
                opponents = Matches.Where(match => match.Fixture.Date.Date <= day.Date && match.AiResult != null)
                    .Select(match => new LegacyOpeningAiMatchResult.Saved(match.AiResult)).ToArray()
            } : null;

            internal void Restore(Saved saved, DateTime day)
            {
                var entered = new DateTime(saved.registrationTicks);
                if (entered > day.Date || entered != entered.Date || !Register(entered,
                    saved.entrants is { Length: > 0 } ? saved.entrants : null))
                    throw new InvalidDataException("Invalid opening cup registration.");
                foreach (var record in saved.opponents ?? Array.Empty<LegacyOpeningAiMatchResult.Saved>())
                    if (record.seasonId != SeasonId || record.fixtureTicks < entered.Ticks ||
                        record.fixtureTicks >= day.Date.AddDays(1).Ticks || !savedAi.TryAdd(record.matchId, record))
                        throw new InvalidDataException("Invalid or duplicated AI cup result.");
            }

            internal void FinishRestore(DateTime day)
            {
                AdvanceThrough(day);
                if (savedAi.Count != 0)
                    throw new InvalidDataException("Saved cup results do not match the opening cup bracket.");
            }
        }
    }
}
