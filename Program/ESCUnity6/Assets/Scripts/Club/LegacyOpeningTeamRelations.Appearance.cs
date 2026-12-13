using System;
using System.Collections.Generic;
using System.Linq;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTeamRelations
    {
        internal readonly struct AppearanceDialogue
        {
            internal readonly Member Member;
            internal readonly DateTime Day;
            internal readonly Concern Kind;
            internal readonly long Salary;
            internal readonly MoodTransition Transition;
            internal readonly int ClaimId, CupLevel;

            internal AppearanceDialogue(Member member, DateTime day, Concern kind = Concern.Appearance, long salary = 0,
                MoodTransition transition = null, int claimId = 0, int cupLevel = 0) =>
                (Member, Day, Kind, Salary, Transition, ClaimId, CupLevel) = (member, day, kind, salary, transition, claimId, cupLevel);
        }

        private const int AppearanceMinimumContractDays = 30;
        private const int AppearanceCooldown = 30;
        private const int ConcernDuration = 60;

        internal IEnumerable<AppearanceDialogue> AppearanceDialogues => league.GameType != LegacyOpeningConfig.Game.MOBA
            ? Enumerable.Empty<AppearanceDialogue>()
            : league.AllPlayerMembers.Where(member => players.TryGetValue(member.Id, out var state) &&
                    state.appearancePending && state.concern == Concern.Appearance)
                .Select(member => new AppearanceDialogue(member, new DateTime(players[member.Id].appearanceComplaintTicks)))
                .OrderByDescending(item => item.Day).ThenByDescending(item => item.Member.Id);

        internal bool TryAnswerAppearance(AppearanceDialogue dialogue, bool promise)
        {
            int id = dialogue.Member.Id;
            if (FindMember(id) == null || !players.TryGetValue(id, out var player) ||
                player.concern != Concern.Appearance || !player.appearancePending ||
                player.appearanceComplaintTicks != dialogue.Day.Ticks)
                return false;
            player.appearancePending = false;
            if (promise && player.waitingUntilTicks == 0)
            {
                player.appearancePromise = true;
                player.waitingUntilTicks = through.AddDays(ConcernDuration).Ticks;
            }
            return true;
        }

        private void UpdateAppearanceConcerns(IReadOnlyDictionary<int, Member> owned)
        {
            if (league.GameType != LegacyOpeningConfig.Game.MOBA ||
                (through.Day != 1 && !players.Any(item => owned.ContainsKey(item.Key) &&
                    item.Value is { concern: Concern.Appearance, appearancePromise: true, angry: false })))
                return;
            var lineups = league.GetLastMonthMobaLineups(through);
            // A legacy result without the deciding lineup cannot prove the promised appearance rate.
            if (lineups == null || lineups.Length == 0)
                return;
            foreach (var member in owned.Values)
            {
                var terms = league.ContractAt(member, through);
                float expected = terms.IsStarting ? ActivityRules.Value.StarterAppearance : ActivityRules.Value.ReserveAppearance;
                float actual = (float)lineups.Count(card => card.Player.Any(player => player.MemberId == member.Id)) / lineups.Length;
                players.TryGetValue(member.Id, out var state);
                if (state is { concern: Concern.Appearance, appearancePromise: true, angry: false } && actual >= expected)
                {
                    ClearConcern(member.Id, state);
                    continue;
                }
                if (through.Day != 1 || through < terms.StartDate.AddDays(AppearanceMinimumContractDays) ||
                    through > terms.EndDate || actual >= expected || state is { concern: not Concern.None } ||
                    (salaryConcerns.TryGetValue(member.Id, out var salary) && salary.angry) ||
                    (state != null && state.appearanceComplaintTicks != 0 &&
                        through <= new DateTime(state.appearanceComplaintTicks).AddDays(AppearanceCooldown)))
                    continue;
                var player = Player(member.Id);
                player.concern = Concern.Appearance;
                player.discontentUntilTicks = through.AddDays(ConcernDuration).Ticks;
                player.appearanceComplaintTicks = through.Ticks;
                player.appearancePending = true;
            }
        }

        private void ClearConcern(int memberId, PlayerState player)
        {
            AddMoodTransition(memberId, player.concern, MoodChange.Relieved);
            if (player.concern == Concern.Teammate)
            {
                player.teammate.resolvedTicks = through.Ticks;
                player.teammate.pending = false;
            }
            player.concern = Concern.None;
            player.waitingUntilTicks = player.discontentUntilTicks = 0;
            player.salaryDemand = 0;
            if (!salaryConcerns.TryGetValue(memberId, out var salary) || !salary.Active)
                player.successfulMediations = 0;
            player.angry = player.appearancePromise = player.appearancePending = false;
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        internal LegacyOpeningMobaResult.Scorecard[] GetLastMonthMobaLineups(DateTime day)
        {
            var current = new DateTime(day.Year, day.Month, 1);
            var previous = current.AddMonths(-1);
            var lineups = matchResults.Values.Where(result => result.Fixture.Date >= previous && result.Fixture.Date < current)
                .Select(result => result.Statistics).ToArray();
            return lineups.Any(card => card == null) ? null : lineups;
        }
    }
}
