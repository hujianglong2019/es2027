using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Fixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMatchMail
    {
        [Serializable]
        internal sealed class Notice
        {
            public Email type;
            public long fixtureTicks;
            public int seasonId, matchId;
            public bool read, acknowledged;

            internal DateTime Day => new DateTime(fixtureTicks).Date.AddDays(type == Email.MatchPreAnalyze ? -1 : 0);
            internal (Email Type, long Ticks, int Season, int Match) Key => (type, fixtureTicks, seasonId, matchId);
            internal bool Pending => !acknowledged;
        }

        private readonly LegacyOpeningLeague league;
        private readonly Dictionary<(Email Type, long Ticks, int Season, int Match), Notice> notices = new();

        internal LegacyOpeningMatchMail(LegacyOpeningLeague league) => this.league = league;

        internal int UnreadCount => notices.Values.Count(notice => !notice.read);
        internal bool HasPending => notices.Values.Any(notice => notice.Pending);

        internal IEnumerable<Notice> Visible(DateTime day) => notices.Values
            .Where(notice => notice.Day <= day.Date && (notice.Pending || notice.Day >= day.Date.AddDays(-30)))
            .OrderByDescending(notice => notice.Day).ThenByDescending(notice => notice.type);

        internal Fixture FindFixture(Notice notice) => league.FindScheduledPlayerFixture(
            new DateTime(notice.fixtureTicks), notice.seasonId, notice.matchId);

        internal void AdvanceThrough(DateTime day)
        {
            if (!league.Settings.IsEmailEnabled(Email.MatchPreAnalyze))
                return;
            // EMCompetition checks the following day before processing today's league games.
            foreach (var fixture in league.GetScheduledPlayerFixtures(day.Date.AddDays(1)))
                if (HasAnalysis(fixture))
                    Add(Email.MatchPreAnalyze, fixture);
        }

        internal void RecordResult(Fixture fixture)
        {
            if (league.Settings.IsEmailEnabled(Email.MatchResult) && HasResult(fixture))
                Add(Email.MatchResult, fixture);
        }

        private bool HasResult(Fixture fixture) => league.GameType == LegacyOpeningConfig.Game.FPS ?
            league.GetFpsMatchResult(fixture) != null : league.GetMobaResult(fixture) != null;

        private static bool HasAnalysis(Fixture fixture) => fixture.RegularFixture.HasValue || fixture.IsPromotionPlayoff;

        internal (int Blue, int Red) SeriesScore(Fixture fixture) => league.GetFpsMatchResult(fixture) is { } fps
            ? fps.WinnerTeamId == fixture.Team1Id ? (1, 0) : (0, 1)
            : league.GetMobaSeriesScore(fixture);

        private void Add(Email type, Fixture fixture)
        {
            var mail = new Notice
            {
                type = type, fixtureTicks = fixture.Date.Ticks, seasonId = fixture.SeasonId, matchId = fixture.MatchId
            };
            notices.TryAdd(mail.Key, mail);
        }

        internal bool MarkRead(Notice notice)
        {
            if (notice == null || notice.read || !notices.ContainsKey(notice.Key))
                return false;
            notice.read = true;
            return true;
        }

        internal bool TryAcknowledge(Notice notice)
        {
            if (notice == null || !notice.Pending || !notices.ContainsKey(notice.Key))
                return false;
            notice.read = notice.acknowledged = true;
            return true;
        }

        internal string Title(Notice notice)
        {
            var fixture = FindFixture(notice);
            if (notice.type == Email.MatchPreAnalyze)
                return fixture.IsRelegationPlayoff ? "保级赛赛前分析" : fixture.IsPromotionPlayoff ? "晋级赛赛前分析" : "赛前分析";
            var fps = league.GetFpsMatchResult(fixture);
            var score = SeriesScore(fixture);
            string opponent = fps?.Statistics?.SecondTeam.Name ?? fps?.Replay?.SecondTeam.Name ?? league.GetMatchTeam(fixture.Team2Id).Name;
            return FormattableString.Invariant(
                $"{score.Blue}-{score.Red} {(score.Blue > score.Red ? "战胜了" : "输给了")} {opponent} 战队");
        }

        internal Notice[] Capture() => notices.Values.OrderBy(notice => notice.fixtureTicks)
            .ThenBy(notice => notice.type).ToArray();

        internal void Restore(Notice[] saved, DateTime checkpoint)
        {
            foreach (var notice in saved ?? Array.Empty<Notice>())
            {
                if (notice == null || notice.type is not (Email.MatchPreAnalyze or Email.MatchResult) ||
                    notice.fixtureTicks < league.OpeningDate.Ticks || notice.fixtureTicks > checkpoint.Date.AddDays(2).Ticks ||
                    notice.Day > checkpoint.Date || notice.Day < league.OpeningDate || (notice.acknowledged && !notice.read) ||
                    FindFixture(notice) is not { } fixture ||
                    (notice.type == Email.MatchPreAnalyze ? !HasAnalysis(fixture) :
                        !HasResult(fixture)) || !notices.TryAdd(notice.Key, notice))
                    throw new InvalidDataException("Invalid saved match letter.");
            }
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningMatchMail matchMail;
        internal LegacyOpeningMatchMail MatchMail => matchMail ??= new LegacyOpeningMatchMail(this);

        internal LeagueMember MatchMailKeyPlayer(PlayerFixture fixture, DateTime delivery)
        {
            var opponent = GetAiAgedTeam(GetMatchTeam(fixture.Team2Id), delivery);
            // CfgKeyPlayer types in ID order. EMTeam.GetKeyPlayer selects via team ID and day of year.
            int rule = new Random(opponent.Id + delivery.DayOfYear).Next(7);
            return rule is 3 or 4 ? opponent.Members.OrderByDescending(member => member.Contract.PlayerValue).First() :
                opponent.Members.OrderByDescending(member => member.Draft.GetOverallAbility()).First();
        }

        internal (int Kills, int Deaths, int Assists) MatchMailSeasonKda(PlayerFixture fixture, int memberId, DateTime delivery)
        {
            // A playoff uses the opponent's current league table for the preview.
            int seasonId = fixture.SeasonId;
            if (fixture.IsPromotionPlayoff)
            {
                var opponent = GetMatchTeam(fixture.Team2Id);
                seasonId = aiMatchResults.Values.Where(result => result.Fixture.Date.Date <= delivery &&
                    (result.Fixture.ScheduledClub1Id == opponent.OriginalSlotClubId ||
                     result.Fixture.ScheduledClub2Id == opponent.OriginalSlotClubId))
                    .OrderByDescending(result => result.Fixture.Date).Select(result => result.Fixture.SeasonId).FirstOrDefault();
            }

            var regular = aiMatchResults.Values.Where(result => result.Fixture.SeasonId == seasonId &&
                result.Fixture.Date.Date <= delivery);
            var ai = regular.SelectMany(result => result.Team1Players.Concat(result.Team2Players))
                .Where(person => person.MemberId == memberId)
                .Select(person => (person.Kills, person.Deaths, person.Assists));
            var played = matchResults.Keys.Where(match => match.RegularFixture.HasValue &&
                match.SeasonId == seasonId && match.Date.Date <= delivery)
                .SelectMany(GetMobaGames).Where(result => result.Statistics != null)
                .SelectMany(result => result.Statistics.Opponent).Where(person => person.MemberId == memberId)
                .Select(person => (person.Kills, person.Deaths, person.Assists));
            var matches = ai.Concat(played).ToArray();
            return matches.Length == 0 ? default : (matches.Sum(person => person.Kills) / matches.Length,
                matches.Sum(person => person.Deaths) / matches.Length, matches.Sum(person => person.Assists) / matches.Length);
        }

        internal IEnumerable<PlayerFixture> MatchMailHistory(DateTime delivery) =>
            (GameType == LegacyOpeningConfig.Game.FPS ? fpsPlayerResults.Keys.AsEnumerable() : matchResults.Keys)
            .Where(match => match.RegularFixture.HasValue && match.Date.Date <= delivery)
            .OrderByDescending(match => match.Date);
    }
}
