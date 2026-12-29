using System;
using System.Collections.Generic;
using System.Linq;
using Match = ESportsClub.Club.LegacyRegularSchedule.Fixture;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        internal sealed class SeasonPlayer
        {
            internal readonly int MemberId;
            internal int TeamId, Kills, Deaths, Assists;
            internal DateTime LastMatch;
            internal string Nickname;
            internal LeagueMember Member;
            // EMSeason.TeamMemberStatsData.rating is not the end-of-season awards' KDA.
            internal float Rating => (float)(Kills + Assists) / (Deaths + 1);

            internal SeasonPlayer(int id, int team) => (MemberId, TeamId) = (id, team);
        }

        // Only count settled, dated regular-season games. The opening roster can change
        // between rounds, so a missing participant must not be replaced by the new starter.
        internal Dictionary<int, SeasonPlayer> RegularPlayerTotals(IReadOnlyList<Match> fixtures, DateTime day, out int missing)
        {
            missing = 0;
            var totals = new Dictionary<int, SeasonPlayer>();
            if (fixtures.Count == 0)
                return totals;
            int season = fixtures[0].SeasonId;
            void Add(int id, int team, DateTime date, int kills, int deaths, int assists, string nickname = null)
            {
                if (!totals.TryGetValue(id, out var row))
                    totals[id] = row = new SeasonPlayer(id, team);
                row.Kills += kills;
                row.Assists += assists;
                row.Deaths += deaths;
                if (date >= row.LastMatch)
                    (row.TeamId, row.LastMatch, row.Nickname) = (team, date, nickname);
            }

            foreach (var fixture in fixtures)
            {
                if (fixture.Date.Date > day.Date || !IsAiFixture(fixture))
                    continue;
                int first = ResolveFixtureClub(fixture.ScheduledClub1Id).Id;
                int second = ResolveFixtureClub(fixture.ScheduledClub2Id).Id;
                if (GameType == LegacyOpeningConfig.Game.FPS)
                {
                    if (fpsAiKda.TryGetValue(fixture, out var squad))
                    {
                        for (int i = 0; i < squad.Length; i++)
                        {
                            var line = squad[i];
                            Add(line.MemberId, i < 5 ? first : second, fixture.Date, line.Kills, line.Deaths, line.Assists);
                        }
                    }
                    else if (fpsAiWinners.ContainsKey(fixture))
                        missing++;
                }
                else if (GetAiResult(fixture) is { } result)
                {
                    foreach (var line in result.Team1Players)
                        Add(line.MemberId, first, fixture.Date, line.Kills, line.Deaths, line.Assists);
                    foreach (var line in result.Team2Players)
                        Add(line.MemberId, second, fixture.Date, line.Kills, line.Deaths, line.Assists);
                }
            }
            foreach (var game in GetMatchArchive(day))
            {
                var match = game.Match;
                if (match.RegularFixture is not { } regular || regular.SeasonId != season)
                    continue;
                if (game.Moba?.Statistics is { } moba)
                {
                    foreach (var line in moba.Player)
                        Add(line.MemberId, match.Team1Id, match.Date, line.Kills, line.Deaths, line.Assists, line.Nickname);
                    foreach (var line in moba.Opponent)
                        Add(line.MemberId, match.Team2Id, match.Date, line.Kills, line.Deaths, line.Assists, line.Nickname);
                }
                else if (game.Fps?.Statistics is { } fps)
                {
                    foreach (var line in fps.Players)
                        Add(line.MemberId, line.Side == 0 ? match.Team1Id : match.Team2Id, match.Date,
                            line.Kills, line.Deaths, line.Assists, line.Nickname);
                }
                else
                    missing++;
            }
            return totals;
        }

        internal PlayerFixture GetTablePlayoff(LegacyOpeningStandings table, DateTime lastRound, PlayerFixture due)
        {
            if (table.ThroughDate < lastRound || table.DueMatches != table.SettledMatches)
                return null;
            DateTime end = new DateTime(lastRound.Year, lastRound.Month <= 6 ? 6 : 12, 1).AddMonths(1);
            if (due is { IsPromotionPlayoff: true } && due.Date > lastRound && due.Date < end)
                return due;
            // The calendar is authoritative for both promotion and relegation and uses
            // the actual season, even when viewing a previous split after reloading.
            for (var day = lastRound.AddDays(1); day < end && day <= table.ThroughDate; day = day.AddDays(1))
                if (GetLeagueOrFriendlyFixture(day) is { IsPromotionPlayoff: true } playoff)
                    return playoff;
            return null;
        }

        internal SeasonPlayer[][] GetSeasonLeaders(LegacyOpeningStandings table, out int missing)
        {
            var totals = RegularPlayerTotals(GetActiveRegularFixtures(table.ThroughDate), table.ThroughDate, out missing);
            foreach (var team in table.Rows.Select(entry => GetMatchTeam(entry.TeamId)))
            {
                foreach (var member in team.Members)
                {
                    if (!totals.TryGetValue(member.Id, out var row))
                    {
                        if (missing != 0)
                            continue;
                        totals[member.Id] = row = new SeasonPlayer(member.Id, team.Id);
                    }
                    row.Member = member;
                    var identity = member.Draft.PlayerIdentity;
                    if (string.IsNullOrWhiteSpace(row.Nickname))
                        row.Nickname = string.IsNullOrWhiteSpace(identity.Nickname) ? identity.Name : identity.Nickname;
                }
            }
            var all = totals.Values;
            return new[]
            {
                all.OrderByDescending(x => x.Rating).ToArray(), all.OrderByDescending(x => x.Kills).ToArray(),
                all.OrderByDescending(x => x.Assists).ToArray(), all.OrderByDescending(x => x.Deaths).ToArray()
            };
        }
    }
}
