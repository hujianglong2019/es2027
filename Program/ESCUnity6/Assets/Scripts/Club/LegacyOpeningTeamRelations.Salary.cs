using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Terms = ESportsClub.Club.LegacyOpeningContracts.Terms;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTeamRelations
    {
        private const int SalaryCooldown = 90;
        private const int SalaryCheckSeed = 29;
        private const float SalaryThreshold = 0.6f;
        private readonly Dictionary<int, SalaryConcern> salaryConcerns = new();
        private readonly List<SalaryChange> salaryChanges = new();

        [Serializable]
        internal sealed class SalaryConcern
        {
            public int memberId;
            public long complainedTicks, cooldownTicks, waitingTicks;
            public float demand;
            public bool pending, angry;

            internal bool Active => demand > 0;
            internal SalaryConcern Copy() => (SalaryConcern)MemberwiseClone();
            internal bool Waiting(DateTime day) => waitingTicks != 0 && (angry || waitingTicks > day.Ticks);
        }

        [Serializable]
        internal struct SalaryChange
        {
            public int memberId;
            public long contractTicks, dayTicks, salary;
        }

        internal DateTime CurrentConcernDate => through;

        internal IEnumerable<AppearanceDialogue> PlayerDialogues => AppearanceDialogues.Concat(SalaryDialogues).Concat(TeammateDialogues).Concat(MoodDialogues)
            .Concat(league.Training.PendingPotential.Select(member => new AppearanceDialogue(member, through,
                Concern.None, potential: league.Training.PotentialFor(member.Id))))
            .OrderByDescending(item => item.Day).ThenByDescending(item => item.Member.Id);

        private IEnumerable<AppearanceDialogue> SalaryDialogues => league.AllPlayerMembers
            .Where(member => salaryConcerns.TryGetValue(member.Id, out var salary) && salary.Active && salary.pending && !salary.angry)
            .Select(member => CreateSalaryDialogue(member, salaryConcerns[member.Id]));

        internal AppearanceDialogue? SalaryDialogueFor(int memberId)
        {
            var member = FindMember(memberId);
            if (member == null || !salaryConcerns.TryGetValue(memberId, out var salary) || !salary.Active || salary.angry)
                return null;
            return CreateSalaryDialogue(member, salary);
        }

        internal (bool Active, bool Angry, bool Waiting, int Days) SalaryConcernOn(int memberId)
        {
            if (!salaryConcerns.TryGetValue(memberId, out var salary) || !salary.Active)
                return default;
            bool waiting = salary.Waiting(through);
            long deadline = waiting ? salary.waitingTicks : new DateTime(salary.complainedTicks).AddDays(ConcernDuration).Ticks;
            return (true, salary.angry, waiting, Math.Max(0, (new DateTime(deadline) - through).Days));
        }

        private static AppearanceDialogue CreateSalaryDialogue(Member member, SalaryConcern salary) =>
            new(member, new DateTime(salary.complainedTicks), Concern.Salary, (long)salary.demand, reopened: !salary.pending);

        internal bool TryAnswerSalary(AppearanceDialogue dialogue, int option)
        {
            if (option < 0 || option > 2 || dialogue.Kind != Concern.Salary || dialogue.Member == null ||
                dialogue.Transition != null || SalaryDialogueFor(dialogue.Member.Id) is not { } current ||
                current.Member != dialogue.Member || current.Day != dialogue.Day || current.Salary != dialogue.Salary ||
                current.Reopened != dialogue.Reopened)
                return false;

            var member = current.Member;
            var salary = salaryConcerns[member.Id];
            if (option == 0)
            {
                var contract = league.ContractAt(member, through);
                if (through < contract.StartDate.Date || through > contract.EndDate.Date)
                    return false;
                salaryChanges.Add(new SalaryChange
                {
                    memberId = member.Id, contractTicks = contract.StartDate.Date.Ticks,
                    dayTicks = through.Ticks, salary = (long)salary.demand
                });
                ClearSalary(salary);
                if (!HasUnsettledConcern(member.Id))
                {
                    PlayerState player = Player(member.Id);
                    int days = HasWaitingEmotion(member.Id) ? 15 : 30;
                    long expiry = through.AddDays(days).Ticks;
                    player.moodUntilTicks = player.emotion == EmotionState.Excited ? Math.Max(expiry, player.moodUntilTicks) : expiry;
                    player.emotion = EmotionState.Excited;
                }
            }
            else if (option == 1 && salary.waitingTicks == 0)
                salary.waitingTicks = through.AddDays(ConcernDuration).Ticks;
            salary.pending = false;
            return true;
        }

        internal Terms ApplySalary(int memberId, DateTime day, Terms contract)
        {
            for (int index = salaryChanges.Count - 1; index >= 0; index--)
            {
                var change = salaryChanges[index];
                if (change.memberId == memberId && change.contractTicks == contract.StartDate.Date.Ticks &&
                    change.dayTicks <= day.Date.Ticks)
                    return contract.WithSalary(change.salary);
            }
            return contract;
        }

        private void UpdateSalaryConcerns(IReadOnlyDictionary<int, Member> owned)
        {
            if (league.GameType != LegacyOpeningConfig.Game.MOBA)
                return;
            foreach (int departed in salaryConcerns.Keys.Where(id => !owned.ContainsKey(id)).ToArray())
                salaryConcerns.Remove(departed);
            foreach (var salary in salaryConcerns.Values)
            {
                if (!salary.Active || salary.angry)
                    continue;
                long due = salary.waitingTicks != 0 ? salary.waitingTicks :
                    new DateTime(salary.complainedTicks).AddDays(ConcernDuration).Ticks;
                if (due <= through.Ticks)
                {
                    AddMoodTransition(salary.memberId, Concern.Salary,
                        salary.waitingTicks != 0 ? MoodChange.BrokenPromise : MoodChange.Ignored);
                    salary.angry = true;
                    salary.pending = false;
                    salary.waitingTicks = 0;
                }
            }
            foreach (var member in owned.Values)
            {
                salaryConcerns.TryGetValue(member.Id, out var salary);
                if (salary is { Active: true } || (salary != null && through <= new DateTime(salary.cooldownTicks).AddDays(SalaryCooldown)) ||
                    through.Day != 1 + new Random(unchecked(member.Id + through.Month + SalaryCheckSeed)).Next() %
                        DateTime.DaysInMonth(through.Year, through.Month))
                    continue;
                Terms contract = league.ContractAt(member, through);
                if (through < contract.StartDate.Date || through > contract.EndDate.Date)
                    continue;
                long demand = league.MinimumExpectedPlayerSalary(member, through);
                if (demand == 0 || contract.MonthlySalary > demand * SalaryThreshold)
                    continue;
                salaryConcerns[member.Id] = new SalaryConcern
                {
                    memberId = member.Id, demand = demand, pending = true,
                    complainedTicks = through.Ticks, cooldownTicks = through.Ticks
                };
            }
        }

        private void ClearSalary(SalaryConcern salary)
        {
            AddMoodTransition(salary.memberId, Concern.Salary, MoodChange.Relieved);
            salary.cooldownTicks = through.Ticks;
            salary.demand = 0;
            if (players.TryGetValue(salary.memberId, out var player) && player.concern == Concern.None)
                player.successfulMediations = 0;
            salary.waitingTicks = 0;
            salary.pending = salary.angry = false;
        }

        // UITeamRelation lists events in creation order. AdvanceThrough checks pay first on a tie.
        internal bool LineupPrecedesSalary(int memberId) =>
            salaryConcerns.TryGetValue(memberId, out var salary) && salary.Active &&
            players.TryGetValue(memberId, out var other) && (other.concern is Concern.Appearance or Concern.Teammate) &&
            (other.concern == Concern.Teammate ? other.teammate.startedTicks : other.appearanceComplaintTicks) < salary.complainedTicks;

        // EMStaffManager looks up the first still-waiting event at completion, not at booking.
        private SalaryConcern FirstWaitingSalary(int memberId)
        {
            if (!salaryConcerns.TryGetValue(memberId, out var salary) || !salary.Active || !salary.Waiting(through))
                return null;
            return LineupPrecedesSalary(memberId) && LegacyWaiting(players[memberId]) ? null : salary;
        }

        private bool HasUnsettledConcern(int id) =>
            (players.TryGetValue(id, out var eventState) && eventState.concern != Concern.None && !LegacyWaiting(eventState)) ||
            (salaryConcerns.TryGetValue(id, out var salary) && salary.Active && (salary.angry || !salary.Waiting(through)));

        private void RestoreSalary(Saved saved, HashSet<int> owned, DateTime day)
        {
            foreach (var salary in saved.salaryConcerns ?? Array.Empty<SalaryConcern>())
            {
                if (salary == null || !owned.Contains(salary.memberId) ||
                    !float.IsFinite(salary.demand) || salary.demand < 0 || !ValidExpiry(salary.waitingTicks) ||
                    (!salary.Active && (salary.pending || salary.angry || salary.waitingTicks != 0)) ||
                    SavedDay(salary.complainedTicks, through) > SavedDay(salary.cooldownTicks, through) ||
                    !salaryConcerns.TryAdd(salary.memberId, salary.Copy()))
                    throw new InvalidDataException("Invalid player salary concern in checkpoint.");
            }
            long previousDay = 0;
            foreach (var change in saved.salaryChanges ?? Array.Empty<SalaryChange>())
            {
                if (change.memberId <= 0 || change.salary <= 0 || change.dayTicks < previousDay ||
                    SavedDay(change.contractTicks, day) > SavedDay(change.dayTicks, day))
                    throw new InvalidDataException("Invalid agreed salary change in checkpoint.");
                salaryChanges.Add(change);
                previousDay = change.dayTicks;
            }
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        internal long MinimumExpectedPlayerSalary(LeagueMember member, DateTime day)
        {
            int fans = member.Draft.Fans;
            ApplyCurrentSalaryValuationFans(member, day, ref fans);
            return config.Contracts.MinimumExpectedSalary(member.Draft, fans);
        }

        partial void ApplyCurrentSalaryValuationFans(LeagueMember member, DateTime day, ref int fans);
    }
}
