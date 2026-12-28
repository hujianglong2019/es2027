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
            public FinanceSettlement finance;
            public FollowerChange[] followers;
            public long followerSettlementTicks;

            internal DateTime Day => new DateTime(fixtureTicks).Date.AddDays(type == Email.MatchPreAnalyze ? -1 : 0);
            internal (Email Type, long Ticks, int Season, int Match) Key => (type, fixtureTicks, seasonId, matchId);
            internal bool Pending => !acknowledged;
        }

        [Serializable]
        internal sealed class FinanceSettlement
        {
            public int credit;
            public long revenue, bonus;
            public bool hasMobaBonuses;
            public PlayerBonus[] mobaBonuses;
            public bool hasFpsBonuses;
            public PlayerBonus[] fpsBonuses;

            internal long Net => revenue - bonus;
        }

        [Serializable]
        internal struct PlayerBonus
        {
            public int memberId;
            public string name;
            public long amount;
        }

        [Serializable]
        internal struct FollowerChange
        {
            public int memberId, baseAmount, audienceAmount, applied;
            public string name;

            internal int Quoted => baseAmount + audienceAmount;
        }

        private readonly LegacyOpeningLeague league;
        private readonly Dictionary<(Email Type, long Ticks, int Season, int Match), Notice> notices = new();
        private readonly Dictionary<int, List<(long Day, int Amount)>> followerHistory = new();

        internal LegacyOpeningMatchMail(LegacyOpeningLeague league) => this.league = league;

        internal int EarnedCredit { get; private set; }

        internal long FanDelta(int memberId, DateTime day) => followerHistory.TryGetValue(memberId, out var history)
            ? history.Where(change => change.Day <= day.Date.Ticks).Sum(change => (long)change.Amount)
            : 0;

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
            if (league.Settings.IsEmailEnabled(Email.MatchResult) && HasResult(fixture) &&
                !notices.ContainsKey((Email.MatchResult, fixture.Date.Ticks, fixture.SeasonId, fixture.MatchId)))
                Add(Email.MatchResult, fixture, league.MatchSettlement(fixture), league.MatchFollowerChanges(fixture));
        }

        private bool HasResult(Fixture fixture) => league.GameType == LegacyOpeningConfig.Game.FPS ?
            league.GetFpsMatchResult(fixture) != null : league.GetMobaResult(fixture) != null;

        private static bool HasAnalysis(Fixture fixture) => fixture.RegularFixture.HasValue || fixture.IsPromotionPlayoff;

        internal (int Blue, int Red) SeriesScore(Fixture fixture) => league.GameType == LegacyOpeningConfig.Game.FPS
            ? league.GetFpsSeriesScore(fixture)
            : league.GetMobaSeriesScore(fixture);

        private void Add(Email type, Fixture fixture, FinanceSettlement finance = null, FollowerChange[] followers = null)
        {
            var mail = new Notice
            {
                type = type, fixtureTicks = fixture.Date.Ticks, seasonId = fixture.SeasonId, matchId = fixture.MatchId, finance = finance, followers = followers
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

        internal bool TryAcknowledge(Notice notice) => notice != null && TryAcknowledgeOn(notice, notice.Day);

        internal bool TryAcknowledgeOn(Notice notice, DateTime day)
        {
            if (notice == null || !notice.Pending || day.Date < notice.Day ||
                !notices.TryGetValue(notice.Key, out var stored) || stored != notice)
                return false;

            FollowerChange[] applied = null;
            if (notice.followers is { Length: > 0 })
            {
                var roster = league.AllPlayerMembers.ToDictionary(member => member.Id);
                applied = (FollowerChange[])notice.followers.Clone();
                for (int index = 0; index < applied.Length; index++)
                {
                    ref var row = ref applied[index];
                    row.applied = row.Quoted;
                    if (roster.TryGetValue(row.memberId, out var member))
                    {
                        int current = league.Endorsements.Fans(member, day);
                        row.applied = Math.Clamp(row.applied, -current, int.MaxValue - current);
                    }
                }
            }

            SettleCash(notice);
            if (applied != null)
            {
                notice.followers = applied;
                notice.followerSettlementTicks = day.Date.Ticks;
                RecordFollowers(notice);
            }
            notice.read = notice.acknowledged = true;
            return true;
        }

        private void RecordFollowers(Notice notice)
        {
            foreach (var row in notice.followers ?? Array.Empty<FollowerChange>())
            {
                if (row.applied == 0)
                    continue;
                if (!followerHistory.TryGetValue(row.memberId, out var history))
                    followerHistory.Add(row.memberId, history = new List<(long, int)>());
                history.Add((notice.followerSettlementTicks, row.applied));
            }
        }

        private void SettleCash(Notice notice)
        {
            if (notice.finance == null)
                return;
            int credit = checked(EarnedCredit + notice.finance.credit);
            league.PostCash(notice.Day, LegacyOpeningFinanceLedger.Kind.MatchRevenue, notice.finance.Net, "比赛收入");
            EarnedCredit = credit;
        }

        internal string Title(Notice notice)
        {
            var fixture = FindFixture(notice);
            if (notice.type == Email.MatchPreAnalyze)
            {
                if (LegacyTitleGameSettings.English)
                    return fixture.IsRelegationPlayoff ? "Relegation Playoff Preview" :
                        fixture.IsPromotionPlayoff ? "Promotion Playoff Preview" : "Pre-match Analysis";
                return fixture.IsRelegationPlayoff ? "保级赛赛前分析" : fixture.IsPromotionPlayoff ? "晋级赛赛前分析" : "赛前分析";
            }
            var fps = league.GetFpsMatchResult(fixture);
            var score = SeriesScore(fixture);
            string opponent = fps?.Statistics?.SecondTeam.Name ?? fps?.Replay?.SecondTeam.Name ?? league.GetMatchTeam(fixture.Team2Id).Name;
            if (LegacyTitleGameSettings.English)
                return FormattableString.Invariant($"{score.Blue}-{score.Red} {(score.Blue > score.Red ? "win over" : "loss to")} {opponent}");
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
                        !HasResult(fixture)) || !ValidSettlement(notice, fixture) ||
                    !ValidFollowers(notice, fixture, checkpoint) || !notices.TryAdd(notice.Key, notice))
                    throw new InvalidDataException("Invalid saved match letter.");
                if (notice.acknowledged)
                {
                    SettleCash(notice);
                    RecordFollowers(notice);
                }
            }
        }

        private bool ValidFollowers(Notice notice, Fixture fixture, DateTime checkpoint)
        {
            if (notice.followers is not { Length: > 0 })
                return notice.followerSettlementTicks == 0;
            if (notice.type != Email.MatchResult || notice.finance == null ||
                (notice.acknowledged
                    ? notice.followerSettlementTicks < notice.Day.Ticks ||
                        notice.followerSettlementTicks > checkpoint.Date.Ticks ||
                        notice.followerSettlementTicks % TimeSpan.TicksPerDay != 0
                    : notice.followerSettlementTicks != 0))
                return false;

            var ranks = league.MatchFollowerRanks(fixture);
            var (blue, red) = SeriesScore(fixture);
            bool won = blue > red;
            foreach (var row in notice.followers)
            {
                long quote = (long)row.baseAmount + row.audienceAmount;
                if (!ranks.Remove(row.memberId) || row.name == null ||
                    (won ? row.baseAmount < 0 || quote is < 0 or > int.MaxValue : row.baseAmount > 0 || row.audienceAmount != 0) ||
                    (!notice.acknowledged ? row.applied != 0 : row.applied < Math.Min(0, quote) || row.applied > Math.Max(0, quote)))
                    return false;
            }
            return true;
        }

        private bool ValidSettlement(Notice notice, Fixture fixture)
        {
            // JsonUtility can restore an absent object from an older checkpoint as an empty object.
            if (notice.finance is { credit: 0, revenue: 0, bonus: 0, hasMobaBonuses: false, hasFpsBonuses: false } &&
                notice.finance.mobaBonuses is not { Length: > 0 } && notice.finance.fpsBonuses is not { Length: > 0 })
                notice.finance = null;
            if (notice.finance == null)
                return true;
            if (notice.type != Email.MatchResult)
                return false;
            var (blue, red) = SeriesScore(fixture);
            var bill = notice.finance;
            bool fps = bill.hasFpsBonuses || bill.fpsBonuses is { Length: > 0 };
            bool moba = bill.hasMobaBonuses || bill.mobaBonuses is { Length: > 0 };
            if (fps || moba)
            {
                var rows = fps ? bill.fpsBonuses : bill.mobaBonuses;
                if (fps == moba || fps != (league.GameType == LegacyOpeningConfig.Game.FPS) || blue <= red ||
                    (fps && !bill.hasFpsBonuses) || rows is not { Length: > 0 } || rows.Length > LegacyOpeningRecruitment.RosterLimit)
                    return false;
                // Validate the historical receipt against scorecards, not today's contracts or lineup.
                var participants = fps ? league.FpsFirstAppearances(fixture).Keys.ToHashSet() : league.MobaParticipants(fixture);
                long remaining = bill.bonus;
                foreach (var row in rows)
                {
                    if (!participants.Remove(row.memberId) || row.name == null || row.amount < 0 || row.amount > remaining)
                        return false;
                    remaining -= row.amount;
                }
                if (remaining != 0 || participants.Count != 0)
                    return false;
            }
            return notice.finance.credit == blue + red && notice.finance.revenue >= 0 &&
                notice.finance.bonus >= 0 && (blue > red || notice.finance.bonus == 0);
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningMatchMail matchMail;
        internal LegacyOpeningMatchMail MatchMail => matchMail ??= new LegacyOpeningMatchMail(this);

        internal long MatchRevenue(Fixture fixture, bool won)
        {
            // The released cup match constructors leave the season ID at its friendly default.
            int level = 0;
            if (!fixture.IsFriendly && !fixture.IsCup)
                level = (LeagueOptions.FirstOrDefault(option => option.Id == fixture.CompetitionId) ??
                    LeagueOptions.Single(option => option.Id == GetEnrolledLeagueId(fixture.Date))).Level;
            var revenue = config.MatchRevenues[level];
            return won ? revenue.Win : revenue.Loss;
        }

        internal HashSet<int> MobaParticipants(Fixture fixture) =>
            GetMobaGames(fixture).Where(game => game.Statistics != null)
                .SelectMany(game => game.Statistics.Player).Select(player => player.MemberId).ToHashSet();

        internal (long Before, long After) ProjectMobaSwap(Fixture fixture, LeagueMember outgoing, LeagueMember incoming)
        {
            // A lost game still counts. Swapping two starters only changes their lanes.
            var played = MobaParticipants(fixture);
            bool fromBench = !PlayerTeam.Members.Contains(incoming);
            long before = 0, after = 0;
            foreach (var member in AllPlayerMembers)
            {
                bool started = PlayerTeam.Members.Contains(member);
                bool alreadyPlayed = played.Contains(member.Id);
                long bonus = ContractAt(member, fixture.Date).MatchBonus;
                if (alreadyPlayed || started)
                    before += bonus;
                if (alreadyPlayed || member == incoming || (started && (!fromBench || member != outgoing)))
                    after += bonus;
            }
            return (before, after);
        }

        internal Dictionary<int, LegacyOpeningFpsMatchResult> FpsFirstAppearances(Fixture fixture)
        {
            var first = new Dictionary<int, LegacyOpeningFpsMatchResult>();
            foreach (var map in GetFpsGames(fixture))
            {
                // A score alone cannot establish who played. Do not substitute today's starters.
                var ids = map.Statistics?.Players.Where(player => player.Side == 0).Select(player => player.MemberId)
                    ?? map.Replay?.Input.First.Select(player => player.MemberId)
                    ?? map.UnsupportedRecording?.first.players.Select(player => player.id);
                if (ids != null)
                    foreach (int id in ids)
                        first.TryAdd(id, map);
            }
            return first;
        }

        internal IEnumerable<(LeagueMember Member, int FirstMap, bool Starts, long Bonus)> ProjectFpsBonuses(
            Fixture fixture, LeagueMember outgoing = null, LeagueMember substitute = null)
        {
            var played = FpsFirstAppearances(fixture);
            foreach (var member in AllPlayerMembers)
            {
                int firstMap = played.TryGetValue(member.Id, out var map) ? map.GameNumber : 0;
                bool starts = member == substitute || (PlayerTeam.Members.Contains(member) &&
                    (substitute == null || member != outgoing));
                yield return (member, firstMap, starts, ContractAt(member, fixture.Date).MatchBonus);
            }
        }

        internal LegacyOpeningMatchMail.FinanceSettlement MatchSettlement(Fixture fixture)
        {
            var fps = GetFpsMatchResult(fixture);
            var moba = fps == null ? GetMobaGames(fixture) : null;
            bool won = fps != null ? fps.WinnerTeamId == fixture.Team1Id : moba[^1].WinnerSide == 0;
            // CSGame and MobaCoreGame append five entries per game. SendMatchResult
            // charges each registered participant once, even if they finished on the bench.
            LegacyOpeningMatchMail.PlayerBonus[] rows = null;
            if (won)
            {
                var played = fps == null ? MobaParticipants(fixture) : FpsFirstAppearances(fixture).Keys.ToHashSet();
                rows = AllPlayerMembers.Where(member => played.Contains(member.Id))
                    .Select(member => new LegacyOpeningMatchMail.PlayerBonus
                    {
                        memberId = member.Id,
                        name = member.Draft.PlayerIdentity.Nickname ?? member.Draft.PlayerIdentity.Name ?? "",
                        amount = ContractAt(member, fixture.Date).MatchBonus
                    }).ToArray();
            }
            return new LegacyOpeningMatchMail.FinanceSettlement
            {
                credit = moba?.Count ?? GetFpsGames(fixture).Count,
                revenue = MatchRevenue(fixture, won),
                bonus = rows?.Sum(row => row.amount) ?? 0,
                hasMobaBonuses = fps == null && rows is { Length: > 0 },
                mobaBonuses = fps == null ? rows : null,
                hasFpsBonuses = fps != null && rows is { Length: > 0 },
                fpsBonuses = fps != null ? rows : null
            };
        }

        internal LeagueMember MatchMailKeyPlayer(PlayerFixture fixture, DateTime delivery)
        {
            var opponent = GetAiAgedTeam(GetMatchTeam(fixture.Team2Id), delivery);
            return SelectKeyPlayer(opponent.Id, delivery, opponent.Members).Player;
        }

        internal static (LeagueMember Player, bool ByValue) SelectKeyPlayer(int teamId, DateTime day,
            IEnumerable<LeagueMember> roster)
        {
            // CfgKeyPlayer types in ID order, seeded as in EMTeam.GetKeyPlayer.
            bool byValue = new Random(teamId + day.DayOfYear).Next(7) is 3 or 4;
            return (byValue ? roster.OrderByDescending(member => member.Contract.PlayerValue).First() :
                roster.OrderByDescending(member => member.Draft.GetOverallAbility()).First(), byValue);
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
