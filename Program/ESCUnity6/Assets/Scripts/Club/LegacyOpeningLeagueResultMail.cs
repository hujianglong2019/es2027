using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningLeagueResultMail
    {
        [Serializable]
        internal struct Rank
        {
            public int teamId, wins, losses, draws;
            internal int Points => wins * 3 + draws;

            internal Rank(LegacyOpeningStandings.Entry entry) =>
                (teamId, wins, losses, draws) = (entry.TeamId, entry.Wins, entry.Losses, entry.Draws);
        }

        [Serializable]
        internal struct Score
        {
            public int team1, team2, blue, red;
            public int commentary;
            public long matchTicks;
            internal DateTime Date => new(matchTicks);

            internal Score(int team1, int team2, int blue, int red, DateTime date,
                LegacyOpeningAiMatchResult.WinType? commentary = null) =>
                (this.team1, this.team2, this.blue, this.red, matchTicks, this.commentary) =
                    (team1, team2, blue, red, date.Ticks, commentary.HasValue ? (int)commentary.Value + 1 : 0);
        }

        internal sealed class Round
        {
            internal int SeasonId { get; }
            internal int RoundIndex { get; }
            internal int CompetitionId => SeasonId % 1000;
            internal (int Season, int Round) Id => (SeasonId, RoundIndex);
            internal DateTime Day { get; }
            internal IReadOnlyList<Rank> Standings { get; }
            internal IReadOnlyList<Score> Scores { get; }
            internal bool IsRead { get; private set; }

            internal Round(int season, int index, DateTime day, Rank[] standings, Score[] scores, bool read = false)
            {
                (SeasonId, RoundIndex, Day, IsRead) = (season, index, day.Date, read);
                Standings = Array.AsReadOnly(standings);
                Scores = Array.AsReadOnly(scores);
            }

            internal bool MarkRead()
            {
                bool changed = !IsRead;
                IsRead = true;
                return changed;
            }

            internal RoundEntry Capture() => new()
            {
                season = SeasonId, round = RoundIndex, dayTicks = Day.Ticks,
                standings = Standings.ToArray(), scores = Scores.ToArray(), read = IsRead
            };
        }

        [Serializable]
        internal sealed class Saved
        {
            public long throughTicks;
            public RoundEntry[] rounds;
            public SeasonEntry[] seasons;
            public TeamSeasonEntry[] teamSeasons;
        }

        [Serializable]
        internal struct RoundEntry
        {
            public int season, round;
            public long dayTicks;
            public Rank[] standings;
            public Score[] scores;
            public bool read;
        }

        private readonly LegacyOpeningLeague league;
        private readonly Dictionary<(int, int), Round> rounds = new();
        private DateTime through;

        internal LegacyOpeningLeagueResultMail(LegacyOpeningLeague league) =>
            (this.league, through) = (league, league.OpeningDate);

        internal IEnumerable<Round> Visible(DateTime day) => rounds.Values.Where(item =>
            item.Day <= day.Date && item.Day >= day.Date.AddDays(-30)).OrderByDescending(item => item.Day);

        internal int UnreadCount => Visible(through).Count(item => !item.IsRead) +
            VisibleSeasons(through).Count(item => !item.Data.read) + VisibleTeamSeasons(through).Count(item => !item.Data.read);

        internal void ProcessDay(DateTime day)
        {
            if (day.Date < through)
                return;
            bool newDay = day.Date > through;
            through = day.Date;
            foreach (var expired in rounds.Values.Where(item => item.Day < through.AddDays(-30)).ToArray())
                rounds.Remove(expired.Id);
            if (through <= league.OpeningDate)
                return;
            if (league.GameType == LegacyOpeningConfig.Game.MOBA && league.Settings.IsEmailEnabled(Email.LeagueRoundResult) && league.CreateLeagueRoundMail(through) is { } round)
                rounds.TryAdd(round.Id, round);
            if (league.GameType == LegacyOpeningConfig.Game.MOBA)
                ProcessSeasonMail(through);
            if (league.CreateTeamSeasonMail(through) is not { } teamSeason)
                return;
            // OnSeaondEndTeam applies the champion's promotion before sending optional mail.
            // Reopening a saved day or changing the inbox filter must never roll it again.
            if (newDay && teamSeason.rank == 1 && teamSeason.promoted)
                league.TeamRelations.ApplyPromotionMood(teamSeason.season, through);
            if (league.Settings.IsEmailEnabled(Email.LeagueSeasonResultTeam))
                teamSeasons.TryAdd(teamSeason.season, new TeamSeason(teamSeason));
        }

        internal Saved Capture() => new()
        {
            throughTicks = through.Ticks,
            rounds = Visible(through).Select(round => round.Capture()).ToArray(),
            seasons = VisibleSeasons(through).Select(season => season.Data).ToArray(),
            teamSeasons = teamSeasons.Values.Select(season => season.Data).ToArray()
        };

        internal void Restore(Saved saved, DateTime day)
        {
            through = day.Date;
            if (saved == null || saved.throughTicks == 0 && (saved.rounds?.Length ?? 0) == 0 &&
                (saved.seasons?.Length ?? 0) == 0 && (saved.teamSeasons?.Length ?? 0) == 0)
                return;
            if (saved.throughTicks < league.OpeningDate.Ticks || saved.throughTicks > day.Date.Ticks ||
                saved.throughTicks % TimeSpan.TicksPerDay != 0)
                throw new InvalidDataException("Invalid league-result mailbox date.");
            foreach (var entry in saved.rounds ?? Array.Empty<RoundEntry>())
            {
                if (entry.dayTicks < league.OpeningDate.Ticks || entry.dayTicks > saved.throughTicks ||
                    entry.dayTicks % TimeSpan.TicksPerDay != 0 || entry.standings == null || entry.scores == null)
                    throw new InvalidDataException("Invalid league round mail.");
                DateTime delivered = new(entry.dayTicks);
                var original = league.CreateLeagueRoundMail(delivered);
                var participants = original?.Standings.Select(item => item.teamId).ToHashSet();
                if (original == null || original.Id != (entry.season, entry.round) ||
                    !original.Scores.SequenceEqual(entry.scores) || entry.standings.Length != participants.Count ||
                    entry.standings.Select(item => item.teamId).Distinct().Count() != participants.Count ||
                    entry.standings.Any(item => !participants.Contains(item.teamId) || item.wins < 0 || item.losses < 0 || item.draws < 0) ||
                    !rounds.TryAdd(original.Id, new Round(entry.season, entry.round, delivered, entry.standings, entry.scores, entry.read)))
                    throw new InvalidDataException("League round mail does not match the saved results.");
            }
            RestoreSeasonMail(saved);
            RestoreTeamSeasonMail(saved);
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningLeagueResultMail leagueResultMail;
        internal LegacyOpeningLeagueResultMail LeagueResultMail => leagueResultMail ??= new LegacyOpeningLeagueResultMail(this);
        internal void AdvanceLeagueResultMail(DateTime day) => LeagueResultMail.ProcessDay(day);

        internal LegacyOpeningLeagueResultMail.Round CreateLeagueRoundMail(DateTime day)
        {
            var lastDay = day.AddDays(-1).Date;
            var schedule = GetActiveRegularFixtures(lastDay);
            var fixtures = schedule.Where(fixture => fixture.Date.Date == lastDay).ToArray();
            if (fixtures.Length == 0)
                return null;

            var scores = new LegacyOpeningLeagueResultMail.Score[fixtures.Length];
            for (int index = 0; index < fixtures.Length; index++)
            {
                var fixture = fixtures[index];
                if (IsAiFixture(fixture))
                {
                    var state = GetAiResult(fixture);
                    if (state == null)
                        return null;
                    int wins = fixture.MatchType / 2 + 1;
                    scores[index] = new LegacyOpeningLeagueResultMail.Score(ResolveFixtureClub(fixture.ScheduledClub1Id).Id,
                        ResolveFixtureClub(fixture.ScheduledClub2Id).Id, state.WinnerSide == 0 ? wins : state.LosingWins,
                        state.WinnerSide == 1 ? wins : state.LosingWins, fixture.Date, state.Team1WinType);
                }
                else
                {
                    var match = matchResults.Values.FirstOrDefault(item =>
                        item.Fixture.RegularFixture is { } played && played.Equals(fixture));
                    if (match == null)
                        return null;
                    var (blue, red) = GetMobaSeriesScore(match.Fixture);
                    scores[index] = new LegacyOpeningLeagueResultMail.Score(match.Fixture.Team1Id, match.Fixture.Team2Id,
                        blue, red, fixture.Date);
                }
            }
            var table = CalculateStandings(schedule, day.Date);
            return new LegacyOpeningLeagueResultMail.Round(fixtures[0].SeasonId, fixtures[0].RoundIndex, day,
                table.Rows.Select(item => new LegacyOpeningLeagueResultMail.Rank(item)).ToArray(), scores);
        }
    }
}
