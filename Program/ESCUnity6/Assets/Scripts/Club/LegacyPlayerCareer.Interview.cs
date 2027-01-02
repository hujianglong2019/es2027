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

        // The shipped graph keeps the question and its answer list on separate nodes.
        // Resolve the incoming line even when resuming directly on the list.
        internal static string InterviewQuestion(InterviewNode answers) =>
            InterviewSource.Value.story.Single(line => line.next is { Length: 1 } &&
                line.next[0] == answers.id).text;

        // Repeated questions and answers share copy across the five interviews.
        internal static string InterviewCopy(string original) => original switch
        {
            "大家注意一下，最新的赛程安排已经出来了。" => "Everyone, the new schedule is out.",
            "{nextmatch:dayleft}天后我们将会和{nextmatch:team}战队进行比赛。" => "We face {nextmatch:team} in {nextmatch:dayleft} days.",
            "大家要好好准备。" => "Make sure you're ready.",
            "现在，有媒体想要进行一下赛前访问，{player:nickname}你来接受一下采访。" => "The press wants a pre-match interview. {player:nickname}, you're up.",
            "开始准备接受采访……" => "You get ready for the interview…",
            "这次采访的媒体是《黑眼圈电竞》，他们的受众比较喜欢<color=#ff7026>低调</color>的行事风格。" => "Dark Circles Esports is here. Their readers appreciate a <color=#ff7026>modest</color> approach.",
            "……" => "…",
            "采访开始了。" => "The interview begins.",
            "{player:nickname}你好，我们是《黑眼圈电竞》。" => "Hi, {player:nickname}. We're from Dark Circles Esports.",
            "请问对于你们的下一个对手{nextmatch:team}战队怎么评价？" => "What do you think of your next opponent, {nextmatch:team}?",
            "哦……" => "Oh…",
            "听说{nextmatch:team}战队的前期游走击杀做的比较出色，你们是怎么看待的呢？" => "We've heard {nextmatch:team} are great at picking up kills with early roams. What do you think?",
            "那么，{nextmatch:team}战队的上单{nextmatch:top}在社交网络上留言“下一个对手很菜”，你是如何评价的？" => "{nextmatch:top}, the top laner for {nextmatch:team}, posted that their next opponents are pushovers. Any response?",
            "好的，感谢{player:nickname}能够接受我们的采访，祝你们比赛取得好成绩！" => "Thanks for speaking with us, {player:nickname}. Good luck in the match!",
            "采访结束了……" => "The interview ends…",
            "很快采访报道就出现在了网络上……" => "The interview goes online shortly afterwards…",
            "浏览了一下网络用户的留言……" => "You scroll through the comments…",
            "好像他们对这次的采访很满意！" => "They seem very happy with the interview!",
            "时间很快过去了。" => "Time flies.",
            "大部分用户觉得采访的还行，期待双方的比赛。" => "Most readers thought it was a decent interview. They're looking forward to the match.",
            "很多用户留言批评{playerteam:name}战队太过狂妄。" => "Many readers criticized {playerteam:name} for being arrogant.",
            "这次采访的媒体是《43舅舅》，他们的受众比较喜欢有<color=#ff7026>张扬</color>的战队。" => "Today's interview is with Uncle 43. Their readers like teams with <color=#ff7026>swagger</color>.",
            "{player:nickname}你好，我们是《43舅舅》。" => "Hi, {player:nickname}. We're from Uncle 43.",
            "那么作为一支成立时间还不久的战队，你们是怎么评价自己的？" => "You're a fairly new team. How would you rate yourselves?",
            "那{player:nickname}你作为一个新人选手，有什么话想对广大电竞观众说的吗？" => "As a rookie, {player:nickname}, what would you like to say to esports fans?",
            "很多用户表达了对{playerteam:name}战队的认可，他们喜欢这种自信张扬的战队。" => "Many readers praised {playerteam:name}. They like teams that show confidence.",
            "大部分用户认为{playerteam:name}战队畏畏缩缩，令人没有期待。" => "Most readers thought {playerteam:name} seemed timid and gave them little to look forward to.",
            "这次采访的媒体是《九尾狐娱乐》他们的受众比较喜欢强调<color=#ff7026>团队合作</color>的战队。" => "Nine Tails Entertainment is here. Their audience values <color=#ff7026>teamwork</color>.",
            "{player:nickname}你好，我们是《九尾狐娱乐》。" => "Hi, {player:nickname}. We're from Nine Tails Entertainment.",
            "相比{nextmatch:team}战队，你认为你们的优势在哪里？" => "Where do you have an edge over {nextmatch:team}?",
            "大部分用户都送上了祝福，表达了对{playerteam:name}战队的认可，认为注重团队配合的战队能走的更远。" => "Most readers wished {playerteam:name} well. They believe good teamwork will take you far.",
            "很多用户批评{playerteam:name}战队过于个人主义，要吃到教训的。" => "Many readers thought {playerteam:name} played too much as individuals and would learn the hard way.",
            "这次采访的媒体是《星浪围脖》，他们的受众比较喜欢<color=#ff7026>个人能力出色</color>的战队。" => "Today's interview is with Starwave. Their readers value <color=#ff7026>individual skill</color>.",
            "{player:nickname}你好，我们是《星浪围脖》。" => "Hi, {player:nickname}. We're from Starwave.",
            "你认为{nextmatch:team}战队有没有什么弱点？" => "Do you see any weaknesses in {nextmatch:team}?",
            "你们认为什么样的战队才是最强的？" => "What makes a team the strongest?",
            "大批用户在留言中表达了对{playerteam:name}战队的喜爱，认为强大的个人能力能让他们获得好成绩。" => "Readers love {playerteam:name}. They expect your individual skill to bring great results.",
            "很多用户嘲讽了{playerteam:name}战队，认为他们个人能力太弱不能打硬仗。" => "Many readers mocked {playerteam:name}, saying the players lack the skill to win tough matches.",
            "这次采访的媒体是《有C震惊部》，他们的受众比较喜欢<color=#ff7026>跌宕起伏，双方有来有回的比赛</color>。" => "Today's interview is with C Shock News. Their readers love <color=#ff7026>close games with big swings</color>.",
            "{player:nickname}你好，我们是《有C震惊部》。" => "Hi, {player:nickname}. We're from C Shock News.",
            "如果在比赛中，你们遇到一些挫折和困难，你们会怎么处理？" => "How do you handle setbacks during a match?",
            "从节奏上说，你认为自己是个什么样的选手？" => "How would you describe your play style as the game unfolds?",
            "支持最多的评价写的是“有坚韧的精神，看好{nextmatch:team}的未来”" => "The top comment reads, “That's real grit. I see a bright future for {nextmatch:team}.”",
            "支持最多的评价写的是“看起来只能打顺风局，简直是个不入流的队伍”" => "The top comment reads, “Looks like they can only play from ahead. What an amateur team.”",
            "很弱，击败他们太容易了" => "They're weak. It'll be an easy win.",
            "恩……不好说……" => "Well… it's hard to say.",
            "很有实力，我们要好好准备" => "They're strong. We'll need to prepare.",
            "不担心，让他们的游走有来无回" => "No worries. Anyone who roams won't make it back.",
            "可能需要注意一下前期的抗压能力" => "We need to handle the early pressure.",
            "希望比赛的时候他还能这么乐观" => "I hope he's just as optimistic during the match.",
            "我们会认真应对，最后比赛的胜利才是最重要的" => "We'll take it seriously. Winning is what counts.",
            "我们将成为未来的世界冠军" => "We're future world champions.",
            "我们会认真打好每一场比赛" => "We'll give every match our best.",
            "新人战队，还希望观众们嘴下留情" => "We're new. Go easy on us!",
            "感谢大家鼓励，我们会继续努力的" => "Thanks for the support. We'll keep working hard.",
            "所有的人都注意了，新的王朝就要降临了" => "Watch out, everyone. A new dynasty is coming!",
            "我们有出色的个人能力" => "Our individual skill.",
            "我们有良好的配合" => "Our coordination.",
            "有最顶尖选手的战队" => "A team with the best players.",
            "有好的氛围和配合的战队" => "A team with great chemistry and teamwork.",
            "有好的计划和执行力的战队" => "A team that plans well and executes.",
            "他们过于注重团队配合而忽视了个能能力" => "They sacrifice individual skill for teamwork.",
            "他们过于注重个能能力而忽视了团队配合" => "They sacrifice teamwork for individual skill.",
            "全力拼一波，生死有命富贵在天" => "Go all in and let fate decide.",
            "忍辱偷生，坚持寻找机会" => "Hold on and look for an opening.",
            "有了优势之后，就能不断放大最终赢下比赛" => "I can turn a small lead into a win.",
            "即时劣势，也能找到一丝机会绝地翻盘" => "Even from behind, I can find a way back.",
            _ => original
        };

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

        private static int StoryFans(Checkpoint save) => (HasImportedBaseline(save) ? save.imported.fans : 0) +
            InterviewReward(save, InterviewDayOffset).Fans +
            StreamFans(save) + MayStreamFans(save) + InterviewReward(save, MayInterviewDay).Fans + InterviewReward(save, MaySecondInterviewDay).Fans + InterviewReward(save, JuneInterviewDay).Fans +
            InterviewReward(save, FinalInterviewDay).Fans + StreamFansFor(save.may.june.stream);

        private static int TotalCareerFans(Checkpoint save) => StoryFans(save) + NetFreeTimeFans(save);
        private static int NetFreeTimeFans(Checkpoint save, int lastDay = int.MaxValue) =>
            OutingFans(save, lastDay) - TrainingShopFans(save, lastDay);

        private static int SalaryForFans(int fans) => Original.salary +
            Array.FindLastIndex(FanSalaryThresholds, threshold => fans >= threshold) * 100;

        private static int AprilSalary(Checkpoint save)
        {
            // Weekend saves can already include the interview and fans earned before the first paycheck.
            int fans = HasImportedBaseline(save) && ImportDay(save) < SalaryDayOffset ? save.imported.fans : 0;
            return SalaryForFans(fans + InterviewReward(save, InterviewDayOffset).Fans +
                NetFreeTimeFans(save, SalaryDayOffset - 1));
        }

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
            return day > ImportDay(save) &&
                TraceInterview(InterviewAt(ref save, day), InterviewStop(save, day), out _, out var reward) ? reward : default;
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

        private static bool SalaryPostedBy(Checkpoint save, int payday) => payday > ImportDay(save) &&
            (save.calendar.dayOffset > payday || save.calendar.dayOffset == payday &&
                (!IsSalaryNode(save.node) && save.node != "calendar:day:transition" || save.node == "salary:thanks"));

        private static bool EmptyInterview(InterviewProgress interview) =>
            interview.roll == 0 && interview.ladderBefore == 0 && (interview.answers?.Length ?? 0) == 0;

        private static bool ValidScheduledInterview(Checkpoint save, int day)
        {
            var entry = InterviewAt(ref save, day);
            int date = save.calendar.dayOffset;
            if (day <= ImportDay(save) || date < day || date == day && save.node == "calendar:day:transition")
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
            return Mathf.Clamp(baseStress + ladder + stress, 0, StressLimitFor(save, day)) - ladder;
        }
    }
}
