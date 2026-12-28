using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Fixture = ESportsClub.Club.LegacyRegularSchedule.Fixture;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningLeagueResultMail
    {
        [Serializable]
        internal struct SeasonEntry
        {
            public int season, played, wins;
            public long dayTicks;
            public Rank[] standings;
            public Placement[] promoted, relegated;
            public Honor killLeader, assistLeader;
            public Honor[] bestFive;
            public bool read;
        }

        [Serializable]
        internal struct Placement
        {
            public int teamId, rank;
        }

        [Serializable]
        internal struct Honor
        {
            public int memberId, played, kills, deaths, assists;
            public string name, nickname, figure, customFigure;
            internal float Kda => (kills + 0.3f * assists) / Math.Max(1, deaths);
        }

        internal sealed class Season
        {
            internal SeasonEntry Data { get; private set; }
            internal int CompetitionId => Data.season % 1000;
            internal (int Season, int Round) Id => (Data.season, -1);
            internal DateTime Day => new(Data.dayTicks);

            internal Season(SeasonEntry entry) => Data = entry;

            internal bool MarkRead()
            {
                var entry = Data;
                if (entry.read)
                    return false;
                entry.read = true;
                Data = entry;
                return true;
            }
        }

        private readonly Dictionary<int, Season> seasons = new();

        internal IEnumerable<Season> VisibleSeasons(DateTime day) => seasons.Values.Where(item =>
            item.Day <= day.Date && item.Day >= day.Date.AddDays(-30)).OrderByDescending(item => item.Day);

        private void ProcessSeasonMail(DateTime day)
        {
            foreach (var expired in seasons.Values.Where(item => item.Day < day.AddDays(-30)).ToArray())
                seasons.Remove(expired.Data.season);
            if (league.Settings.IsEmailEnabled(Email.LeagueSeasonResult) && !seasons.Values.Any(item => item.Day == day) &&
                league.CreateLeagueSeasonMail(day) is { } entry)
                seasons.TryAdd(entry.season, new Season(entry));
        }

        private void RestoreSeasonMail(Saved saved)
        {
            foreach (var item in saved.seasons ?? Array.Empty<SeasonEntry>())
            {
                if (item.dayTicks < league.OpeningDate.Ticks || item.dayTicks > saved.throughTicks ||
                    item.dayTicks % TimeSpan.TicksPerDay != 0 || item.standings == null || item.promoted == null || item.relegated == null)
                    throw new InvalidDataException("Invalid league season mail.");
                var actual = league.CreateLeagueSeasonMail(new DateTime(item.dayTicks));
                if (!actual.HasValue || actual.Value.season != item.season || actual.Value.played != item.played ||
                    actual.Value.wins != item.wins || !actual.Value.standings.SequenceEqual(item.standings) ||
                    !actual.Value.promoted.SequenceEqual(item.promoted) || !actual.Value.relegated.SequenceEqual(item.relegated) ||
                    item.bestFive is { Length: > 0 } &&
                    (item.killLeader.played == 0 || item.assistLeader.played == 0 || item.bestFive.Length != 5 ||
                        item.bestFive.Any(honor => honor.played <= 0 || honor.memberId <= 0)) ||
                    !seasons.TryAdd(item.season, new Season(item)))
                    throw new InvalidDataException("League season mail does not match the saved results.");
            }
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        internal LegacyOpeningLeagueResultMail.SeasonEntry? CreateLeagueSeasonMail(DateTime delivery)
        {
            var day = delivery.AddDays(-1).Date;
            var schedule = GetActiveRegularFixtures(day);
            if (schedule.Count == 0 || day <= schedule[^1].Date.Date)
                return null;

            int seasonId = schedule[0].SeasonId, leagueId = seasonId % 1000;
            var (end, promoted, relegated, playerPlayoff) = GetLeagueMailPostseason(day, leagueId);
            if (end != day || promoted.Count == 0 && relegated.Count == 0)
                return null;
            var table = CalculateStandings(schedule, day);
            if (table.SettledMatches != schedule.Count)
                return null;

            var player = table.Rows.Single(item => item.IsPlayer);
            var result = new LegacyOpeningLeagueResultMail.SeasonEntry
            {
                season = seasonId,
                dayTicks = delivery.Date.Ticks,
                standings = table.Rows.Select(item => new LegacyOpeningLeagueResultMail.Rank(item)).ToArray(),
                promoted = Placements(promoted, movingUp: true),
                relegated = Placements(relegated, movingUp: false),
                played = player.Played,
                wins = player.Wins
            };
            if (playerPlayoff != null && playerPlayoff.CompetitionId == leagueId &&
                matchResults.TryGetValue(playerPlayoff, out var decided))
            {
                result.played++;
                if (decided.WinnerTeamId == PlayerTeam.Id)
                    result.wins++;
            }

            CalculateSeasonHonors(schedule, ref result);
            return result;

            LegacyOpeningLeagueResultMail.Placement[] Placements(IReadOnlyList<PromotionExchange> exchanges, bool movingUp) =>
                exchanges.Select(exchange =>
                {
                    int club = movingUp ? exchange.LowerClubId : exchange.UpperClubId;
                    var row = table.Rows.Single(item => item.TeamId == ResolveFixtureClub(club).Id);
                    return new LegacyOpeningLeagueResultMail.Placement { teamId = row.TeamId, rank = row.Rank };
                }).ToArray();
        }

        private (DateTime End, IReadOnlyList<PromotionExchange> Promoted, IReadOnlyList<PromotionExchange> Relegated, PlayerFixture Player)
            GetLeagueMailPostseason(DateTime day, int leagueId)
        {
            int lowest = config.LeagueId, middle = GetMiddleRoster().Config.LeagueId, top = GetTopRoster().Config.LeagueId;
            if (day < NextSeasonStartDate && !StartsInHigherLeague)
            {
                var lowerEnd = PromotionPlayoffDate(GetPromotionLeague()).Date;
                return (lowerEnd, day == lowerEnd ? GetPromotionExchanges(day.AddDays(1)) : Array.Empty<PromotionExchange>(),
                    Array.Empty<PromotionExchange>(), GetPromotionPlayoff());
            }

            var exchanges = day < NextSeasonStartDate ? GetHigherOpeningPlayoffs(day) : GetLeagueMailExchanges(day);
            if (exchanges == null)
                return (default, Array.Empty<PromotionExchange>(), Array.Empty<PromotionExchange>(), null);
            DateTime close = exchanges.Where(pair => pair.Key == leagueId || pair.Value.LowerLeagueId == leagueId)
                .Max(pair => pair.Value.Playoff.Date.Date);
            var playerPlayoff = GetDomesticPlayerPlayoff(exchanges);
            if (day != close || playerPlayoff != null && !matchResults.ContainsKey(playerPlayoff))
                return (close, Array.Empty<PromotionExchange>(), Array.Empty<PromotionExchange>(), null);
            var promoted = leagueId == top ? Array.Empty<PromotionExchange>() :
                GetCompletedPromotionExchanges(exchanges, leagueId == lowest ? middle : top, day);
            var relegated = leagueId == lowest ? Array.Empty<PromotionExchange>() :
                GetCompletedPromotionExchanges(exchanges, leagueId, day);
            return (close, promoted, relegated, playerPlayoff);
        }

        private Dictionary<int, SeasonExchange> GetLeagueMailExchanges(DateTime day) => (day.Year, day.Month <= 6) switch
        {
            (2017, _) => GetWinterExchanges(),
            (2018, true) => GetSpring2018PlayoffDate(day).HasValue ? spring2018Exchanges : null,
            (2018, false) => GetSummer2018PlayoffDate(day).HasValue ? summer2018Exchanges : null,
            (2019, true) => GetSpring2019Exchanges(day),
            (2019, false) => GetSummer2019Exchanges(day),
            (2020, true) => GetSpring2020Exchanges(day),
            (2020, false) => GetSummer2020Exchanges(day),
            (2021, true) => GetSpring2021Exchanges(day),
            (2021, false) => GetSummer2021Exchanges(day),
            (2022, true) => GetSpring2022Exchanges(day),
            (2022, false) => GetSummer2022Exchanges(day),
            (2023, true) => GetSpring2023Exchanges(day),
            (2023, false) => GetSummer2023Exchanges(day),
            _ => CareerSeasonExchanges(ResolveCareerSeason(day), day)
        };

        private void CalculateSeasonHonors(IReadOnlyList<Fixture> schedule, ref LegacyOpeningLeagueResultMail.SeasonEntry result)
        {
            int seasonId = schedule[0].SeasonId;
            var playerResults = matchResults.Values.Where(item =>
                item.Fixture.RegularFixture is { } fixture && fixture.SeasonId == seasonId)
                .OrderBy(item => item.Fixture.Date).ToArray();
            if (playerResults.Any(item => GetMobaGames(item.Fixture).Any(game => game.Statistics == null)))
                return;
            var participants = schedule.SelectMany(fixture => new[] { fixture.ScheduledClub1Id, fixture.ScheduledClub2Id })
                .Distinct().Select(ResolveFixtureClub).SelectMany(team => team.Members)
                .Concat(AllPlayerMembers).GroupBy(member => member.Id).ToDictionary(group => group.Key, group => group.Last());
            var stats = new Dictionary<int, LegacyOpeningLeagueResultMail.Honor>();

            foreach (var fixture in schedule)
            {
                if (GetAiResult(fixture) is { } ai)
                {
                    foreach (var player in ai.Team1Players.Concat(ai.Team2Players))
                        Add(player.MemberId, player.Kills, player.Deaths, player.Assists);
                }
                else
                {
                    var player = playerResults.Single(item => item.Fixture.RegularFixture is { } scheduled && scheduled.Equals(fixture));
                    foreach (var game in GetMobaGames(player.Fixture))
                        foreach (var line in game.Statistics.Player.Concat(game.Statistics.Opponent))
                            Add(line.MemberId, line.Kills, line.Deaths, line.Assists, line.Nickname);
                }
            }

            if (stats.Count < 5)
                return;
            result.killLeader = stats.Values.OrderByDescending(item => item.kills).First();
            var assistRank = stats.Values.OrderByDescending(item => item.assists).ToArray();
            result.assistLeader = assistRank[0];
            result.bestFive = assistRank.OrderByDescending(item => item.Kda).Take(5).ToArray();

            void Add(int id, int kills, int deaths, int assists, string nickname = "")
            {
                if (!stats.TryGetValue(id, out var total))
                {
                    total.memberId = id;
                    if (participants.TryGetValue(id, out var member))
                    {
                        var identity = member.Draft.PlayerIdentity;
                        total.name = identity.Name;
                        total.nickname = string.IsNullOrWhiteSpace(identity.Nickname) ? identity.Name : identity.Nickname;
                        total.figure = identity.Figure;
                        total.customFigure = identity.CustomFigure;
                    }
                    else
                    {
                        total.name = nickname;
                        total.nickname = nickname;
                    }
                }
                total.played++;
                total.kills += kills;
                total.deaths += deaths;
                total.assists += assists;
                stats[id] = total;
            }
        }
    }
}
