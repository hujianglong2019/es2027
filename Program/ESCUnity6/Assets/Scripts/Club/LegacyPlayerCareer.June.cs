using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        private const int JuneInterviewDay = 49, JuneLadderDay = 52, JuneExamDay = 57, JuneIBoxDay = 61;
        private const int JuneIBoxOpponentId = 9905;
        private const string JuneLadderEntry = "may:june:ladder:2";
        private const string JuneExamPrefix = "may:june:exam:";
        private const string JuneIBoxPrefix = "may:ibox:";
        private const string JuneIBoxLineup = JuneIBoxPrefix + "lineup";
        private const string JuneIBoxResult = JuneIBoxPrefix + "result";
        private const string JuneIBoxWin = JuneIBoxPrefix + "win:6";
        private const string JuneIBoxLoss = JuneIBoxPrefix + "loss:2";
        private const int JuneMealFourRelations = (1 << 25) | (1 << 21) | (1 << 20);

        [Serializable]
        internal struct JuneProgress
        {
            public InterviewProgress interview, finalInterview;
            public int salaryFans, salaryPaidAmount;
            public MayStreamProgress stream;
            public float streamExperience;
            public QualifierProgress lg;
            public int[] preFinalInvested;
            public int ladderHistoryBeforeUnlock;
            public int[] examAnswers;
            public QualifierProgress ibox;
            public int mealRelations;
        }

        private static readonly Lazy<MayDefinition> JuneSource = new(() =>
        {
            var source = JsonUtility.FromJson<MayDefinition>(
                Resources.Load<TextAsset>("PlayerCareer/Training/june_schedule").text);
            ConfigureScheduledMatch(source.opponent);
            return source;
        });
        private static readonly StoryNode[] JuneIBoxMatchNodes = CreateScheduledMatchNodes(JuneIBoxPrefix);
        internal static IEnumerable<LegacyPlayerCareerDraftRules.SourceRole> JuneDraftRoles => JuneSource.Value.roles.Concat(FinalSource.Value.roles);
        private static bool IsJuneIBoxMatchNode(string node) =>
            node.StartsWith(JuneIBoxPrefix, StringComparison.Ordinal) && JuneIBoxMatchNodes.Any(stage => stage.id == node);
        internal int JuneIBoxMealRelation(int memberId) =>
            memberId > 0 && HasFlag(current.may.june.mealRelations, memberId) ? 20 : 0;
        internal bool HasJuneLadderGoals => current.thirdEvening.juneUnlocked;

        private static void UnlockJuneLadder(ref Checkpoint next)
        {
            next.thirdEvening.juneUnlocked = true;
            next.may.june.ladderHistoryBeforeUnlock = next.ladder.history?.Length ?? 0;
        }

        private bool BeginJuneIBox()
        {
            if (CareerDayOffset != JuneIBoxDay || current.may.acGame.seed == 0 ||
                !current.may.acGame.result.Won || current.may.june.ibox.seed != 0)
                return false;
            var next = current;
            SaveOpeningMatch(ref next);
            int[] starters = EveningPracticeReceipts.LastOrDefault(receipt => receipt.dayOffset > MayAcGameDay).starters
                ?? current.may.acGame.starters;
            next.practice = new PracticeProgress
            {
                opponent = JuneIBoxOpponentId,
                lineup = starters.Concat(InitialTeamMembers().Except(starters)).ToArray()
            };
            next.practiceResult = default;
            Commit(next, JuneIBoxLineup);
            return true;
        }

        private void ArchiveJuneIBox(Checkpoint next)
        {
            next.may.june.ibox = CaptureScheduledMatch(next);
            RestoreOpeningMatch(next, next.may.june.ibox.result.Won ? JuneIBoxWin : JuneIBoxLoss, AllocationSource.JuneIBox);
        }

        private bool RetryJuneIBox()
        {
            if (current.may.june.ibox.seed == 0 || current.may.june.ibox.result.Won)
                return false;
            var next = current;
            next.may.june.ibox = default;
            Commit(next, AprilDay(JuneIBoxDay).entry);
            return true;
        }

        private static bool ValidJune(Checkpoint save)
        {
            int day = save.calendar.dayOffset;
            var june = save.may.june;
            bool ladderDialogue = save.node.StartsWith("may:june:ladder:", StringComparison.Ordinal);
            if (ladderDialogue && (day != JuneLadderDay || save.thirdEvening.juneUnlocked))
                return false;
            if (save.thirdEvening.juneUnlocked)
            {
                if (day < JuneLadderDay || june.ladderHistoryBeforeUnlock < save.may.ladderHistoryBeforeUnlock ||
                    june.ladderHistoryBeforeUnlock > (save.ladder.history?.Length ?? 0))
                    return false;
            }
            else if (day > JuneLadderDay || june.ladderHistoryBeforeUnlock != 0 ||
                day == JuneLadderDay && (save.node is "evening3:free" or FriendlyCloseNode or FriendlyOpponentNode ||
                    IsEveningPracticeNode(save.node)))
                return false;

            bool examNode = save.node.StartsWith(JuneExamPrefix, StringComparison.Ordinal);
            if (day < JuneExamDay || day == JuneExamDay && save.node == "calendar:day:transition")
            {
                if ((june.examAnswers?.Length ?? 0) != 0 || examNode)
                    return false;
            }
            else if ((day != JuneExamDay && examNode) ||
                !TraceScheduledExam(JuneExamPrefix + "10", june.examAnswers, examNode ? save.node : InterviewEnd, out _, out _))
                return false;

            var match = june.ibox;
            string node = save.node;
            bool meal = node.StartsWith(JuneIBoxPrefix + "meal:", StringComparison.Ordinal);
            bool wonStage = day > JuneIBoxDay || meal || node == JuneIBoxPrefix + "noon" ||
                node.StartsWith(JuneIBoxPrefix + "win:", StringComparison.Ordinal);
            bool lostStage = node.StartsWith(JuneIBoxPrefix + "loss:", StringComparison.Ordinal);
            int relations = june.mealRelations;
            if ((relations & ~JuneMealFourRelations) != 0 || relations != 0 && (!wonStage || !meal && day <= JuneIBoxDay) ||
                day > JuneIBoxDay && relations is not (0 or JuneMealFourRelations))
                return false;
            return ValidScheduledMatch(save, match, JuneIBoxDay, wonStage, lostStage, () => JuneSource.Value.opponent) &&
                (match.seed == 0 || match.seed != save.april.preliminary.seed && match.seed != save.qualifier.seed &&
                    match.seed != save.may.knockout.seed && match.seed != save.may.acGame.seed &&
                    save.eveningPractice.receipts?.Any(receipt => receipt.seed == match.seed) != true);
        }
    }
}
