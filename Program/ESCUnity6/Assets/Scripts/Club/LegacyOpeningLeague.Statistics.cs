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
        internal Dictionary<int, SeasonPlayer> RegularPlayerTotals(IReadOnlyList<Match> fixtures, DateTime day, out int missing,
            TransferDivision division = null)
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
                if (fixture.Date.Date > day.Date) continue;
                if (division?.DivisionResults != null)
                {
                    if (!division.DivisionResults.TryGetValue(fixture.MatchId, out var game)) continue;
                    if (game.Team1Players.Count == 0 || game.Team2Players.Count == 0)
                    {
                        missing++;
                        continue;
                    }
                    int home = division.RegisteredClub(fixture.ScheduledClub1Id).Id;
                    int away = division.RegisteredClub(fixture.ScheduledClub2Id).Id;
                    foreach (var line in game.Team1Players)
                        Add(line.MemberId, home, fixture.Date, line.Kills, line.Deaths, line.Assists);
                    foreach (var line in game.Team2Players)
                        Add(line.MemberId, away, fixture.Date, line.Kills, line.Deaths, line.Assists);
                    continue;
                }
                if (!IsAiFixture(fixture)) continue;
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
            if (division?.DivisionResults != null) return totals;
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

        internal sealed class TablePlayoff
        {
            internal bool Relegation;
            internal DateTime Date;
            internal string UpperDivision, LowerDivision;
            internal int UpperRank, LowerRank, DirectUpRank, DirectDownRank;
            internal LeagueTeam Upper, Lower;
            internal PlayerFixture PlayerMatch;
            internal bool? PlayerWon;
            internal LegacyOpeningAiMatchResult Result;
        }

        // UICompetitionSchedule shows the available phases even before teams qualify.
        // Each tie belongs to the upper league. Browsing must never simulate the tie.
        internal TablePlayoff[] GetTablePlayoffs(LegacyOpeningStandings table, int leagueId, DateTime lastRound,
            PlayerFixture due)
        {
            var middle = GetMiddleRoster().Config;
            var stages = new List<TablePlayoff>(2);
            if (leagueId == config.LeagueId)
                AddStage(config, middle);
            else
            {
                var top = GetTopRoster().Config;
                if (leagueId == middle.LeagueId)
                {
                    AddStage(middle, top);
                    AddStage(config, middle);
                }
                else if (leagueId == top.LeagueId)
                    AddStage(middle, top);
            }
            return stages.ToArray();

            void AddStage(LegacyOpeningConfig lower, LegacyOpeningConfig upper)
            {
                if (lower.PromotionPlayoffRanks.Count == 0 || upper.RelegationPlayoffRanks.Count == 0)
                    return;
                var schedule = GetDomesticFixturesOn(upper.LeagueId, lastRound);
                if (schedule.Count == 0)
                    return;
                var last = schedule[^1];
                var tie = new TablePlayoff
                {
                    Date = last.Date.AddDays(upper.RelegationRoundGaps.Single()),
                    Relegation = leagueId == upper.LeagueId,
                    UpperDivision = upper.LeagueDisplayName, LowerDivision = lower.LeagueDisplayName,
                    UpperRank = upper.RelegationPlayoffRanks.Single(), LowerRank = lower.PromotionPlayoffRanks.Single(),
                    DirectUpRank = lower.DirectPromotionRanks.Single(), DirectDownRank = upper.DirectRelegationRanks.Single()
                };
                stages.Add(tie);
                if (table.ThroughDate < lastRound || table.ThroughDate < last.Date.Date ||
                    table.SettledMatches != table.DueMatches)
                    return;

                var day = table.ThroughDate;
                var player = due is { IsPromotionPlayoff: true } && due.Date == tie.Date &&
                    due.IsRelegationPlayoff == tie.Relegation ? due : null;
                if (lastRound < NextSeasonStartDate && !StartsInHigherLeague)
                {
                    // The opening bottom division stores its companion's ranking and playoff separately.
                    if (lower.LeagueId != config.LeagueId)
                    {
                        tie.Upper = topLeague?.Ranking?[tie.UpperRank - 1];
                        tie.Lower = promotionLeague?.Ranking?[tie.LowerRank - 1];
                        if (tie.Date.Date <= day) tie.Result = topPromotionAiPlayoffResult;
                        return;
                    }
                    player ??= promotionPlayoffFixture;
                    tie.Upper = promotionLeague.Ranking?[tie.UpperRank - 1];
                    var lowerTable = leagueId == lower.LeagueId ? table : GetStandings(day);
                    tie.Lower = GetMatchTeam(lowerTable.Rows[tie.LowerRank - 1].TeamId);
                    tie.Result = promotionAiPlayoffResult;
                }
                else
                {
                    // Both game types use the same split calendars. Read the stored pairing, not the
                    // promotion exchange calculation, which would resolve an unplayed AI match.
                    var exchanges = lastRound < NextSeasonStartDate ? higherOpeningPlayoffs :
                        lastRound >= FirstCareerSeasonStartDate ? ResolveCareerSeason(lastRound)?.Exchanges :
                        GetFpsSeasonPhase(lastRound)?.Playoffs(day);
                    if (exchanges != null && exchanges.TryGetValue(upper.LeagueId, out var entry) &&
                        entry.Playoff.SeasonId == last.SeasonId)
                    {
                        player ??= entry.PlayerMatch;
                        tie.Upper = ResolveFixtureClub(entry.Playoff.ScheduledClub1Id);
                        tie.Lower = ResolveFixtureClub(entry.Playoff.ScheduledClub2Id);
                        tie.Result = entry.AiResult;
                    }
                }
                if (player != null)
                {
                    tie.PlayerMatch = player;
                    if (player.Date.Date <= day && OpeningPromotionWinner(player) is int winner)
                        tie.PlayerWon = winner == PlayerTeam.Id;
                    tie.Upper = GetMatchTeam(tie.Relegation ? player.Team1Id : player.Team2Id);
                    tie.Lower = GetMatchTeam(tie.Relegation ? player.Team2Id : player.Team1Id);
                }
                if (tie.Date.Date > day)
                    tie.Result = null;
            }
        }

        internal SeasonPlayer[][] GetSeasonLeaders(LegacyOpeningStandings table, out int missing, TransferDivision division = null)
        {
            var totals = RegularPlayerTotals(division?.Fixtures ?? GetActiveRegularFixtures(table.ThroughDate),
                table.ThroughDate, out missing, division);
            var rosters = division?.Teams.ToDictionary(team => team.Id);
            foreach (var team in table.Rows.Select(entry => rosters == null ? GetMatchTeam(entry.TeamId) : rosters[entry.TeamId]))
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
