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
        internal bool IsInterviewNarrative => Node is InterviewNode || IsSalaryNode(Node.id);
        internal int CareerFans => InterviewReward(current).Fans + StreamFans(current) + MayInterviewReward(current).Fans;
        internal int CareerSalary => Original.salary + (InterviewReward(current).Fans >= 100 ? 100 : 0);
        private static string FormatSalary(int value) => $"<color=#FFCF39>{value}G</color>";

        private bool StartCareerInterview()
        {
            bool mayInterview = CareerDayOffset == MayInterviewDay;
            if ((!mayInterview && CareerDayOffset != InterviewDayOffset) || (mayInterview ? current.may.interview : current.interview).roll != 0)
                return false;
            var next = current;
            var interview = new InterviewProgress { roll = UnityEngine.Random.Range(1, 51), ladderBefore = LadderHistory.Count };
            if (mayInterview)
                next.may.interview = interview;
            else
                next.interview = interview;
            Commit(next, InterviewEntry(interview.roll));
            return true;
        }

        private static string InterviewEntry(int roll) => InterviewSource.Value.variants
            .Where(variant => roll >= variant.minimumRoll).OrderByDescending(variant => variant.minimumRoll).First().entry;

        private bool AdvanceInterview(InterviewNode node, int choice)
        {
            bool mayInterview = CareerDayOffset == MayInterviewDay;
            var interview = mayInterview ? current.may.interview : current.interview;
            if ((uint)choice >= node.next.Length || (node.choices is not { Length: > 0 } && choice != 0) ||
                !TraceInterview(interview, node.id, out int score, out _))
                return false;
            var next = current;
            if (node.choices is { Length: > 0 })
                interview.answers = (interview.answers ?? Array.Empty<int>()).Append(choice).ToArray();
            if (mayInterview)
                next.may.interview = interview;
            else
                next.interview = interview;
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

        private static (int Fans, int Stress) InterviewReward(Checkpoint save)
        {
            string stop = save.calendar.dayOffset == InterviewDayOffset && IsInterviewNode(save.node) ? save.node : InterviewEnd;
            return TraceInterview(save.interview, stop, out _, out var reward) ? reward : default;
        }

        private static bool ValidInterview(Checkpoint save)
        {
            var interview = save.interview;
            if (save.calendar.dayOffset < InterviewDayOffset ||
                save.calendar.dayOffset == InterviewDayOffset && save.node == "calendar:day:transition")
                return !IsInterviewNode(save.node) && !IsSalaryNode(save.node) &&
                    interview.roll == 0 && interview.ladderBefore == 0 && (interview.answers?.Length ?? 0) == 0 && !save.salaryPaid;

            if (interview.ladderBefore < 0 || interview.ladderBefore > save.calendar.ladderBaseline ||
                save.calendar.dayOffset == InterviewDayOffset && interview.ladderBefore != save.calendar.ladderBaseline ||
                !TraceInterview(interview, save.calendar.dayOffset == InterviewDayOffset && IsInterviewNode(save.node) ? save.node : InterviewEnd, out _, out _))
                return false;

            if (save.calendar.dayOffset != SalaryDayOffset)
                return save.salaryPaid == (save.calendar.dayOffset > SalaryDayOffset);
            if (save.node == "salary:pay")
                return false;
            bool mustBePaid = save.node != "calendar:day:transition" &&
                (!IsSalaryNode(save.node) || SalarySource.Value.story.SkipWhile(node => node.action != SalaryReceipt)
                    .Any(node => node.id == save.node));
            return save.salaryPaid == mustBePaid;
        }

        private static bool EmptyInterview(InterviewProgress interview) =>
            interview.roll == 0 && interview.ladderBefore == 0 && (interview.answers?.Length ?? 0) == 0;

        private static (int Fans, int Stress) MayInterviewReward(Checkpoint save)
        {
            string stop = save.calendar.dayOffset == MayInterviewDay && IsInterviewNode(save.node) ? save.node : InterviewEnd;
            return TraceInterview(save.may.interview, stop, out _, out var reward) ? reward : default;
        }

        private static float ApplyMayInterviewStress(Checkpoint save, float baseStress)
        {
            int stress = MayInterviewReward(save).Stress;
            if (stress == 0)
                return baseStress;
            int ladder = save.may.interview.ladderBefore * LadderStressCost;
            return Mathf.Clamp(baseStress + ladder + stress, 0, QualifierSquad.playerStressLimit) - ladder;
        }

        private static float ApplyInterviewStress(Checkpoint save, float baseStress)
        {
            int stress = InterviewReward(save).Stress;
            if (stress == 0)
                return baseStress;
            float before = baseStress + save.interview.ladderBefore * LadderStressCost;
            return Mathf.Clamp(before + stress, 0, QualifierSquad.playerStressLimit) - save.interview.ladderBefore * LadderStressCost;
        }
    }
}
