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
        private readonly Dictionary<int, OpeningCup> openingCups = new();
        private readonly Dictionary<string, LeagueTeam[]> cupDivisions = new();

        internal IEnumerable<OpeningCup> OpeningCups => config.OpeningCups.Values
            .Where(cup => (OpeningDate.Year - cup.FirstYear) % cup.RepeatYears == 0)
            .OrderBy(cup => cup.BaseDay).Select(cup => GetOpeningCup(cup.Id));

        internal OpeningCup GetOpeningCup(int id)
        {
            if (!openingCups.TryGetValue(id, out var cup))
            {
                if (!config.OpeningCups.TryGetValue(id, out var definition) ||
                    (OpeningDate.Year - definition.FirstYear) % definition.RepeatYears != 0)
                    throw new InvalidDataException($"Cup {id} is not available in this season.");
                openingCups.Add(id, cup = new OpeningCup(this, definition));
            }
            return cup;
        }

        internal OpeningCup.Saved[] CaptureOpeningCups(DateTime day) => openingCups.Values
            .Where(cup => cup.Entered).OrderBy(cup => cup.FirstDay).Select(cup => cup.Capture(day)).ToArray();

        internal void RestoreOpeningCups(OpeningCup.Saved legacy, OpeningCup.Saved[] saved, DateTime day, bool spring)
        {
            var records = saved ?? Array.Empty<OpeningCup.Saved>();
            if (legacy is { registrationTicks: > 0 })
                records = records.Append(legacy).ToArray();
            foreach (var record in records)
            {
                if (record == null || record.registrationTicks <= 0)
                    throw new InvalidDataException("Invalid saved cup registration.");
                var cup = GetOpeningCup(record.cupId == 0 ? OpeningCup.YouthCupId : record.cupId);
                if ((cup.FirstDay < NextSeasonStartDate) == spring)
                    cup.Restore(record, day);
            }
        }

        internal void FinishRestoringOpeningCups(DateTime day)
        {
            foreach (var cup in openingCups.Values.Where(cup => cup.Entered))
                cup.FinishRestore(day);
            AdvanceOpeningCupThrough(day);
        }

        internal void PrepareOpeningCupResult(DateTime day, int seasonId) =>
            GetOpeningCup(seasonId % 1000000).AdvanceThrough(day.Date);

        internal IEnumerable<PlayerFixture> GetOpeningCupFixtures(DateTime day) => openingCups.Values
            .SelectMany(cup => cup.GetPlayerFixtures(day)).OrderBy(fixture => fixture.MatchId);

        private LeagueTeam GetOpeningCupOpponent(int teamId) => openingCups.Values
            .Select(cup => cup.GetOpponent(teamId)).FirstOrDefault(team => team != null);

        internal void AdvanceOpeningCupThrough(DateTime day)
        {
            foreach (var cup in openingCups.Values)
            {
                cup.AdvanceThrough(day.Date);
                var delivery = cup.LastDay.AddDays(1);
                if (day.Date >= delivery && cup.FinalRank() is int rank)
                    QueueCupRewards(cup.Id, rank, delivery);
            }
        }

        private IEnumerable<LeagueTeam> GetRegisteredCupTeams(string division, DateTime day)
        {
            int level = division[2] - '0';
            if (division.StartsWith("CN", StringComparison.Ordinal))
                return GetCupDomesticTeams(level, day);
            if (cupDivisions.TryGetValue(division, out var guests))
                return guests;
            string nation = division.Substring(0, 2) switch
            {
                "EU" => "GER", "NA" => "USA", "WC" => "AUS",
                "KR" => "KOR",
                _ => throw new InvalidDataException($"Unsupported cup division '{division}'.")
            };
            var definition = LegacyOpeningConfig.LoadCupOpponentLeague(nation, level);
            var generator = new LegacyStarterRoster(definition, gameSeed ^ definition.LeagueId, unitySeed ^ definition.LeagueId);
            var identities = generator.CreateLeagueClubIdentity();
            var rosters = generator.CreateAiRosters();
            guests = definition.ClubSlots.Select((slot, index) =>
            {
                var members = rosters[index].Select((member, position) => new LeagueMember(
                    200000 + slot.ClubId * 100 + position, slot.ClubId, member.Member, member.Contract,
                    0, member.Member.Growth.Personality, member.Member.Growth.TeamClaims, NoRelations)).ToArray();
                return new LeagueTeam(slot.ClubId, slot.ClubId, slot.ClubId, slot.Name, identities[index].Badge,
                    slot.Nation, identities[index].Region, members, new LegacyOpeningMobaTactics(
                        definition.MobaTactics[slot.TeamTemplateId], members.Length, definition.StarterRules.Development));
            }).ToArray();
            cupDivisions.Add(division, guests);
            return guests;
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
                        var result = league.GetMobaResult(Player);
                        var players = teamId == Player.Team1Id ? result.Statistics?.Player : result.Statistics?.Opponent;
                        return players?.Sum(row => Rating(row.Kills, row.Deaths, row.Assists)) ?? 0;
                    }
                    var aiPlayers = teamId == First.Id ? AiResult.Team1Players : AiResult.Team2Players;
                    return aiPlayers.Sum(row => Rating(row.Kills, row.Deaths, row.Assists));
                }
            }

            [Serializable]
            internal sealed class Saved
            {
                public int cupId;
                public long registrationTicks;
                public int[] entrants;
                public LegacyOpeningAiMatchResult.Saved[] opponents;
            }

            private readonly LegacyOpeningLeague league;
            private readonly DateTime[] rounds;
            private readonly LegacyOpeningCupDefinition definition;
            private readonly Match[][] bracket = new Match[3][];
            private readonly Dictionary<int, LeagueTeam> guests = new();
            private readonly Dictionary<int, LegacyOpeningAiMatchResult.Saved> savedAi = new();
            private DateTime? registration;
            private int[] originalEntrants;

            internal int Id => definition.Id;
            internal string Name => definition.Name;
            internal DateTime RegistrationOpen { get; }
            internal DateTime FirstDay => rounds[0].Date;
            internal DateTime LastDay => rounds[^1].Date;
            internal bool Entered => registration.HasValue;

            internal OpeningCup(LegacyOpeningLeague league, LegacyOpeningCupDefinition definition)
            {
                this.league = league;
                this.definition = definition;
                var first = new DateTime(league.OpeningDate.Year, 1, 1, 11, 0, 0).AddDays(definition.BaseDay);
                rounds = definition.Days.Select(day => first.AddDays(day)).ToArray();
                RegistrationOpen = new DateTime(rounds[0].Year, rounds[0].Month, 1);
            }

            internal int RoundCount => rounds.Length;
            internal DateTime RoundDate(int index) => rounds[index];
            internal int SeriesFormat(int index) => definition.Systems[index];
            internal string RoundName(int index)
            {
                int playoffRound = index - definition.PlayoffRoundOffset;
                if (playoffRound < 0)
                    return "小组赛";
                return playoffRound == 0 && !definition.ReseedSemifinals ? "四分之一决赛" : CupRoundNames[playoffRound];
            }

            internal bool CanRegister(DateTime day) => !Entered && day.Date >= RegistrationOpen && day.Date < FirstDay &&
                !league.openingCups.Values.Any(other => other.Entered && FirstDay <= other.LastDay && LastDay >= other.FirstDay) &&
                (HasGroups || !rounds.Any(date => league.GetScheduledPlayerFixture(date) != null));

            internal bool Register(DateTime day) => Register(day, null);

            private bool Register(DateTime day, int[] entrantIds)
            {
                int aiSlots = definition.Invitations.Sum(invitation => invitation.Count);
                if (!CanRegister(day) || (entrantIds != null && entrantIds.Length != aiSlots))
                    return false;
                var random = new LegacyMobaRandom(unchecked((league.gameSeed ^ Id) & int.MaxValue));
                var invitees = new List<LeagueTeam>();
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
                originalEntrants = invitees.Select(team => team.Id).ToArray();
                foreach (var guest in invitees)
                    guests.Add(guest.Id, guest);
                invitees.Add(league.PlayerTeam);
                if (HasGroups)
                    groupStage = new GroupStage(this, invitees);
                else
                    bracket[0] = Pair(0, invitees);
                registration = day.Date;
                return true;
            }

            private Match[] Pair(int round, IReadOnlyList<LeagueTeam> participants)
            {
                int phaseRound = round + definition.PlayoffRoundOffset;
                var date = rounds[phaseRound];
                var matches = new Match[participants.Count / 2];
                for (int i = 0; i < matches.Length; i++)
                {
                    var first = participants[i * 2];
                    var second = participants[i * 2 + 1];
                    int seasonId = checked(date.Year * 1000000 + Id);
                    int matchId = date.DayOfYear * 1000 + i + 1;
                    var fixture = new Fixture(seasonId, matchId, phaseRound, i * 2, i * 2 + 1,
                        first.OriginalSlotClubId, second.OriginalSlotClubId, SeriesFormat(phaseRound), date);
                    matches[i] = new Match(fixture, first, second, league.PlayerTeam, Id);
                }
                return matches;
            }

            internal void AdvanceThrough(DateTime day)
            {
                if (!Entered)
                    return;
                if (groupStage != null && bracket[0] == null)
                {
                    foreach (var match in groupStage.Matches)
                        if (match.Fixture.Date.Date <= day.Date)
                            SettleAiMatch(match);
                    if (!groupStage.IsComplete(league))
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
                if (bracket[2]?[0] is not { } final || final.Winner(league) is not { } winner)
                    return null;
                if (final.Player != null)
                    return winner.Id == league.PlayerTeam.Id ? 1 : 2;
                if (bracket[1].Any(match => match.Player != null))
                    return 3;
                if (definition.ReseedSemifinals)
                    return 8;
                if (groupStage != null && !bracket[0].Any(match => match.Player != null))
                    return groupStage.TeamCount;
                var eliminated = bracket[0].Select(match => (Match: match,
                    Team: match.Winner(league).Id == match.First.Id ? match.Second : match.First))
                    .OrderByDescending(entry => entry.Match.RatingFor(league, entry.Team.Id)).Select(entry => entry.Team.Id).ToArray();
                return 5 + Array.IndexOf(eliminated, league.PlayerTeam.Id);
            }

            internal Saved Capture(DateTime day) => registration.HasValue ? new Saved
            {
                cupId = Id,
                registrationTicks = registration.Value.Ticks,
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
                    if (new DateTime(record.fixtureTicks).Date > day.Date || !savedAi.TryAdd(record.matchId, record))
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
