using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningLeagueResultMail
    {
        [Serializable]
        internal struct TeamSeasonEntry
        {
            public int season, rank, played, wins;
            public int[] podium;
            public long dayTicks, prize, claimedTicks;
            public bool promoted, relegated, read;
        }

        internal sealed class TeamSeason
        {
            internal TeamSeasonEntry Data { get; private set; }
            internal int CompetitionId => Data.season % 1000;
            internal (int Season, int Round) Id => (Data.season, -2);
            internal DateTime Day => new(Data.dayTicks);
            internal bool Pending => Data.claimedTicks == 0;

            internal TeamSeason(TeamSeasonEntry entry) => Data = entry;

            internal bool MarkRead()
            {
                if (Data.read)
                    return false;
                var entry = Data;
                entry.read = true;
                Data = entry;
                return true;
            }

            internal void Claim(DateTime day)
            {
                var entry = Data;
                entry.read = true;
                entry.claimedTicks = day.Date.Ticks;
                Data = entry;
            }
        }

        private readonly Dictionary<int, TeamSeason> teamSeasons = new();
        private const string SeasonPrizeTitle = "联赛奖金";

        internal IEnumerable<TeamSeason> VisibleTeamSeasons(DateTime day) => teamSeasons.Values.Where(item =>
            item.Day <= day.Date && (item.Pending || item.Day >= day.Date.AddDays(-30))).OrderByDescending(item => item.Day);

        internal bool HasPendingTeamSeason => teamSeasons.Values.Any(item => item.Pending);

        // A ledger credit has no season id. Don't link an ambiguous row to another season's sponsor.
        internal TeamSeason RecordedTeamPrize(LegacyOpeningFinanceLedger.Entry cash)
        {
            if (cash.kind != LegacyOpeningFinanceLedger.Kind.TournamentPrize || cash.title != SeasonPrizeTitle ||
                cash.amount <= 0)
                return null;
            TeamSeason match = null;
            foreach (var item in teamSeasons.Values)
            {
                if (item.Pending || item.Data.claimedTicks != cash.dateTicks || item.Data.prize != cash.amount)
                    continue;
                if (match != null)
                    return null;
                match = item;
            }
            return match;
        }

        // The playoff may belong to another division. Only 904 carries the regular season id of 903.
        internal TeamSeason TeamResultForBonus(LegacyOpeningLeagueSponsors.Entry payment, DateTime day) =>
            payment.kind == LegacyOpeningLeagueSponsors.Funding.Promotion
                ? VisibleTeamSeasons(day).FirstOrDefault(item => item.Data.season == payment.seasonId)
                : null;

        internal bool TryClaim(TeamSeason season, DateTime day)
        {
            if (season == null || !season.Pending || day.Date < season.Day || day.Date > through ||
                !teamSeasons.TryGetValue(season.Data.season, out var delivered) || season != delivered)
                return false;

            league.PostCash(day, LegacyOpeningFinanceLedger.Kind.TournamentPrize, season.Data.prize, SeasonPrizeTitle);
            season.Claim(day);
            return true;
        }

        private void RestoreTeamSeasonMail(Saved saved)
        {
            foreach (var item in saved.teamSeasons ?? Array.Empty<TeamSeasonEntry>())
            {
                if (item.dayTicks < league.OpeningDate.Ticks || item.dayTicks > saved.throughTicks ||
                    item.dayTicks % TimeSpan.TicksPerDay != 0 || item.podium == null ||
                    item.claimedTicks != 0 && (!item.read || item.claimedTicks < item.dayTicks ||
                        item.claimedTicks > saved.throughTicks || item.claimedTicks % TimeSpan.TicksPerDay != 0))
                    throw new InvalidDataException("Invalid team season mail receipt.");

                var actual = league.CreateTeamSeasonMail(new DateTime(item.dayTicks));
                if (!actual.HasValue || actual.Value.season != item.season || actual.Value.rank != item.rank ||
                    actual.Value.played != item.played || actual.Value.wins != item.wins || actual.Value.prize != item.prize ||
                    actual.Value.promoted != item.promoted || actual.Value.relegated != item.relegated ||
                    !actual.Value.podium.SequenceEqual(item.podium) || !teamSeasons.TryAdd(item.season, new TeamSeason(item)))
                    throw new InvalidDataException("Team season mail does not match the saved results.");

                if (item.claimedTicks != 0)
                    league.PostCash(new DateTime(item.claimedTicks), LegacyOpeningFinanceLedger.Kind.TournamentPrize,
                        item.prize, SeasonPrizeTitle);
            }
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        internal LegacyOpeningLeagueResultMail.TeamSeasonEntry? CreateTeamSeasonMail(DateTime delivery)
        {
            var close = delivery.Date.AddDays(-2);
            if (close < OpeningDate)
                return null;

            var schedule = GetActiveRegularFixtures(close);
            if (schedule.Count == 0 || close <= schedule[^1].Date.Date)
                return null;

            int seasonId = schedule[0].SeasonId, leagueId = seasonId % 1000;
            bool promoted, relegated, playoffWon = false;
            PlayerFixture playoff;
            if (GameType == LegacyOpeningConfig.Game.FPS)
            {
                var seasonEnd = close < NextSeasonStartDate ? FpsPostseasonClose : GetFpsPostseasonClose(leagueId, close);
                if (seasonEnd != close)
                    return null;
                var (next, playerPlayoff) = GetFpsPostseason(close, delivery);
                playoff = playerPlayoff;
                var result = GetFpsMatchResult(playoff);
                if (next == null || playoff != null && result == null)
                    return null;
                int level = LeagueOptions.Single(option => option.Id == leagueId).Level;
                int nextLevel = LeagueOptions.Single(option => option.Id == next.Value.LeagueId).Level;
                promoted = nextLevel > level;
                relegated = nextLevel < level;
                playoffWon = result?.WinnerTeamId == PlayerTeam.Id;
            }
            else
            {
                var (end, up, down, playerPlayoff) = GetLeagueMailPostseason(close, leagueId);
                if (end != close || up.Count == 0 && down.Count == 0)
                    return null;
                promoted = up.Any(exchange => ResolveFixtureClub(exchange.LowerClubId).Id == PlayerTeam.Id);
                relegated = down.Any(exchange => ResolveFixtureClub(exchange.UpperClubId).Id == PlayerTeam.Id);
                playoff = playerPlayoff;
                playoffWon = playoff != null && matchResults.TryGetValue(playoff, out var result) &&
                    result.WinnerTeamId == PlayerTeam.Id;
            }

            var standings = CalculateStandings(schedule, close);
            if (standings.SettledMatches != schedule.Count)
                return null;
            var player = standings.Rows.Single(item => item.IsPlayer);
            var competition = LeagueOptions.Single(option => option.Id == leagueId);
            bool includesPlayoff = playoff != null && playoff.CompetitionId == leagueId;
            return new LegacyOpeningLeagueResultMail.TeamSeasonEntry
            {
                season = seasonId, rank = player.Rank, played = player.Played + (includesPlayoff ? 1 : 0),
                wins = player.Wins + (includesPlayoff && playoffWon ? 1 : 0), dayTicks = delivery.Date.Ticks,
                prize = competition.RankPrize(player.Rank), promoted = promoted, relegated = relegated,
                podium = standings.Rows.Take(3).Select(item => item.TeamId).ToArray()
            };
        }
    }
}
