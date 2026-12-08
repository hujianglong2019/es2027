using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Configuration;
using ESportsClub.Simulation;
using UnityEngine;
using XLua;
using Fixture = ESportsClub.Club.LegacyRegularSchedule.Fixture;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        internal static readonly string[] CupRoundNames = { "资格赛", "半决赛", "决赛" };
        private OpeningCup openingCup;

        internal OpeningCup Cup => openingCup ??= new OpeningCup(this);
        internal OpeningCup.Saved CaptureOpeningCup(DateTime day) => openingCup?.Capture(day);
        internal void AdvanceOpeningCupThrough(DateTime day)
        {
            if (openingCup == null)
                return;
            openingCup.AdvanceThrough(day.Date);
            var delivery = openingCup.LastDay.AddDays(1);
            if (day.Date >= delivery && openingCup.FinalRank() is int rank)
                QueueCupRewards(OpeningCup.Id, rank, delivery);
        }

        internal sealed class OpeningCup
        {
            internal const int Id = 501;

            internal sealed class Match
            {
                internal readonly Fixture Fixture;
                internal readonly LeagueTeam First, Second;
                internal readonly PlayerFixture Player;
                internal LegacyOpeningAiMatchResult AiResult;

                internal Match(Fixture fixture, LeagueTeam first, LeagueTeam second, LeagueTeam player)
                {
                    (Fixture, First, Second) = (fixture, first, second);
                    if (first.Id == player.Id || second.Id == player.Id)
                    {
                        int opponent = first.Id == player.Id ? second.Id : first.Id;
                        Player = new PlayerFixture(fixture.Date, player.Id, opponent, fixture.MatchType, Id,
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

                internal float WinnerRating(LegacyOpeningLeague league)
                {
                    static float Rating(int kills, int deaths, int assists) => (kills + assists) / (float)(deaths + 1);
                    if (Player != null)
                    {
                        var result = league.GetMobaResult(Player);
                        var players = result.WinnerSide == 0 ? result.Statistics?.Player : result.Statistics?.Opponent;
                        return players?.Sum(row => Rating(row.Kills, row.Deaths, row.Assists)) ?? 0;
                    }
                    var aiPlayers = AiResult.WinnerSide == 0 ? AiResult.Team1Players : AiResult.Team2Players;
                    return aiPlayers.Sum(row => Rating(row.Kills, row.Deaths, row.Assists));
                }
            }

            [Serializable]
            internal sealed class Saved
            {
                public long registrationTicks;
                public LegacyOpeningAiMatchResult.Saved[] opponents;
            }

            private readonly LegacyOpeningLeague league;
            private readonly DateTime[] rounds;
            private readonly int[] systems;
            private readonly string[] invitations;
            private readonly Match[][] bracket = new Match[3][];
            private readonly Dictionary<int, LeagueTeam> guests = new();
            private readonly Dictionary<int, LegacyOpeningAiMatchResult.Saved> savedAi = new();
            private DateTime? registration;

            internal string Name { get; }
            internal DateTime RegistrationOpen { get; }
            internal DateTime FirstDay => rounds[0].Date;
            internal DateTime LastDay => rounds[^1].Date;
            internal bool Entered => registration.HasValue;

            internal OpeningCup(LegacyOpeningLeague league)
            {
                this.league = league;
                const string resource = "Configuration/LegacyOpening/CfgOpeningCup.lua";
                using var lua = new LuaEnv();
                using var scope = LuaConfigLoader.LoadScope(lua, Resources.Load<TextAsset>(resource) ??
                    throw new InvalidDataException("The opening cup configuration is missing."));
                using var cups = LegacyOpeningConfig.Table(scope, "CfgCup", resource);
                using var cup = LegacyOpeningConfig.Table(cups, Id, "CfgCup");
                using var groups = LegacyOpeningConfig.Table(cup, "phase", "CfgCup[501]");
                using var phases = LegacyOpeningConfig.Table(scope, "CfgCupPhase", resource);
                using var qualifier = Phase(phases, groups, 1);
                using var finals = Phase(phases, groups, 2);
                Name = cup.Get<string>("nameCN");
                invitations = LegacyOpeningConfig.Strings(qualifier, "teams", "CfgCupPhase[4001]");
                systems = Systems(qualifier).Concat(Systems(finals)).ToArray();
                var offsets = LegacyOpeningConfig.Integers(qualifier, "roundDay", "CfgCupPhase[4001]");
                var finalOffsets = LegacyOpeningConfig.Integers(finals, "roundDay", "CfgCupPhase[4101]");
                if (groups.Length != 2 || invitations.Length != 7 || !systems.SequenceEqual(new[] { 1, 3, 3 }) ||
                    offsets.Length != 1 || finalOffsets.Length != 2 ||
                    LegacyOpeningConfig.Integer(qualifier, "teamCount", "CfgCupPhase[4001]") != 8 ||
                    LegacyOpeningConfig.Integer(qualifier, "promotionCount", "CfgCupPhase[4001]") != 4 ||
                    !LegacyOpeningConfig.Strings(finals, "teams", "CfgCupPhase[4101]").SequenceEqual(new[] { "APT-NO-4" }))
                    throw new InvalidDataException("The opening cup phases do not match the original knockout bracket.");
                var first = new DateTime(league.OpeningDate.Year, 1, 1, 11, 0, 0)
                    .AddDays(LegacyOpeningConfig.Integer(cup, "date", "CfgCup[501]"));
                var second = first.AddDays(offsets[^1] + 1);
                rounds = new[] { first.AddDays(offsets[0]), second.AddDays(finalOffsets[0]), second.AddDays(finalOffsets[1]) };
                RegistrationOpen = new DateTime(first.Year, first.Month, 1);
            }

            private static LuaTable Phase(LuaTable phases, LuaTable groups, int index)
            {
                using var group = LegacyOpeningConfig.Table(groups, index, "CfgCup[501].phase");
                return LegacyOpeningConfig.Table(phases, LegacyOpeningConfig.Integer(group, 1, "CfgCup[501].phase"), "CfgCupPhase");
            }

            private static IEnumerable<int> Systems(LuaTable phase) =>
                LegacyOpeningConfig.Strings(phase, "system", "CfgCupPhase").Select(value =>
                    int.Parse(value.Substring(2), System.Globalization.CultureInfo.InvariantCulture));

            internal bool CanRegister(DateTime day) => !Entered && day.Date >= RegistrationOpen && day.Date < FirstDay;

            internal bool Register(DateTime day)
            {
                if (!CanRegister(day) || rounds.Any(date => league.firstPlayerFixtureByDay.ContainsKey(date.Date)))
                    return false;
                var random = new LegacyMobaRandom(unchecked((league.gameSeed ^ Id) & int.MaxValue));
                var invitees = new List<LeagueTeam>();
                foreach (string invitation in invitations)
                {
                    var segments = invitation.Split('-');
                    if (segments.Length != 3 || segments[0] != "RAND" || segments[2] != "1")
                        throw new InvalidDataException("Unsupported opening cup invitation.");
                    var pool = GetDivision(segments[1]).Where(team => !invitees.Any(invited => invited.Id == team.Id)).ToArray();
                    if (pool.Length == 0)
                        throw new InvalidDataException($"No eligible opening cup opponents from {segments[1]}.");
                    invitees.Add(pool[random.Next() % pool.Length]);
                }
                invitees.Add(league.PlayerTeam);
                var qualifiers = Pair(0, invitees);
                foreach (var guest in invitees.Take(invitees.Count - 1))
                    guests.Add(guest.Id, guest);
                bracket[0] = qualifiers;
                registration = day.Date;
                return true;
            }

            private IEnumerable<LeagueTeam> GetDivision(string entry)
            {
                string nation = entry.Substring(0, 2) switch
                {
                    "EU" => "GER",
                    "NA" => "USA",
                    "WC" => "AUS",
                    _ => throw new InvalidDataException($"Unsupported opening cup division '{entry}'.")
                };
                int level = int.Parse(entry.Substring(2), System.Globalization.CultureInfo.InvariantCulture);
                var config = LegacyOpeningConfig.LoadCupOpponentLeague(nation, level);
                var generator = new LegacyStarterRoster(config, league.gameSeed ^ config.LeagueId, league.unitySeed ^ config.LeagueId);
                var identities = generator.CreateLeagueClubIdentity();
                var rosters = generator.CreateAiRosters();
                for (int index = 0; index < config.ClubSlots.Count; index++)
                {
                    var slot = config.ClubSlots[index];
                    var members = rosters[index].Select((member, position) => new LeagueMember(
                        200000 + slot.ClubId * 100 + position, slot.ClubId, member.Member, member.Contract,
                        0, member.Member.Growth.Personality, member.Member.Growth.TeamClaims, NoRelations)).ToArray();
                    yield return new LeagueTeam(slot.ClubId, slot.ClubId, slot.ClubId, slot.Name, identities[index].Badge,
                        slot.Nation, identities[index].Region, members, new LegacyOpeningMobaTactics(
                            config.MobaTactics[slot.TeamTemplateId], members.Length, config.StarterRules.Development));
                }
            }

            private Match[] Pair(int round, IReadOnlyList<LeagueTeam> participants)
            {
                var date = rounds[round];
                var matches = new Match[participants.Count / 2];
                for (int i = 0; i < matches.Length; i++)
                {
                    var first = participants[i * 2];
                    var second = participants[i * 2 + 1];
                    int seasonId = checked(date.Year * 1000000 + Id);
                    int matchId = date.DayOfYear * 1000 + i + 1;
                    var fixture = new Fixture(seasonId, matchId, round, i * 2, i * 2 + 1,
                        first.OriginalSlotClubId, second.OriginalSlotClubId, systems[round], date);
                    matches[i] = new Match(fixture, first, second, league.PlayerTeam);
                }
                return matches;
            }

            internal void AdvanceThrough(DateTime day)
            {
                if (!Entered)
                    return;
                for (int round = 0; round < bracket.Length; round++)
                {
                    if (round > 0 && bracket[round] == null)
                    {
                        var previous = bracket[round - 1];
                        if (previous.Any(match => match.Winner(league) == null))
                            break;
                        // APT-NO-4 sorts the qualifying winners by the original summed player-rating tiebreak.
                        var ordered = round == 1 ? previous.OrderByDescending(match => match.WinnerRating(league)) : previous.AsEnumerable();
                        bracket[round] = Pair(round, ordered.Select(match => match.Winner(league)).ToArray());
                    }
                    if (rounds[round].Date > day.Date)
                        break;
                    foreach (var match in bracket[round])
                        if (match.Player == null && match.AiResult == null)
                            match.AiResult = savedAi.Remove(match.Fixture.MatchId, out var saved)
                                ? saved.Restore(match.Fixture) : league.SimulateAiMatch(match.Fixture, match.First, match.Second);
                }
            }

            internal PlayerFixture GetPlayerFixture(DateTime day) => Matches
                .FirstOrDefault(match => match.Player != null && match.Fixture.Date.Date == day.Date)?.Player;

            internal LeagueTeam GetOpponent(int teamId) => guests.TryGetValue(teamId, out var team) ? team : null;
            internal IEnumerable<Match> Matches => bracket.Where(round => round != null).SelectMany(round => round);

            internal int? FinalRank()
            {
                if (bracket[2]?[0] is not { } final || final.Winner(league) is not { } winner)
                    return null;
                if (final.Player != null)
                    return winner.Id == league.PlayerTeam.Id ? 1 : 2;
                return bracket[1].Any(match => match.Player != null) ? 3 : 8;
            }

            internal Saved Capture(DateTime day) => registration.HasValue ? new Saved
            {
                registrationTicks = registration.Value.Ticks,
                opponents = Matches.Where(match => match.Fixture.Date.Date <= day.Date && match.AiResult != null)
                    .Select(match => new LegacyOpeningAiMatchResult.Saved(match.AiResult)).ToArray()
            } : null;

            internal void Restore(Saved saved, DateTime day)
            {
                var entered = new DateTime(saved.registrationTicks);
                if (entered > day.Date || entered != entered.Date || !Register(entered))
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
