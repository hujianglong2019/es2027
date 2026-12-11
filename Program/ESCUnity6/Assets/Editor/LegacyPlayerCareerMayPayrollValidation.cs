using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyPlayerCareerMayPayrollValidation
    {
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Type Qualifier = typeof(LegacyPlayerCareerQualifierValidation);
        private static readonly DateTime FinalInterview = new(2017, 5, 15), Payday = new(2017, 5, 18);

        public static void Run()
        {
            string directory = Path.Combine(Path.GetTempPath(), "es2027-career-may-payroll-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var random = UnityEngine.Random.state;
            try
            {
                string path = WriteMayWeekend(directory);
                object career = Load(path);
                string old = File.ReadAllText(path);
                old = Regex.Replace(old, @",""secondInterview"":\{[^}]*\}|,""salaryPaidAmount"":0|,""salaryFans"":0", "");
                Require(!old.Contains("secondInterview", StringComparison.Ordinal) && !old.Contains("salaryPaidAmount", StringComparison.Ordinal),
                    "The continuation fixture must omit the new fields, as a real previous version did.");
                var cases = new[]
                {
                    (Answers: new[] { 1, 1, 1 }, Fans: 1000, Salary: 4800, Stress: 0, TrainingChoice: 2, RewardMember: 0),
                    (Answers: new[] { 0, 1, 1 }, Fans: 800, Salary: 4700, Stress: 0, TrainingChoice: 1, RewardMember: 19),
                    (Answers: new[] { 0, 0, 0 }, Fans: 700, Salary: 4700, Stress: 70, TrainingChoice: 0, RewardMember: 17)
                };
                Require((int)InvokeStatic(career.GetType(), "SalaryForFans", 499) == 4600 &&
                    (int)InvokeStatic(career.GetType(), "SalaryForFans", 500) == 4700 &&
                    (int)InvokeStatic(career.GetType(), "SalaryForFans", 999) == 4700 &&
                    (int)InvokeStatic(career.GetType(), "SalaryForFans", 1000) == 4800,
                    "The published 500 and 1,000 fan salary brackets must change at their exact boundaries.");

                foreach (var fixture in cases)
                {
                    File.WriteAllText(path, old);
                    career = Load(path);
                    int money = Read<int>(career, "Money");
                    float stress = Read<float>(career, "Stress");
                    float ability = (float)Call(career, "CareerBattleAbility", 1);
                    Require(Read<int>(career, "CareerSalary") == 4600, "May fans must preserve the previously posted April wages.");
                    Do(career, "TryAdvanceEveningCalendar");
                    career = Load(path);
                    Require(Read<DateTime>(career, "Date") == FinalInterview, "The old Sunday save must cross naturally into May 15.");
                    SeedRoll(1, 51, roll => roll is >= 21 and <= 30);
                    Do(career, "TryContinueCareerCalendarTransition");
                    career = Load(path);
                    Require(Node(career, "id") == "interview:3:start" &&
                        (string)Call(career, "Substitute", "{nextmatch:dayleft} {nextmatch:team} {nextmatch:top}") == "12 ACGame KingBi",
                        "The third independent interview must show the actual ACGame fixture and top laner.");
                    var opponent = Read<object>(career, "UpcomingScoutOpponent");
                    Require(Read<int>(opponent, "id") == 9904 &&
                        ((IEnumerable)Read<object>(opponent, "opponents")).Cast<object>().Select(member => Read<int>(member, "level"))
                            .SequenceEqual(Enumerable.Repeat(17, 5)),
                        "Coach scouting must use the original five level-17 ACGame players.");
                    Reach(path, ref career, FinalInterview, "calendar:noon:transition", fixture.Answers);
                    Require(Read<int>(career, "CareerFans") == fixture.Fans && Read<int>(career, "Money") == money &&
                        Mathf.Approximately(Read<float>(career, "Stress"), Mathf.Min(90, stress + fixture.Stress)),
                        "The third interview must post only its own fans or capped stress and retain the earlier history.");

                    Reach(path, ref career, Payday, "salary:notice", trainingChoice: fixture.TrainingChoice,
                        trainingMember: fixture.RewardMember);
                    Require(Read<int>(career, "Money") == money && Read<int>(career, "CareerSalary") == fixture.Salary &&
                        ((string)Call(career, "Substitute", "{salary:all}")).Contains(fixture.Salary + "G", StringComparison.Ordinal),
                        "The pre-payment save must equal the original published salary and leave cash unposted.");
                    Do(career, "Advance", 0);
                    career = Load(path);
                    Require(Node(career, "id") == "salary:thanks" && Read<int>(career, "Money") == money + fixture.Salary,
                        "The May payroll must become a persistent single receipt before resuming morning training.");

                    Reach(path, ref career, Payday.AddDays(1), "evening3:free");
                    Require(Read<int>(career, "Money") == money + fixture.Salary && Read<int>(career, "CareerSalary") == 4600 &&
                        (float)Call(career, "CareerBattleAbility", 1) == ability && (bool)Call(career, "TryAdvanceEveningCalendar"),
                        "Two ordinary trainings and reload must preserve both payments, saved abilities, then continue from the May 19 save to the authored weekend.");
                    Debug.Log($"May third interview and monthly payroll passed: fans {fixture.Fans}, salary {fixture.Salary}G, " +
                        $"May 17 training bonus member {fixture.RewardMember}.");
                }
            }
            finally
            {
                UnityEngine.Random.state = random;
                foreach (string file in Directory.GetFiles(directory))
                    File.Delete(file);
                Directory.Delete(directory);
            }
        }

        internal static string WritePendingMayPayroll(string directory)
        {
            string path = WriteMayWeekend(directory);
            object career = Load(path);
            Do(career, "TryAdvanceEveningCalendar");
            SeedRoll(1, 51, roll => roll is >= 21 and <= 30);
            Do(career, "TryContinueCareerCalendarTransition");
            Reach(path, ref career, FinalInterview, "calendar:noon:transition", new[] { 1, 1, 1 });
            Reach(path, ref career, Payday, "salary:notice");
            return path;
        }

        private static string WriteMayWeekend(string directory)
        {
            string path = (string)InvokeStatic(typeof(LegacyPlayerCareerInterviewValidation), "WriteWonWeekend", directory);
            object career = Load(path);
            Reach(path, ref career, new DateTime(2017, 4, 29), "april:prelim:lineup");
            Require(Read<int>(career, "CareerFans") == 600, "The first interview and three successful performances must total 600 fans.");
            AdvanceKnownWinnerReceipt(path, ref career, "april:prelim:result");
            Reach(path, ref career, new DateTime(2017, 5, 13), "may:knockout:lineup");
            Require(Read<int>(career, "CareerFans") == 700, "The independent May 1 interview must add exactly 100 fans.");
            AdvanceKnownWinnerReceipt(path, ref career, "may:knockout:result");
            Reach(path, ref career, FinalInterview.AddDays(-1), "evening3:free");
            Require((float)Call(career, "CareerBattleAbility", 1) == Read<float[]>(Read<object>(career, "PlayerRole"), "baseAbility")[1] + 1,
                "The May 14 checkpoint must contain the single ability point actually invested from a preceding level-up.");
            return path;
        }

        private static void AdvanceKnownWinnerReceipt(string path, ref object career, string resultNode)
        {
            Do(career, "ConfirmPracticeLineup");
            Do(career, "EnterPracticeTutorial");
            Do(career, "BeginPracticeDraft", 1729);
            for (int turn = 0; turn < 16; turn++)
                Do(career, "AdvancePracticeDraft");
            UnityEngine.Random.InitState(1);
            for (int page = 0; page < 3; page++)
                Do(career, "AdvancePracticePreparation");
            object checkpoint = Read<object>(career, "current");
            // Use the previously witnessed FFG winner receipt to continue the two already-tested knockout stories.
            object terminal = Read<object>(Read<object>(checkpoint, "qualifier"), "result");
            checkpoint.GetType().GetField("practiceResult", Instance).SetValue(checkpoint, terminal);
            checkpoint.GetType().GetField("node", Instance).SetValue(checkpoint, resultNode);
            File.WriteAllText(path, JsonUtility.ToJson(checkpoint));
            career = Load(path);
            Do(career, "ConfirmPracticeResult");
            career = Load(path);
        }

        private static void Reach(string path, ref object career, DateTime date, string target, int[] finalAnswers = null,
            int trainingChoice = 2, int trainingMember = 0)
        {
            int answer = 0;
            for (int step = 0; step < 500; step++)
            {
                DateTime day = Read<DateTime>(career, "Date");
                if (ContinueAllocation(career, day))
                    continue;
                string id = Node(career, "id"), action = Node(career, "action");
                if (day == date && id == target)
                    return;
                switch (action)
                {
                    case "CareerCalendarTransition":
                        if (id == "calendar:day:transition" && (day.Day == 17 && day.Month == 4 || day.Day == 1 && day.Month == 5))
                        {
                            answer = 0;
                            SeedRoll(1, 51, roll => roll is >= 21 and <= 30);
                        }
                        Do(career, "TryContinueCareerCalendarTransition");
                        break;
                    case "TrainingPlan": Do(career, "ChooseTrainingPlan", 10001); break;
                    case "TrainingHero": Do(career, "ChooseTrainingHero", 28); break;
                    case "TrainingResult":
                        int member = day == Payday.AddDays(-1) ? trainingMember : 0;
                        float before = (float)Call(career, "AccumulatedExperience", member);
                        Do(career, "SettleTraining");
                        if (day >= FinalInterview)
                        {
                            float expected = day == Payday.AddDays(-1) ? 7.2f : 4f;
                            Require(Mathf.Approximately((float)Call(career, "AccumulatedExperience", member), before + expected),
                                "The selected May drill award or regular 4 XP must settle once.");
                        }
                        break;
                    case "ThirdEveningFree": Do(career, "TryAdvanceEveningCalendar"); break;
                    case "AprilLiveDecision": Do(career, "Advance", 1); break;
                    case "AprilLivePerformance":
                        SeedRoll(1, 101, roll => roll <= 40, skipStageRoll: true);
                        Do(career, "Advance", 1);
                        break;
                    default:
                        int choice = 0;
                        var choices = Read<string[]>(Read<object>(career, "Node"), "choices");
                        if (choices is { Length: > 0 } && id.StartsWith("interview:", StringComparison.Ordinal))
                            choice = day == FinalInterview ? finalAnswers[answer++] : day.Month == 5 && answer++ == 0 ? 0 : 1;
                        else if (id == "may:training:08:exercise:8")
                            choice = trainingChoice;
                        Do(career, "Advance", choice);
                        break;
                }
                career = Load(path);
            }
            throw new InvalidOperationException($"Could not reach the original {date:MM/dd} {target} from {Node(career, "id")}.");
        }

        private static bool ContinueAllocation(object career, DateTime day)
        {
            if (!Read<bool>(career, "HasPendingSettlementAllocation"))
                return false;
            if (day >= FinalInterview || (float)Call(career, "CareerBattleAbility", 1) !=
                Read<float[]>(Read<object>(career, "PlayerRole"), "baseAbility")[1])
                return LegacyPlayerCareerAbilityAllocationValidation.DismissSettlementAllocation(career);
            if (Node(career, "id").EndsWith(":stamina", StringComparison.Ordinal))
                Do(career, "Advance", 0);
            Do(career, "Advance", 0);
            Do(career, "TryFinishQualifierAllocation", new[] { 0, 1, 0, 0, 0 });
            return true;
        }

        private static void SeedRoll(int min, int max, Func<int, bool> accepted, bool skipStageRoll = false)
        {
            int fixture = Enumerable.Range(1, 100).First(seed =>
            {
                UnityEngine.Random.InitState(seed);
                if (skipStageRoll)
                    UnityEngine.Random.Range(1, 6);
                return accepted(UnityEngine.Random.Range(min, max));
            });
            UnityEngine.Random.InitState(fixture);
        }

        private static object Load(string path) => InvokeStatic(Qualifier, "Load", path);
        private static object InvokeStatic(Type type, string method, params object[] args) =>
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
