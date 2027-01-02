using System;
using System.Linq;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        internal const string SettlementLevelUpAction = "SettlementLevelUp";
        private const string AllocatePointsAction = "QualifierAllocatePoints";

        internal enum AllocationSource { None, Training, OpeningMatch, FriendlyMatch, AprilPreliminary, MayKnockout, Ladder, MayAcGame, MayStream, JuneIBox, JuneStream, Final, Exam, Quiz }

        [Serializable]
        internal struct AbilityAllocationProgress
        {
            public int[] invested;
            public AllocationSource pending;
            public bool opened;
        }

        internal bool HasPendingSettlementAllocation => current.abilityAllocation.pending != AllocationSource.None;
        internal bool ResumeLadderAfterAllocation => current.abilityAllocation.pending == AllocationSource.Ladder;

        private StoryNode SettlementAllocationNode(StoryNode continuation)
        {
            if (!HasPendingSettlementAllocation || IsTrainingStaminaNotice(current.node))
                return continuation;
            return new StoryNode
            {
                id = continuation.id,
                action = current.abilityAllocation.opened ? AllocatePointsAction : SettlementLevelUpAction,
                text = "等级上升了。",
                next = Array.Empty<string>()
            };
        }

        private static bool IsTrainingStaminaNotice(string node) =>
            node is "training:stamina" or "morning3:stamina" or "calendar:train:stamina";

        private bool OpenSettlementAllocation()
        {
            if (Node.action != SettlementLevelUpAction)
                return false;
            var next = current;
            next.abilityAllocation.opened = true;
            Commit(next, current.node);
            return true;
        }

        private static int PointsEarned(Checkpoint save)
        {
            int start = OriginalMemberLevel(save, 0);
            int level = LevelAfterExperience(start, AccumulatedExperience(save, 0));
            return HasImportedBaseline(save)
                ? save.imported.points + (level - ImportedPlayer(save, 0).level) * AbilityPointsPerLevel
                : (level - start) * AbilityPointsPerLevel;
        }

        private static int InvestedIn(int[] values, int index) => values is { Length: 5 } ? values[index] : 0;

        internal float CareerBattleAbility(int index) => CareerBattleAbilityFor(current, index);

        private static float StartingBattleAbility(Checkpoint save, int index) => HasImportedBaseline(save)
            ? ImportedPlayer(save, 0).abilities[index] : Original.roles[save.position].baseAbility[index];

        private static float CareerBattleAbilityFor(Checkpoint save, int index) => StartingBattleAbility(save, index) +
            InvestedIn(save.qualifier.allocatedAbility, index) + InvestedIn(save.abilityAllocation.invested, index) +
            OutingTotal(save, OutingEffect.BattleAbility, index);

        internal int AvailableAbilityPoints => PointsEarned(current) - (current.qualifier.allocatedAbility?.Sum() ?? 0) -
            (current.abilityAllocation.invested?.Sum() ?? 0);

        internal bool TryFinishQualifierAllocation(int[] increases)
        {
            if (Node.action != AllocatePointsAction || !ValidAbilityIncreases(increases, current.position) ||
                increases.Sum() > AvailableAbilityPoints || increases.Where((value, index) =>
                    value > Math.Max(0, 100 - (int)CareerBattleAbility(index))).Any())
                return false;

            var next = current;
            if (current.node == QualifierAllocation)
            {
                next.qualifier.allocatedAbility = (int[])increases.Clone();
                Commit(next, QualifierWin);
            }
            else
            {
                next.abilityAllocation.invested = increases.Select((value, index) =>
                    value + InvestedIn(current.abilityAllocation.invested, index)).ToArray();
                next.abilityAllocation.pending = AllocationSource.None;
                next.abilityAllocation.opened = false;
                Commit(next, current.node);
            }
            return true;
        }

        private static void OfferSettlementAllocation(ref Checkpoint next, AllocationSource source)
        {
            if (source != AllocationSource.None && EarnedLevelInSettlement(next, source))
                next.abilityAllocation.pending = source;
        }

        private static bool EarnedLevelInSettlement(Checkpoint save, AllocationSource source)
        {
            float earned = SettlementExperience(save, source);
            if (earned <= 0)
                return false;
            int start = OriginalMemberLevel(save, 0);
            float total = AccumulatedExperience(save, 0);
            return LevelAfterExperience(start, total) > LevelAfterExperience(start, total - earned);
        }

        private static float SettlementExperience(Checkpoint save, AllocationSource source)
        {
            switch (source)
            {
                case AllocationSource.Quiz when save.node == "calendar:evening:transition" &&
                    Quizzes(save) is { Length: > 0 } rounds && rounds[^1].day == save.calendar.dayOffset:
                    return rounds[^1].Experience;
                case AllocationSource.Exam when save.node == InterviewEnd:
                    return save.calendar.dayOffset switch
                    {
                        MayExamDay => MayExamExperience(save),
                        JuneExamDay => JuneExamExperience(save),
                        _ => 0
                    };
                case AllocationSource.Training:
                    if (save.node is "calendar:train:stamina" or "calendar:train:end03" && save.calendar.training.settled)
                        return CalendarTrainingPlan(save.calendar).exp * (HasEarlyTrainingAward(save, save.calendar.dayOffset, 0) ||
                            HasAprilTrainingAward(save, save.calendar.dayOffset, 0) ||
                            HasMayTrainingAward(save, save.calendar.dayOffset, 0) ? 1.8f : 1f);
                    return (save.node is "training:stamina" or "training:end03" && save.training.settled) ||
                        (save.node is "morning3:stamina" or "morning3:end03" && save.morningTraining.settled) ? Training.plan.exp : 0f;
                case AllocationSource.OpeningMatch when save.node is "morning3:transition" or "morning3:review:2":
                    return PracticeExperienceFor(Practice, save.practiceResult.Won, save.practice, 0,
                        id => OriginalMemberLevel(save, id));
                case AllocationSource.FriendlyMatch when save.node == FriendlyCloseNode &&
                    save.eveningPractice.receipts is { Length: > 0 } friendlies:
                    return ExperienceFor(save, friendlies[^1], 0);
                case AllocationSource.AprilPreliminary when save.node == AprilPrelimWin:
                    return QualifierExperience(save.april.preliminary, 0);
                case AllocationSource.MayKnockout when save.node == MayKnockoutWin:
                    return QualifierExperience(save.may.knockout, 0);
                case AllocationSource.MayAcGame when save.node == MayAcGameWin:
                    return QualifierExperience(save.may.acGame, 0);
                case AllocationSource.Final when save.node == FinalWin:
                    return QualifierExperience(save.may.june.lg, 0);
                case AllocationSource.JuneIBox when save.node == JuneIBoxWin:
                    return QualifierExperience(save.may.june.ibox, 0);
                case AllocationSource.JuneStream when save.node == JuneStreamReceipt && save.may.june.stream.trainingPaid:
                    return save.may.june.streamExperience;
                case AllocationSource.MayStream when save.node == MayStreamTrainingReceipt && save.may.stream.trainingPaid:
                    return MayStreamTrainingExperience;
                case AllocationSource.Ladder when save.node == "evening3:free" &&
                    save.ladder.attempt.hero == 0 && save.ladder.history is { Length: > 0 } played:
                    return LadderExperienceValue(save, played[^1], 0);
                default:
                    return 0f;
            }
        }

        private static bool ValidAbilityAllocation(Checkpoint save)
        {
            var allocation = save.abilityAllocation;
            var invested = allocation.invested;
            if ((invested?.Length ?? 0) != 0 && !ValidAbilityIncreases(invested, save.position))
                return false;
            int[] older = save.qualifier.allocatedAbility;
            if (Enumerable.Range(0, 5).Any(index => InvestedIn(older, index) + InvestedIn(invested, index) >
                100 - (int)StartingBattleAbility(save, index)))
                return false;
            if ((older?.Sum() ?? 0) + (invested?.Sum() ?? 0) > PointsEarned(save))
                return false;
            if (allocation.pending == AllocationSource.None)
                return !allocation.opened;
            return (!allocation.opened || !IsTrainingStaminaNotice(save.node)) &&
                EarnedLevelInSettlement(save, allocation.pending);
        }
    }
}
