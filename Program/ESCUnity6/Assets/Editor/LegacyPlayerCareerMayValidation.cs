using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyPlayerCareerMayValidation
    {
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Type April = typeof(LegacyPlayerCareerAprilValidation);
        private static readonly DateTime May1 = new(2017, 5, 1), May9 = new(2017, 5, 9);
        private static readonly int[] Correct = { 1, 0, 0, 1, 1 };
        private static readonly int[] Incorrect = { 0, 1, 1, 0, 0 };

        public static void Run()
        {
            string directory = Path.Combine(Path.GetTempPath(), "es2027-career-may-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = (string)StaticCall(typeof(LegacyPlayerCareerInterviewValidation), "WriteWonWeekend", directory);
                object career = Load(path);
                StaticCall(April, "Reach", career, new DateTime(2017, 4, 29), "PracticeLineup", path);
                // The April test uses its separately evidenced FFG terminal record as a legal win-receipt fixture.
                StaticCall(April, "VerifyWinningReceipt", career, path);
                career = Load(path);
                Reach(path, ref career, May1, "calendar:day:transition");
                int oldFans = Read<int>(career, "CareerFans"), oldSalary = Read<int>(career, "CareerSalary");
                Require(!Read<bool>(career, "HasMayLadderGoals"), "May challenge goals must remain locked at dawn.");

                int interviewSeed = Enumerable.Range(1, 100).First(seed =>
                {
                    UnityEngine.Random.InitState(seed);
                    return UnityEngine.Random.Range(1, 51) is >= 21 and <= 30;
                });
                UnityEngine.Random.InitState(interviewSeed);
                Do(career, "TryContinueCareerCalendarTransition");
                career = Load(path);
                Require(Node(career, "id") == "interview:3:start", "May 1 must roll and preserve its own interview.");
                string copy = (string)Call(career, "Substitute", "{nextmatch:dayleft} {nextmatch:team} {nextmatch:top}");
                Require(copy == "12 KingBilil Dip", "May 1 must refer to the original May 13 opponent.");
                Reach(path, ref career, May1, "calendar:noon:transition", interviewAnswer: 1);
                Require(Read<int>(career, "CareerFans") == oldFans + 300 && Read<int>(career, "CareerSalary") == oldSalary,
                    "The May interview must retain the April reward and add only its own 300 fans.");
                Reach(path, ref career, May1, "evening3:free");
                Require(Read<bool>(career, "HasMayLadderGoals") &&
                    ((IEnumerable)Read<object>(career, "EveningOpponents")).Cast<object>().Select(team => Read<int>(team, "id"))
                        .Intersect(new[] { 104, 105, 106 }).Count() == 3,
                    "The evening coach story must unlock the three real May challengers.");
                var phase = Read<object>(Read<object>(career, "current"), "thirdEvening");
                Require(((IEnumerable)StaticCall(career.GetType(), "LadderGoals", phase)).Cast<object>()
                    .Select(goal => Read<int>(goal, "score")).TakeLast(4).SequenceEqual(new[] { 3250, 3500, 3750, 4000 }),
                    "The active ladder requirements must match the shipped second stage.");

                string afterUnlock = File.ReadAllText(path);
                VerifyMayChallenge(career, path);
                File.WriteAllText(path, afterUnlock);
                career = Load(path);

                Reach(path, ref career, May9, "may:exam:10");
                string exam = File.ReadAllText(path);
                float originalXP = (float)Call(career, "AccumulatedExperience", 0);
                AnswerExam(path, ref career, Correct);
                Require(Node(career, "action") == "SettlementLevelUp" &&
                    Mathf.Approximately((float)Call(career, "AccumulatedExperience", 0), originalXP + 420),
                    "Only the five correct answers must receive 420 competition experience.");
                Reach(path, ref career, May9, "calendar:noon:free");
                Require(Read<DateTime>(career, "Date") == May9, "The original exam must continue to noon free time.");

                File.WriteAllText(path, exam);
                career = Load(path);
                AnswerExam(path, ref career, Incorrect);
                Require(!Read<bool>(career, "HasPendingSettlementAllocation") &&
                    Mathf.Approximately((float)Call(career, "AccumulatedExperience", 0), originalXP),
                    "Zero correct answers must not grant the perfect-score experience award.");
                Reach(path, ref career, May9.AddDays(1), "evening3:free");
                Require(Mathf.Approximately((float)Call(career, "AccumulatedExperience", 0), originalXP + 4),
                    "The next original training day must post only regular training experience.");
                Do(career, "TryAdvanceEveningCalendar");
                career = Load(path);
                Require(Read<DateTime>(career, "Date") == May9.AddDays(2) && Node(career, "id") == "calendar:day:transition",
                    "A save from the original May 10 boundary must now continue to May 11.");
                Debug.Log("May 1–10 player career passed. Interview, ladder unlock, training, perfect and zero exams, and reloading.");
            }
            finally
            {
                foreach (string file in Directory.GetFiles(directory))
                    File.Delete(file);
                Directory.Delete(directory);
            }
        }

        private static void VerifyMayChallenge(object career, string path)
        {
            Do(career, "TryOpenEveningPracticeOpponents");
            Do(career, "SelectPracticeOpponent", 104);
            Do(career, "ConfirmPracticeLineup");
            Do(career, "EnterPracticeTutorial");
            Do(career, "BeginPracticeDraft", 1729);
            for (int turn = 0; turn < 16; turn++)
                Do(career, "AdvancePracticeDraft");
            UnityEngine.Random.InitState(1);
            for (int page = 0; page < 3; page++)
                Do(career, "AdvancePracticePreparation");
            int seed = (int)Call(career, "PreparePracticeSimulationSeed");
            career = Load(path);
            object match = StaticCall(typeof(LegacyPlayerCareerQualifierValidation), "OpenMatch", career, seed);
            var teams = Read<LegacyOpeningMobaMatchInput>(match, "Input");
            Require(teams.Opponent.TeamId == 104 && teams.Opponent.Starters.Select(member => member.MemberId)
                .SequenceEqual(Enumerable.Range(1004001, 5).Select(id => -id)),
                "May's first challenger must send its actual five source roles to the match.");
            var (encounters, _, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(match);
            Require(encounters.Count > 0 && Read<object>(match, "Result") != null, "The real challenger must complete its native BO1.");
            Do(career, "RecordPracticeResult", match);
            career = Load(path);
            Do(career, "ConfirmPracticeResult");
            career = Load(path);
            Require(Node(career, "id") == "calendar:friendly:close" && Read<int>(career, "DailyPracticeRemaining") == 0,
                "The challenger result must commit once and retain the day's reserved friendly slot.");
            Debug.Log($"May 1 challenger 104 completed its original native match with {encounters.Count} chess encounters.");
        }

        private static void AnswerExam(string path, ref object career, int[] answers)
        {
            int answer = 0;
            for (int step = 0; step < 50 && Node(career, "id") != "calendar:noon:transition"; step++)
            {
                int choice = Node(career, "action") == "MayExamAnswer" ? answers[answer++] : 0;
                Do(career, "Advance", choice);
                career = Load(path);
            }
            Require(answer == 5 && Node(career, "id") == "calendar:noon:transition",
                "All five original questions must save and continue to noon.");
        }

        private static void Reach(string path, ref object career, DateTime day, string destination, int interviewAnswer = 0) =>
            ReachWithAllocation(path, ref career, day, destination, interviewAnswer, false);

        internal static void ReachWithAllocation(string path, ref object career, DateTime day, string destination,
            int interviewAnswer, bool invest)
        {
            for (int step = 0; step < 400; step++)
            {
                if (LegacyPlayerCareerAbilityAllocationValidation.SettleAllocation(career,
                    invest && Node(career, "id") != "calendar:noon:transition"))
                    continue;
                DateTime date = Read<DateTime>(career, "Date");
                string id = Node(career, "id"), action = Node(career, "action");
                if (date == day && id == destination)
                    return;
                switch (action)
                {
                    case "CareerCalendarTransition": Do(career, "TryContinueCareerCalendarTransition"); break;
                    case "TrainingPlan": Do(career, "ChooseTrainingPlan", 10001); break;
                    case "TrainingHero": Do(career, "ChooseTrainingHero", 5); break;
                    case "TrainingResult":
                        float expected = (float)Call(career, "AprilTrainingReward", 0);
                        float initial = (float)Call(career, "AccumulatedExperience", 0);
                        Do(career, "SettleTraining");
                        Require(Mathf.Approximately((float)Call(career, "AccumulatedExperience", 0), initial + expected),
                            $"Training on {date:MM/dd} must post the actual assigned bonus exactly once.");
                        if (date.Month == 5 && date.Day is 2 or 4 or 12)
                            Require(expected == 4f, "Regular May training must have no special bonus.");
                        object trained = career;
                        if (date.Month == 5 && date.Day is 3 or 5 or 8 or 11)
                            Require(Enumerable.Range(0, 22).Any(member =>
                                    Mathf.Approximately((float)Call(trained, "AprilTrainingReward", member), 7.2f)),
                                "An original special-training answer must give its selected trainee the 80% bonus.");
                        break;
                    case "ThirdEveningFree": Do(career, "TryAdvanceEveningCalendar"); break;
                    default:
                        var choices = Read<string[]>(Read<object>(career, "Node"), "choices");
                        int selected = choices is { Length: > 0 } && id.StartsWith("interview:", StringComparison.Ordinal)
                            ? interviewAnswer : 0;
                        Do(career, "Advance", selected);
                        break;
                }
                career = Load(path);
            }
            throw new InvalidOperationException($"Could not reach {day:MM/dd} and {destination} from {Node(career, "id")}.");
        }

        private static object Load(string path) => StaticCall(typeof(LegacyPlayerCareerQualifierValidation), "Load", path);
        private static object StaticCall(Type type, string method, params object[] args) =>
            type.GetMethod(method, Static).Invoke(null, args);
        private static string Node(object career, string member) => Read<string>(Read<object>(career, "Node"), member);
        private static T Read<T>(object target, string name) => (T)(target.GetType().GetProperty(name, Instance) is { } property
            ? property.GetValue(target) : target.GetType().GetField(name, Instance).GetValue(target));
        private static object Call(object target, string name, params object[] args) =>
            target.GetType().GetMethods(Instance).Single(method => method.Name == name && method.GetParameters().Length == args.Length)
                .Invoke(target, args);
        private static void Do(object target, string name, params object[] args) =>
            Require((bool)Call(target, name, args), $"{name} failed at {Node(target, "id")}.");
        private static void Require(bool passed, string reason)
        {
            if (!passed)
                throw new InvalidOperationException(reason);
        }
    }
}
