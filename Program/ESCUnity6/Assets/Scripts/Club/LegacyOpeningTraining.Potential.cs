using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTraining
    {
        internal enum PotentialStage { Dormant, Offered, Active, Success, Expired, Closed }
        internal enum PotentialChoice { Challenge, Fixed, Decline, Acknowledge }

        [Serializable]
        internal struct PotentialEntry
        {
            public PotentialStage stage;
            public int level, goal, count, ceiling;
            public long startTicks;
            public bool hasGame;
        }

        private readonly Dictionary<int, PotentialEntry> potentials = new();

        internal PotentialEntry PotentialFor(int id) => potentials.GetValueOrDefault(id);
        internal IEnumerable<Member> PendingPotential => league.AllPlayerMembers.Where(item =>
            PotentialFor(item.Id).stage is PotentialStage.Offered or PotentialStage.Success or PotentialStage.Expired);

        internal static int FixedGain(Member member)
        {
            var goals = member.Draft.Growth.PotentialGoals;
            // CfgGlobalParam.memberFixedPotentialAdd is 0.33 of the remaining gap to the LAST ceiling.
            return goals.Count == 0 ? 0 : (int)(Math.Max(0, goals[^1].Target - member.Draft.Potential) * .33f);
        }

        internal bool ReplyPotential(int id, PotentialEntry shown, PotentialChoice choice, DateTime day)
        {
            var member = league.AllPlayerMembers.FirstOrDefault(item => item.Id == id);
            if (member == null || !potentials.TryGetValue(id, out var state) ||
                state.stage != shown.stage || state.level != shown.level || state.goal != shown.goal ||
                day.Date < through)
                return false;
            int before = member.Draft.Potential;
            switch (state.stage, choice)
            {
                case (PotentialStage.Offered, PotentialChoice.Challenge):
                    state.stage = PotentialStage.Active;
                    state.startTicks = day.Date.Ticks;
                    break;
                case (PotentialStage.Offered, PotentialChoice.Fixed):
                    state.ceiling = before + FixedGain(member);
                    state.stage = PotentialStage.Closed;
                    break;
                case (PotentialStage.Offered, PotentialChoice.Decline):
                case (PotentialStage.Expired, PotentialChoice.Acknowledge):
                    state.stage = PotentialStage.Closed;
                    break;
                case (PotentialStage.Success, PotentialChoice.Acknowledge):
                    state.ceiling = Math.Max(before, member.Draft.Growth.PotentialGoals[state.level].Target);
                    state.level++;
                    state.stage = PotentialStage.Dormant;
                    break;
                default:
                    return false;
            }
            if (state.stage is PotentialStage.Closed or PotentialStage.Dormant)
            {
                state.goal = state.count = 0;
                state.startTicks = 0;
                state.hasGame = false;
            }
            if (state.ceiling > before)
                league.ReplaceOwnedMember(member, member.WithDraft(member.Draft.WithPotential(state.ceiling)));
            potentials[id] = state;
            return true;
        }

        internal (string Type, int[] Fields) PotentialRule(int claim) => league.GetPotentialRule(claim);

        internal static DateTime Deadline(DateTime start, int days)
        {
            // June/December also defer the clock through the following transfer month.
            DateTime clock = start.Month switch
            {
                1 or 7 => new DateTime(start.Year, start.Month, 1).AddMonths(1),
                6 or 12 => new DateTime(start.Year, start.Month, 1).AddMonths(2),
                _ => start.Date
            };
            return clock.AddDays(days);
        }

        internal DateTime? PotentialDeadline(PotentialEntry state)
        {
            if (state.startTicks == 0)
                return null;
            var (type, fields) = PotentialRule(state.goal);
            return type.EndsWith("InDays", StringComparison.Ordinal) ?
                Deadline(new DateTime(state.startTicks), fields[1]) : null;
        }

        private void AdvancePotential(Member member, DateTime day)
        {
            var state = PotentialFor(member.Id);
            if (state.stage == PotentialStage.Dormant)
            {
                var draft = member.Draft;
                var goals = draft.Growth.PotentialGoals;
                if (state.level >= goals.Count || draft.GetOverallAbility() < draft.Potential ||
                    goals[state.level].ClaimId is not > 0)
                    return;
                state.stage = PotentialStage.Offered;
                state.goal = goals[state.level].ClaimId.Value;
            }
            else if (state.stage == PotentialStage.Active)
            {
                var (type, fields) = PotentialRule(state.goal);
                // EMCompetitionMatch creates claimParam[0] only at the first appearance, even on a loss.
                // The deadline itself never moves. A reserve's first late appearance expires the challenge.
                if (state.hasGame && PotentialDeadline(state) is { } due && day > due)
                    state.stage = PotentialStage.Expired;
                else if (type switch
                {
                    "LeagueRank" or "CoachAbility" => league.ContractMarket.ClaimAchieved(member, state.goal, day),
                    "ToGetCupRank" => state.count > 0,
                    "ToGetCupRankTimes" => state.count >= fields[3],
                    "ToGetLeagueKDARank" => league.MeetsPotentialRating(member.Id, day, fields[0], fields[1]),
                    "ToGetKills" or "ToGetKillsInDays" or "ToGetWinMatchTimes" or
                        "ToGetWinMatchTimesInDays" or "ToGetMatchTimesInDays" => state.count >= fields[0],
                    _ => false
                })
                    state.stage = PotentialStage.Success;
            }
            else
                return;
            potentials[member.Id] = state;
        }

        private void RecordPotentialGame(int id, int kills, bool won)
        {
            if (!potentials.TryGetValue(id, out var state) || state.stage != PotentialStage.Active)
                return;
            state.hasGame = true;
            state.count += PotentialRule(state.goal).Type switch
            {
                "ToGetKills" or "ToGetKillsInDays" => kills,
                "ToGetWinMatchTimes" or "ToGetWinMatchTimesInDays" when won => 1,
                "ToGetMatchTimesInDays" => 1,
                _ => 0
            };
            potentials[id] = state;
        }

        internal void RecordPotentialCup(int cupId, int level, int rank, DateTime delivery)
        {
            foreach (var member in league.PlayerTeam.Members)
            {
                if (!potentials.TryGetValue(member.Id, out var state) || state.stage != PotentialStage.Active ||
                    delivery.Date.Ticks <= state.startTicks)
                    continue;
                var (type, fields) = PotentialRule(state.goal);
                if (type is not ("ToGetCupRank" or "ToGetCupRankTimes") || rank > fields[2] ||
                    (fields[1] == 0 ? level < fields[0] : fields[1] != cupId))
                    continue;
                state.count++;
                potentials[member.Id] = state;
            }
        }

        private Member RestorePotential(Member member, PotentialEntry entry, DateTime day)
        {
            var goals = member.Draft.Growth.PotentialGoals;
            bool hasGoal = entry.stage is PotentialStage.Offered or PotentialStage.Active or
                PotentialStage.Success or PotentialStage.Expired;
            bool started = hasGoal && entry.stage != PotentialStage.Offered;
            if (!Enum.IsDefined(typeof(PotentialStage), entry.stage) || entry.level < 0 || entry.level > goals.Count ||
                (!started && entry.hasGame) ||
                (entry.ceiling > member.Draft.Potential && entry.stage != PotentialStage.Closed &&
                    (entry.level == 0 || entry.ceiling != goals[entry.level - 1].Target)) ||
                entry.count < 0 || entry.ceiling < 0 || (entry.level > 0 && entry.ceiling < goals[entry.level - 1].Target) ||
                (entry.ceiling > 0 && (goals.Count == 0 || entry.ceiling < member.Draft.Potential ||
                    entry.ceiling > Math.Max(member.Draft.Potential, goals[^1].Target))) ||
                (hasGoal ? entry.level >= goals.Count || entry.goal <= 0 || goals[entry.level].ClaimId != entry.goal : entry.goal != 0) ||
                (started ? entry.startTicks < league.OpeningDate.Ticks || entry.startTicks > day.Ticks ||
                    entry.startTicks % TimeSpan.TicksPerDay != 0 : entry.startTicks != 0 || entry.count != 0))
                throw new InvalidDataException("Invalid player potential challenge.");
            if (entry.stage != PotentialStage.Dormant || entry.level != 0)
                potentials.Add(member.Id, entry);
            return entry.ceiling == 0 ? member : member.WithDraft(member.Draft.WithPotential(entry.ceiling));
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        internal (string Type, int[] Fields) GetPotentialRule(int claim)
        {
            var (type, fields) = config.ContractMarketRules.Claim(claim);
            return (type, Array.ConvertAll(fields, value => int.Parse(value, CultureInfo.InvariantCulture)));
        }

        internal bool MeetsPotentialRating(int id, DateTime day, int minimumLevel, int rank)
        {
            if (LeagueOptions.Single(item => item.Id == GetEnrolledLeagueId(day)).Level < minimumLevel)
                return false;
            var fixtures = GetActiveRegularFixtures(day);
            if (fixtures.Count == 0)
                return false;
            int season = fixtures[0].SeasonId;
            var totals = new Dictionary<int, (int Points, int Deaths)>();
            void Add(int memberId, int kills, int deaths, int assists)
            {
                var sum = totals.GetValueOrDefault(memberId);
                totals[memberId] = (sum.Points + kills + assists, sum.Deaths + deaths);
            }

            foreach (var fixture in fixtures.Where(f => f.Date.Date <= day.Date))
            {
                if (GameType == LegacyOpeningConfig.Game.FPS)
                {
                    if (fpsAiKda.TryGetValue(fixture, out var squad))
                        foreach (var line in squad)
                            Add(line.MemberId, line.Kills, line.Deaths, line.Assists);
                }
                else if (GetAiResult(fixture) is { } result)
                    foreach (var line in result.Team1Players.Concat(result.Team2Players))
                        Add(line.MemberId, line.Kills, line.Deaths, line.Assists);
            }
            foreach (var game in GetMatchArchive(day))
            {
                if (game.Match.RegularFixture is not { } regular || regular.SeasonId != season)
                    continue;
                if (game.Moba?.Statistics is { } moba)
                    foreach (var line in moba.Player.Concat(moba.Opponent))
                        Add(line.MemberId, line.Kills, line.Deaths, line.Assists);
                if (game.Fps?.Statistics is { } fps)
                    foreach (var line in fps.Players)
                        Add(line.MemberId, line.Kills, line.Deaths, line.Assists);
            }
            // EMSeason.TeamMemberStatsType.rating differs from the season awards' KDA.
            return totals.GetValueOrDefault(id).Points > 0 &&
                totals.OrderByDescending(row => row.Value.Points / (float)(row.Value.Deaths + 1))
                    .Take(rank).Any(row => row.Key == id);
        }
    }
}
