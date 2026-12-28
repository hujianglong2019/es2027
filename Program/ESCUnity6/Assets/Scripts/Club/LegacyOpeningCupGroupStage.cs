using System;
using System.Collections.Generic;
using System.Linq;
using Fixture = ESportsClub.Club.LegacyRegularSchedule.Fixture;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        internal sealed partial class OpeningCup
        {
            internal sealed class GroupStanding
            {
                internal readonly LeagueTeam Team;
                internal int Played { get; private set; }
                internal int Wins { get; private set; }
                internal int Losses => Played - Wins;
                internal float AverageRating { get; private set; }

                internal GroupStanding(LeagueTeam team) => Team = team;

                internal void Record(bool won, float rating)
                {
                    AverageRating = (AverageRating * Played + rating) / (Played + 1);
                    Played++;
                    if (won)
                        Wins++;
                }
            }

            private sealed class GroupStage
            {
                private readonly LeagueTeam[][] teams;
                private readonly Match[] matches;
                internal int TeamCount => teams.Sum(group => group.Length);
                internal IEnumerable<(LeagueTeam Team, int Group)> Draw =>
                    teams.SelectMany((members, index) => members.Select(team => (team, index)));
                internal IEnumerable<Match> Matches => matches;

                internal GroupStage(OpeningCup cup, IReadOnlyList<LeagueTeam> participants)
                {
                    var definition = cup.definition.GroupStage;
                    teams = new LeagueTeam[definition.Groups.Length][];
                    var fixtures = new List<Match>();
                    var dayCounts = new Dictionary<DateTime, int>();
                    int cursor = 0;
                    int seasonId = cup.SeasonId;
                    var start = cup.RoundDate(0);

                    for (int index = 0; index < definition.Groups.Length; index++)
                    {
                        var group = definition.Groups[index];
                        var members = participants.Skip(cursor).Take(group.Count).ToArray();
                        teams[index] = members;
                        cursor += members.Length;
                        foreach (var (round, first, second) in LegacyOpeningCupGroupDefinition.Pairings(members.Length))
                        {
                            int offset = group.Days[round];
                            var day = start.AddDays(offset);
                            dayCounts.TryGetValue(day, out int previous);
                            dayCounts[day] = previous + 1;
                            int id = checked(day.DayOfYear * 1000 + dayCounts[day]);
                            int dayIndex = Array.IndexOf(definition.GroupDates, offset);
                            var home = members[first];
                            var away = members[second];
                            var fixture = new Fixture(seasonId, id, dayIndex, first, second,
                                home.OriginalSlotClubId, away.OriginalSlotClubId, group.Format, day);
                            fixtures.Add(new Match(fixture, home, away, cup.league.PlayerTeam, cup.Id, index));
                        }
                    }

                    matches = fixtures.OrderBy(match => match.Fixture.MatchId).ToArray();
                }

                internal List<GroupStanding> Standings(LegacyOpeningLeague league, int group)
                {
                    var standings = teams[group].Select(team => new GroupStanding(team)).ToList();
                    var byId = standings.ToDictionary(row => row.Team.Id);
                    foreach (var match in matches.Where(match => match.GroupIndex == group))
                    {
                        if (match.Winner(league) is not { } winner)
                            continue;
                        byId[match.First.Id].Record(winner.Id == match.First.Id, match.RatingFor(league, match.First.Id));
                        byId[match.Second.Id].Record(winner.Id == match.Second.Id, match.RatingFor(league, match.Second.Id));
                    }

                    // GPS selects positions by match wins, then the running average of each match's sum of player ratings.
                    LegacyStarterDevelopmentRules.Catalog.SortOriginal(standings, (left, right) => left.Wins != right.Wins
                        ? right.Wins.CompareTo(left.Wins) : right.AverageRating.CompareTo(left.AverageRating));
                    return standings;
                }

                internal bool IsComplete(LegacyOpeningLeague league) => matches.All(match => match.Winner(league) != null);

                internal LeagueTeam[] SeedPlayoffs(OpeningCup cup)
                {
                    var rankings = Enumerable.Range(0, teams.Length).Select(index => Standings(cup.league, index)).ToArray();
                    return cup.definition.GroupStage.PlayoffSeeds.Select(seed => rankings[seed.Group][seed.Place].Team).ToArray();
                }
            }

            private GroupStage groupStage;
            internal int GroupCount => groupStage == null ? 0 : definition.GroupStage.Groups.Length;
            internal bool HasGroups => definition.GroupStage != null;
            internal IReadOnlyList<GroupStanding> GetGroupStandings(int group) =>
                groupStage == null ? Array.Empty<GroupStanding>() : groupStage.Standings(league, group);
        }
    }
}
