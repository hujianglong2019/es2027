using UnityEngine;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerFreeTimeView
    {
        private void TalkToTrainingCoach()
        {
            string greeting = Localize("有什么想法吗？", "What's on your mind?");
            Ask(greeting, _ => ChooseTrainingTopic(greeting));
            Conversation.Speaker(career, 16);
        }

        private void ChooseTrainingTopic(string greeting)
        {
            Ask(greeting, answer =>
            {
                if (answer == 0)
                    Ask(Localize("要不要让我考考你？三道题，答完就到晚上了。", "How about a quiz? Three questions will take up your lunch break."),
                        StartQuiz, Localize("好的，来吧", "I'm ready"), Localize("我还有事", "Maybe later"));
                else if (answer == 1)
                    VisitMentor();
                else
                    LeaveConversation();
            }, Localize("想要更快地成长", "I want to level up faster"),
                Localize("想要更好的训练方案", "I want better training plans"), Localize("下次再说", "Maybe later"));
            Conversation.Speaker(career, 16);
        }

        private void StartQuiz(int response)
        {
            if (response != 0)
                LeaveConversation();
            else if (SaveSceneChoice(career.TryStartQuiz))
                AskNextQuestion();
        }

        internal void ResumeQuiz(LegacyPlayerCareer state)
        {
            ShowAt(state, null);
            AskNextQuestion();
        }

        private void AskNextQuestion()
        {
            var question = career.CurrentQuestion;
            int number = career.LastQuiz.answered + 1;
            Ask(Localize($"第 {number} 题，共 3 题", $"Question {number} of 3") + "\n" + question.Text, choice =>
            {
                bool yes = choice == 0;
                if (!SaveSceneChoice(() => career.TryAnswerQuiz(question.id, yes)))
                    return;
                string feedback = yes == question.yes
                    ? Localize("回答正确！", "Correct!")
                    : Localize("很遗憾，回答错误。", "Sorry, that's incorrect.");
                if (career.InQuiz)
                {
                    Ask(feedback, _ => AskNextQuestion());
                    Conversation.Speaker(career, 16);
                    return;
                }
                var result = career.LastQuiz;
                int score = result.Correct;
                string comment = score switch
                {
                    3 => Localize("太棒了，全部正确！", "Excellent! A perfect score!"),
                    2 => Localize("挺棒的，答对了两道。", "Well done, you got two right."),
                    1 => Localize("至少答对了一道，继续努力。", "One right. Keep practicing."),
                    _ => Localize("还要再打好基础，加油吧。", "Brush up on the basics and try again.")
                };
                string rewards = $"+{Mathf.FloorToInt(result.Experience)} EXP";
                if (result.Stress > 0)
                    rewards += Localize($"　压力 +{result.Stress}", $"   Stress +{result.Stress}");
                Ask(feedback + "\n" + comment + "\n" + rewards, LeaveConversation);
                Conversation.Speaker(career, 16);
            }, Localize("是", "Yes"), Localize("否", "No"));
        }
    }
}
