using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        private const int MayInterviewDay = 21, MayExamDay = 29, MaySecondInterviewDay = 35, MaySalaryDay = 38, MayCalendarLastDay = 62;
        private const string MayPrefix = "may:", MayExamPrefix = "may:exam:";
        private const string MayExamEntry = MayExamPrefix + "10";
        private const string MayLadderEntry = "may:ladder:2";
        private static readonly int[] MaySpecialTrainingDays = { 23, 25, 28, 31, 37, 42, 45, 50, 53, 56, 59 };

        [Serializable]
        internal struct MayProgress
        {
            public InterviewProgress interview, secondInterview;
            public int[] trainingAwards, examAnswers;
            public int ladderHistoryBeforeUnlock, knockoutCompanion, salaryPaidAmount, salaryFans;
            public QualifierProgress knockout, acGame;
            public int acGameCompanion;
            public MayStreamProgress stream;
            public JuneProgress june;
        }

        [Serializable]
        private sealed class MayDefinition
        {
            public AprilScheduleDay[] days;
            public AprilStoryNode[] story;
            public ThirdEveningGoal[] goals;
            public ThirdEveningPracticeTeam[] practiceTeams;
            public LegacyPlayerCareerDraftRules.SourceRole[] roles;
            public TrainingPlan[] plans;
            public PracticeDefinition opponent;
        }

        private static readonly Lazy<MayDefinition> MaySource = new(() => JsonUtility.FromJson<MayDefinition>(
            Resources.Load<TextAsset>("PlayerCareer/Training/may_schedule").text));
        private static readonly Lazy<Dictionary<string, AprilStoryNode>> MayExamGraph = new(() => MaySource.Value.story.Concat(JuneSource.Value.story)
            .Where(node => IsMayExamNode(node.id)).ToDictionary(node => node.id));
        private static IEnumerable<AprilStoryNode> MayStoryNodes => MaySource.Value.story.Concat(JuneSource.Value.story);
        internal static IEnumerable<LegacyPlayerCareerDraftRules.SourceRole> MayDraftRoles => MaySource.Value.roles;
        private static bool IsMayStory(string node) => node.StartsWith(MayPrefix, StringComparison.Ordinal);
        private static bool IsMayExamNode(string node) => node.StartsWith(MayExamPrefix, StringComparison.Ordinal) ||
            node.StartsWith(JuneExamPrefix, StringComparison.Ordinal);
        internal bool HasMayLadderGoals => current.thirdEvening.mayUnlocked;
        private (DateTime Date, string Team, string Top) CareerUpcomingFixture
        {
            get
            {
                if (CareerDayOffset <= AprilPrelimDay)
                    return (new DateTime(2017, 4, 29), "CrazyPink", "MaHao");
                var opponent = UpcomingScoutOpponent;
                DateTime date = CareerDayOffset > MayAcGameDay ? new DateTime(2017, 6, 10) :
                    new DateTime(2017, 5, CareerDayOffset > MayKnockoutDay ? 27 : 13);
                return (date, opponent.name, opponent.opponents[0].nickname);
            }
        }

        private static bool HasMayTrainingAward(Checkpoint save, int day, int member)
        {
            int index = Array.IndexOf(MaySpecialTrainingDays, day);
            return index >= 0 && index < (save.may.trainingAwards?.Length ?? 0) &&
                (save.may.trainingAwards[index] & (1 << member)) != 0;
        }

        private static float MayExperience(Checkpoint save, int member)
        {
            int boostedExperience = MaySpecialTrainingDays.Where(day => (day < save.calendar.dayOffset ||
                day == save.calendar.dayOffset && save.calendar.training.settled) && HasMayTrainingAward(save, day, member))
                .Sum(day => day == save.calendar.dayOffset ? TrainingPlanFor(save.calendar.training.plan).exp :
                    PriorTrainingPlan(save.calendar, PriorCalendarTrainingCount(day)).exp);
            return boostedExperience * .8f + (member == 0 ? MayExamExperience(save) + JuneExamExperience(save) + (save.may.stream.trainingPaid ? MayStreamTrainingExperience : 0) : 0);
        }

        private static int MayExamExperience(Checkpoint save)
        {
            if (save.calendar.dayOffset < MayExamDay)
                return 0;
            return TraceScheduledExam(MayExamEntry, save.may.examAnswers, save.node.StartsWith(MayExamPrefix, StringComparison.Ordinal) ? save.node : InterviewEnd,
                out _, out int experience) ? experience : 0;
        }

        private static int JuneExamExperience(Checkpoint save) => save.calendar.dayOffset >= JuneExamDay &&
            TraceScheduledExam(JuneExamPrefix + "10", save.may.june.examAnswers,
                save.node.StartsWith(JuneExamPrefix, StringComparison.Ordinal) ? save.node : InterviewEnd, out _, out int xp) ? xp : 0;

        private static bool TraceScheduledExam(string entry, int[] saved, string stop, out int score, out int experience)
        {
            var answers = saved ?? Array.Empty<int>();
            string cursor = entry;
            int answered = 0;
            score = experience = 0;
            while (MayExamGraph.Value.TryGetValue(cursor, out var node))
            {
                if (node.action == "MayExamExperience")
                    experience = node.award;
                if (cursor == stop)
                    return answered == answers.Length;
                int choice = 0;
                if (node.action == "MayExamAnswer")
                {
                    if (answered == answers.Length || (uint)answers[answered] >= node.next.Length)
                        return false;
                    choice = answers[answered++];
                }
                cursor = ResolveMayExamActions(node.next[choice], ref score);
            }
            return cursor == stop && answered == answers.Length;
        }

        private static string ResolveMayExamActions(string destination, ref int score)
        {
            while (MayExamGraph.Value.TryGetValue(destination, out var node))
            {
                switch (node.action)
                {
                    case "MayExamScore":
                        score += 20;
                        destination = node.next.Single();
                        continue;
                    case "MayExamResult":
                        destination = node.next[(100 - score) / 20];
                        continue;
                    case "MayExamEnd":
                        return InterviewEnd;
                    default:
                        break;
                }
                break;
            }
            return destination;
        }

        private bool AdvanceMayExam(AprilStoryNode node, int choice)
        {
            bool june = node.id.StartsWith(JuneExamPrefix, StringComparison.Ordinal);
            var answers = june ? current.may.june.examAnswers : current.may.examAnswers;
            if ((uint)choice >= node.next.Length || !TraceScheduledExam(june ? JuneExamPrefix + "10" : MayExamEntry,
                answers, node.id, out int score, out _))
                return false;
            var next = current;
            if (node.action == "MayExamAnswer")
            {
                answers = (answers ?? Array.Empty<int>()).Append(choice).ToArray();
                if (june)
                    next.may.june.examAnswers = answers;
                else
                    next.may.examAnswers = answers;
            }
            Commit(next, ResolveMayExamActions(node.next[choice], ref score));
            return true;
        }

        private static void UnlockMayLadder(ref Checkpoint next)
        {
            next.thirdEvening.mayUnlocked = true;
            next.may.ladderHistoryBeforeUnlock = next.ladder.history?.Length ?? 0;
        }

        private bool ApplyMayStoryAction(ref Checkpoint next, AprilStoryNode node)
        {
            if (node.action == "MayKnockoutRelation")
            {
                next.may.knockoutCompanion = node.award;
                return true;
            }
            if (node.action == "MayAcGameRelation")
            {
                next.may.acGameCompanion = node.award;
                return true;
            }
            if (node.action == "JuneIBoxRelation")
            {
                next.may.june.mealRelations |= node.award;
                return true;
            }
            if (node.action != "MayTrainingBonus")
                return false;
            int index = Array.IndexOf(MaySpecialTrainingDays, next.calendar.dayOffset);
            var awards = new int[Math.Max(Math.Max(4, index + 1), next.may.trainingAwards?.Length ?? 0)];
            next.may.trainingAwards?.CopyTo(awards, 0);
            awards[index] = node.award;
            next.may.trainingAwards = awards;
            return true;
        }

        private static bool ValidMay(Checkpoint save)
        {
            int date = save.calendar.dayOffset;
            var may = save.may;
            var awards = may.trainingAwards ?? Array.Empty<int>();
            bool noExamAnswers = (may.examAnswers?.Length ?? 0) == 0;
            if (date < MayInterviewDay)
                return !IsMayStory(save.node) && EmptyInterview(may.interview) && !save.thirdEvening.mayUnlocked &&
                    may.ladderHistoryBeforeUnlock == 0 && awards.Length == 0 && noExamAnswers;
            if (date == MayInterviewDay && save.node == "calendar:day:transition")
                return EmptyInterview(may.interview) && !save.thirdEvening.mayUnlocked &&
                    may.ladderHistoryBeforeUnlock == 0 && awards.Length == 0 && noExamAnswers;
            if (save.thirdEvening.mayUnlocked)
            {
                if (may.ladderHistoryBeforeUnlock < may.interview.ladderBefore ||
                    may.ladderHistoryBeforeUnlock > (save.ladder.history?.Length ?? 0))
                    return false;
            }
            else if (date > MayInterviewDay || save.node is "evening3:free" or FriendlyOpponentNode or FriendlyCloseNode ||
                IsEveningPracticeNode(save.node) || may.ladderHistoryBeforeUnlock != 0)
                return false;

            if (awards.Length is 1 or 2 || awards.Length > MaySpecialTrainingDays.Length)
                return false;
            for (int index = 0; index < MaySpecialTrainingDays.Length; index++)
            {
                int day = MaySpecialTrainingDays[index];
                int award = index < awards.Length ? awards[index] : 0;
                if (award == 0)
                {
                    if (date > day || date == day && save.calendar.training.charged)
                        return false;
                    continue;
                }
                string exercise = AprilDay(day).exercise;
                string prefix = exercise[..exercise.LastIndexOf(':')];
                if (date < day || !MayStoryNodes.Any(node => node.action == "MayTrainingBonus" && node.award == award &&
                    node.id.StartsWith(prefix, StringComparison.Ordinal)))
                    return false;
            }

            if (date < MayExamDay || date == MayExamDay && save.node == "calendar:day:transition")
                return noExamAnswers && !save.node.StartsWith(MayExamPrefix, StringComparison.Ordinal);
            bool mayExamNode = save.node.StartsWith(MayExamPrefix, StringComparison.Ordinal);
            return (date == MayExamDay || !mayExamNode) &&
                TraceScheduledExam(MayExamEntry, may.examAnswers, mayExamNode ? save.node : InterviewEnd, out _, out _);
        }
    }
}
