using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        private const int InterviewDayOffset = 7;
        private const int SalaryDayOffset = 8;
        private const string InterviewEnd = "calendar:noon:transition";
        private const string SalaryMorning = "salary:morning";
        private const string InterviewScoreCheck = "InterviewScoreCheck";
        private const string SalaryReceipt = "CareerSalaryReceipt";
        private static readonly int[] FanSalaryThresholds = { 0, 100, 500, 1000, 2000, 5000, 10000, 20000 };

        [Serializable]
        internal struct InterviewProgress
        {
            public int roll, ladderBefore;
            public int[] answers;
        }

        [Serializable]
        internal sealed class InterviewNode : StoryNode
        {
            public int threshold, fans, stress;
            public int[] scoreDelta;
            public bool blackout;
        }

        [Serializable]
        private sealed class InterviewVariant
        {
            public int minimumRoll;
            public string entry;
        }

        [Serializable]
        private sealed class InterviewDefinition
        {
            public InterviewVariant[] variants;
            public InterviewNode[] story;
        }

        [Serializable]
        private sealed class SalaryDefinition
        {
            public StoryNode[] story;
        }

        private static readonly Lazy<InterviewDefinition> InterviewSource = new(() => JsonUtility.FromJson<InterviewDefinition>(
            Resources.Load<TextAsset>("PlayerCareer/Interview/story").text));
        private static readonly Lazy<Dictionary<string, InterviewNode>> InterviewGraph = new(() =>
            InterviewSource.Value.story.ToDictionary(node => node.id));
        private static readonly Lazy<SalaryDefinition> SalarySource = new(() => JsonUtility.FromJson<SalaryDefinition>(
            Resources.Load<TextAsset>("PlayerCareer/Interview/salary").text));
        private static IEnumerable<StoryNode> InterviewNodes => InterviewSource.Value.story.Concat<StoryNode>(SalarySource.Value.story);

        private static bool IsInterviewNode(string node) => node.StartsWith("interview:", StringComparison.Ordinal);
        private static bool IsSalaryNode(string node) => node.StartsWith("salary:", StringComparison.Ordinal);
        private static bool IsInterviewDay(int day) => day is InterviewDayOffset or MayInterviewDay or MaySecondInterviewDay or JuneInterviewDay or FinalInterviewDay;
        private static bool IsSalaryDay(int day) => day is SalaryDayOffset or MaySalaryDay or JuneSalaryDay;

        internal bool IsInterviewNarrative => Node is InterviewNode || IsSalaryNode(Node.id);
        internal int CareerFans => TotalCareerFans(current);
        internal int CareerSalary => CareerDayOffset == JuneSalaryDay
            ? current.may.june.salaryPaidAmount != 0 ? current.may.june.salaryPaidAmount : SalaryForFans(CareerFans)
            : CareerDayOffset == MaySalaryDay
            ? current.may.salaryPaidAmount != 0 ? current.may.salaryPaidAmount : SalaryForFans(CareerFans)
            : AprilSalary(current);
        private static string FormatSalary(int value) => $"<color=#FFCF39>{value}G</color>";

        private static int StoryFans(Checkpoint save) => InterviewReward(save, InterviewDayOffset).Fans +
            StreamFans(save) + MayStreamFans(save) + InterviewReward(save, MayInterviewDay).Fans + InterviewReward(save, MaySecondInterviewDay).Fans + InterviewReward(save, JuneInterviewDay).Fans +
            InterviewReward(save, FinalInterviewDay).Fans + StreamFansFor(save.may.june.stream);

        private static int TotalCareerFans(Checkpoint save) => StoryFans(save) + NetFreeTimeFans(save);
        private static int NetFreeTimeFans(Checkpoint save, int lastDay = int.MaxValue) =>
            OutingFans(save, lastDay) - TrainingShopFans(save, lastDay);

        private static int SalaryForFans(int fans) => Original.salary +
            Array.FindLastIndex(FanSalaryThresholds, threshold => fans >= threshold) * 100;

        private static int AprilSalary(Checkpoint save) => SalaryForFans(InterviewReward(save, InterviewDayOffset).Fans + NetFreeTimeFans(save, SalaryDayOffset - 1));

        private static void PayScheduledSalary(ref Checkpoint next)
        {
            if (next.calendar.dayOffset == JuneSalaryDay)
            {
                if (next.may.june.salaryPaidAmount == 0)
                {
                    next.may.june.salaryFans = TotalCareerFans(next);
                    next.may.june.salaryPaidAmount = SalaryForFans(next.may.june.salaryFans);
                }
            }
            else if (next.calendar.dayOffset == MaySalaryDay)
            {
                if (next.may.salaryPaidAmount == 0)
                {
                    next.may.salaryFans = TotalCareerFans(next);
                    next.may.salaryPaidAmount = SalaryForFans(next.may.salaryFans);
                }
            }
            else
                next.salaryPaid = true;
        }

        private static ref InterviewProgress InterviewAt(ref Checkpoint save, int day)
        {
            if (day == InterviewDayOffset)
                return ref save.interview;
            if (day == MayInterviewDay)
                return ref save.may.interview;
            if (day == MaySecondInterviewDay)
                return ref save.may.secondInterview;
            if (day == FinalInterviewDay)
                return ref save.may.june.finalInterview;
            return ref save.may.june.interview;
        }

        private bool StartCareerInterview()
        {
            int day = CareerDayOffset;
            if (!IsInterviewDay(day) || InterviewAt(ref current, day).roll != 0)
                return false;
            var next = current;
            var interview = new InterviewProgress { roll = UnityEngine.Random.Range(1, 51), ladderBefore = LadderHistory.Count };
            InterviewAt(ref next, day) = interview;
            Commit(next, InterviewEntry(interview.roll));
            return true;
        }

        private static string InterviewEntry(int roll) => InterviewSource.Value.variants
            .Where(variant => roll >= variant.minimumRoll).OrderByDescending(variant => variant.minimumRoll).First().entry;

        private bool AdvanceInterview(InterviewNode node, int choice)
        {
            int day = CareerDayOffset;
            if (!IsInterviewDay(day))
                return false;
            var interview = InterviewAt(ref current, day);
            if ((uint)choice >= node.next.Length || (node.choices is not { Length: > 0 } && choice != 0) ||
                !TraceInterview(interview, node.id, out int score, out _))
                return false;
            var next = current;
            if (node.choices is { Length: > 0 })
                interview.answers = (interview.answers ?? Array.Empty<int>()).Append(choice).ToArray();
            InterviewAt(ref next, day) = interview;
            score += node.scoreDelta?[choice] ?? 0;
            var ignored = (Fans: 0, Stress: 0);
            Commit(next, ResolveInterviewActions(node.next[choice], score, ref ignored));
            return true;
        }

        private static string ResolveInterviewActions(string destination, int score, ref (int Fans, int Stress) reward)
        {
            while (InterviewGraph.Value.TryGetValue(destination, out var node))
            {
                if (node.action == InterviewScoreCheck)
                    destination = node.next[score >= node.threshold ? 0 : 1];
                else if (node.fans > 0)
                {
                    reward.Fans += node.fans;
                    destination = node.next.Single();
                }
                else
                    break;
            }
            return destination;
        }

        private static bool TraceInterview(InterviewProgress progress, string stop, out int score, out (int Fans, int Stress) reward)
        {
            score = 0;
            reward = default;
            if (progress.roll is < 1 or > 50)
                return false;
            var answers = progress.answers ?? Array.Empty<int>();
            string cursor = InterviewEntry(progress.roll);
            int answered = 0;
            while (InterviewGraph.Value.TryGetValue(cursor, out var node))
            {
                reward.Fans += node.fans;
                reward.Stress += node.stress;
                if (cursor == stop)
                    return answered == answers.Length;
                int choice = 0;
                if (node.choices is { Length: > 0 })
                {
                    if (answered == answers.Length || (uint)answers[answered] >= node.choices.Length)
                        return false;
                    choice = answers[answered++];
                }
                score += node.scoreDelta?[choice] ?? 0;
                cursor = ResolveInterviewActions(node.next[choice], score, ref reward);
            }
            return cursor == stop && answered == answers.Length;
        }

        private static string InterviewStop(Checkpoint save, int day) =>
            save.calendar.dayOffset == day && IsInterviewNode(save.node) ? save.node : InterviewEnd;

        private static (int Fans, int Stress) InterviewReward(Checkpoint save, int day)
        {
            return TraceInterview(InterviewAt(ref save, day), InterviewStop(save, day), out _, out var reward) ? reward : default;
        }

        private static bool ValidInterview(Checkpoint save)
        {
            int day = save.calendar.dayOffset;
            if ((IsInterviewNode(save.node) && !IsInterviewDay(day)) ||
                (IsSalaryNode(save.node) && (!IsSalaryDay(day) || save.node == "salary:pay")) ||
                !ValidScheduledInterview(save, InterviewDayOffset) || !ValidScheduledInterview(save, MayInterviewDay) ||
                !ValidScheduledInterview(save, MaySecondInterviewDay) || !ValidScheduledInterview(save, JuneInterviewDay) ||
                !ValidScheduledInterview(save, FinalInterviewDay) || save.salaryPaid != SalaryPostedBy(save, SalaryDayOffset))
                return false;
            var june = save.may.june;
            int fansAtPayday = StoryFans(save) - StreamFansFor(june.stream) + NetFreeTimeFans(save, JuneSalaryDay - 1);
            if (SalaryPostedBy(save, JuneSalaryDay)
                    ? june.salaryFans != fansAtPayday || june.salaryPaidAmount != SalaryForFans(fansAtPayday)
                    : june.salaryPaidAmount != 0 || june.salaryFans != 0)
                return false;
            return SalaryPostedBy(save, MaySalaryDay)
                ? save.may.salaryFans >= 0 && save.may.salaryPaidAmount == SalaryForFans(save.may.salaryFans) &&
                    (day != MaySalaryDay || save.node != "salary:thanks" || save.may.salaryFans == TotalCareerFans(save))
                : save.may.salaryPaidAmount == 0 && save.may.salaryFans == 0;
        }

        private static bool SalaryPostedBy(Checkpoint save, int payday) => save.calendar.dayOffset > payday ||
            save.calendar.dayOffset == payday && (!IsSalaryNode(save.node) && save.node != "calendar:day:transition" || save.node == "salary:thanks");

        private static bool EmptyInterview(InterviewProgress interview) =>
            interview.roll == 0 && interview.ladderBefore == 0 && (interview.answers?.Length ?? 0) == 0;

        private static bool ValidScheduledInterview(Checkpoint save, int day)
        {
            var entry = InterviewAt(ref save, day);
            int date = save.calendar.dayOffset;
            if (date < day || date == day && save.node == "calendar:day:transition")
                return EmptyInterview(entry);
            return entry.ladderBefore >= 0 && entry.ladderBefore <= save.calendar.ladderBaseline &&
                (date != day || entry.ladderBefore == save.calendar.ladderBaseline) &&
                TraceInterview(entry, InterviewStop(save, day), out _, out _);
        }

        private static float ApplyInterviewStress(Checkpoint save, int day, float baseStress)
        {
            int stress = InterviewReward(save, day).Stress;
            if (stress == 0)
                return baseStress;
            int ladder = InterviewAt(ref save, day).ladderBefore * LadderStressCost;
            return Mathf.Clamp(baseStress + ladder + stress, 0, QualifierSquad.playerStressLimit) - ladder;
        }
    }
}
