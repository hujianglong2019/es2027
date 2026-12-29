using System;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        // DT_Question and EMCareerActionManager.StartQuestion / EndQuestion.
        [Serializable]
        internal sealed class QuizQuestion
        {
            public int id;
            public string zh, en;
            public bool yes;
            internal string Text => LegacyTitleGameSettings.Localize(zh, en);
        }

        [Serializable]
        private sealed class QuizCatalog
        {
            public QuizQuestion[] questions;
        }

        private static readonly Lazy<QuizQuestion[]> QuestionBank = new(() =>
            JsonUtility.FromJson<QuizCatalog>(Resources.Load<TextAsset>("PlayerCareer/FreeTime/questions").text).questions);

        [Serializable]
        internal struct QuizRound
        {
            public int day, level, ladderBefore, answered, yesMask;
            public int[] ids;
            public bool Finished => answered == 3;
            public int Correct
            {
                get
                {
                    int count = 0;
                    for (int i = 0; i < answered; i++)
                        if (((yesMask & (1 << i)) != 0) == QuestionBank.Value[ids[i] - 1].yes)
                            count++;
                    return count;
                }
            }

            // The release displays whole EXP but applies the fractional value.
            public float Experience => Finished ? ExperienceForLevel(level) * .25f *
                (Correct switch { 3 => 1f, 2 => .7f, 1 => .4f, _ => 0f }) : 0f;
            public int Stress => Finished ? (Correct switch { 0 => 30, 1 => 10, _ => 0 }) : 0;
        }

        private static QuizRound[] Quizzes(Checkpoint save) => save.calendar.quizzes ?? Array.Empty<QuizRound>();
        private static float QuizExperience(Checkpoint save, int member, int afterDay = 0) =>
            member == 0 ? Quizzes(save).Where(round => round.day > afterDay).Sum(round => round.Experience) : 0f;
        internal QuizRound LastQuiz => Quizzes(current).LastOrDefault();
        internal bool InQuiz => current.calendar.quizzes is { Length: > 0 } rounds && !rounds[^1].Finished;
        internal QuizQuestion CurrentQuestion => InQuiz ? QuestionBank.Value[LastQuiz.ids[LastQuiz.answered] - 1] : null;

        internal bool TryStartQuiz()
        {
            if (!CanVisitMentor(2) || InQuiz || LastQuiz.day >= CareerDayOffset)
                return false;

            var before = Random.state;
            try
            {
                var ids = new int[3];
                for (int i = 0; i < ids.Length; i++)
                {
                    int id;
                    do id = Random.Range(1, QuestionBank.Value.Length + 1);
                    while (Array.IndexOf(ids, id) >= 0);
                    ids[i] = id;
                }
                var next = current;
                next.calendar.quizzes = Quizzes(current).Append(new QuizRound
                {
                    day = CareerDayOffset, level = SettledMemberLevel(0),
                    ladderBefore = LadderHistory.Count, ids = ids
                }).ToArray();
                Commit(next, Node.id);
                return true;
            }
            catch
            {
                Random.state = before;
                throw;
            }
        }

        internal bool TryAnswerQuiz(int questionId, bool yes)
        {
            if (!InQuiz || CurrentQuestion.id != questionId)
                return false;
            var next = current;
            next.calendar.quizzes = Quizzes(current).ToArray();
            ref var round = ref next.calendar.quizzes[^1];
            if (yes)
                round.yesMask |= 1 << round.answered;
            round.answered++;
            if (round.Finished)
                Commit(next, "calendar:evening:transition", AllocationSource.Quiz);
            else
                Commit(next, Node.id);
            return true;
        }

        private static bool ValidQuizzes(Checkpoint save)
        {
            int previous = ImportDay(save);
            foreach (var round in Quizzes(save))
            {
                if (round.day <= previous || round.day > save.calendar.dayOffset ||
                    round.level is < 1 or > 100 || round.ids is not { Length: 3 } ||
                    round.ids.Distinct().Count() != 3 || round.ids.Any(id => id < 1 || id > QuestionBank.Value.Length) ||
                    round.answered is < 0 or > 3 || round.yesMask < 0 || round.yesMask >= (1 << round.answered) ||
                    round.ladderBefore < 0 || round.ladderBefore > (save.ladder.history?.Length ?? 0) ||
                    round.Finished == (round.day == save.calendar.dayOffset && save.node == "calendar:noon:free") ||
                    Ballots(save).Any(b => b.registered == round.day))
                    return false;
                previous = round.day;
            }
            return true;
        }
    }
}
