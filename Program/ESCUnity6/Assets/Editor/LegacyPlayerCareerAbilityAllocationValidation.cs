using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyPlayerCareerAbilityAllocationValidation
    {
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Type Qualifier = typeof(LegacyPlayerCareerQualifierValidation);

        internal static bool DismissSettlementAllocation(object career) => SettleAllocation(career, false);

        internal static bool SettleAllocation(object career, bool invest)
        {
            if (!Read<bool>(career, "HasPendingSettlementAllocation"))
                return false;
            if (Node(career, "id").EndsWith(":stamina", StringComparison.Ordinal))
                Do(career, "Advance", 0);
            if (Node(career, "action") == "SettlementLevelUp")
                Do(career, "Advance", 0);
            var points = new int[5];
            if (invest)
            {
                int available = Read<int>(career, "AvailableAbilityPoints");
                // Use only earned points and the normal level-up dialog, favouring team fights.
                foreach (int index in new[] { 1, 0, 3, 4, 2 })
                {
                    int room = 100 - (int)(float)Call(career, "CareerBattleAbility", index);
                    points[index] = Math.Min(available, Math.Max(0, room));
                    available -= points[index];
                }
                Debug.Log($"Training allocation: {string.Join(",", points)}");
            }
            Do(career, "TryFinishQualifierAllocation", points);
            return true;
        }

        internal static void ReachPendingTraining(string path)
        {
            object career = Load(path);
            for (int step = 0; step < 120; step++)
            {
                if (Read<bool>(career, "HasPendingSettlementAllocation"))
                {
                    Require(IsPending(career, "Training"), "The existing training save must open its original allocation flow.");
                    return;
                }
                string action = Node(career, "action");
                switch (action)
                {
                    case "CareerCalendarTransition": Do(career, "TryContinueCareerCalendarTransition"); break;
                    case "ThirdEveningFree": Do(career, "TryAdvanceEveningCalendar"); break;
                    case "TrainingPlan": Do(career, "ChooseTrainingPlan", 10001); break;
                    case "TrainingHero": Do(career, "ChooseTrainingHero", 28); break;
                    case "TrainingResult": Do(career, "SettleTraining"); break;
                    default:
                        var choices = Read<string[]>(Read<object>(career, "Node"), "choices");
                        Do(career, "Advance", choices is { Length: > 0 } ? choices.Length - 1 : 0);
                        break;
                }
            }
            throw new InvalidOperationException("The normal April training route did not reach a level-up in the UI fixture.");
        }

        public static void Run()
        {
            string directory = Path.Combine(Path.GetTempPath(), "es2027-career-allocation-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = (string)InvokeStatic(typeof(LegacyPlayerCareerInterviewValidation), "WriteWonWeekend", directory);
                object career = Load(path);
                int trainingUps = 0, ladderUps = 0;
                string livestreamDecision = null;
                for (int step = 0; step < 540 && Read<DateTime>(career, "Date") <= new DateTime(2017, 4, 28); step++)
                {
                    var date = Read<DateTime>(career, "Date");
                    string id = Node(career, "id"), action = Node(career, "action");
                    if (Read<bool>(career, "HasPendingSettlementAllocation"))
                    {
                        if (IsPending(career, "Training"))
                        {
                            VerifyAllocation(path, ref career, invest: trainingUps++ == 0);
                        }
                        else
                        {
                            Require(IsPending(career, "Ladder"), "Only training or ladder can cross in the calendar exercise.");
                            VerifyAllocation(path, ref career, invest: ladderUps++ == 0);
                        }
                        continue;
                    }
                    switch (action)
                    {
                        case "CareerCalendarTransition":
                            if (date.Day == 17 && id == "calendar:day:transition")
                            {
                                int roll = Enumerable.Range(1, 100).First(seed =>
                                {
                                    UnityEngine.Random.InitState(seed);
                                    return UnityEngine.Random.Range(1, 51) is >= 21 and <= 30;
                                });
                                UnityEngine.Random.InitState(roll);
                            }
                            Do(career, "TryContinueCareerCalendarTransition");
                            break;
                        case "TrainingPlan": Do(career, "ChooseTrainingPlan", 10001); break;
                        case "TrainingHero": Do(career, "ChooseTrainingHero", 28); break;
                        case "TrainingResult": Do(career, "SettleTraining"); break;
                        case "ThirdEveningFree":
                            var (level, experience) = ((int, float))Call(career, "LadderMemberProgress", 0);
                            float threshold = (float)InvokeStatic(career.GetType(), "ExperienceForLevel", level);
                            if (ladderUps == 0 && threshold - experience <= 4 && Read<string>(career, "LadderStartBlock") == null)
                                PlayLadder(path, ref career);
                            else
                                Do(career, "TryAdvanceEveningCalendar");
                            break;
                        default:
                            if (action == "AprilLiveDecision")
                                livestreamDecision = File.ReadAllText(path);
                            var choices = Read<string[]>(Read<object>(career, "Node"), "choices");
                            int choice = choices is { Length: > 0 } ? id.Contains(":exercise:", StringComparison.Ordinal)
                                ? choices.Length - 1 : id.StartsWith("interview:", StringComparison.Ordinal) ? 1 : 0 : 0;
                            Do(career, "Advance", choice);
                            break;
                    }
                    career = Load(path);
                }
                Require(trainingUps > 0, "Actual daily training must produce an earned level-up.");
                Require(ladderUps > 0, "A native ladder win must cross the experience boundary.");
                Require(livestreamDecision != null, "The alternate livestream must preserve its authored decision save.");
                File.WriteAllText(path, livestreamDecision);
                career = Load(path);
                Do(career, "Advance", 1);
                VerifyFormalAllocation(path, ref career);
                Debug.Log($"Career settlement allocation exercised {trainingUps} training and {ladderUps} native ladder level-ups, " +
                    "plus a later formal winner receipt using the verified terminal fixture.");
            }
            finally
            {
                foreach (string file in Directory.GetFiles(directory))
                    File.Delete(file);
                Directory.Delete(directory);
            }
        }

        private static void VerifyFormalAllocation(string path, ref object career)
        {
            InvokeStatic(typeof(LegacyPlayerCareerAprilValidation), "Reach", career, new DateTime(2017, 4, 29), "PracticeLineup", path);
            Do(career, "ConfirmPracticeLineup");
            Do(career, "EnterPracticeTutorial");
            Do(career, "BeginPracticeDraft", 1729);
            for (int turn = 0; turn < 16; turn++)
                Do(career, "AdvancePracticeDraft");
            UnityEngine.Random.InitState(2);
            for (int page = 0; page < 3; page++)
                Do(career, "AdvancePracticePreparation");
            var checkpoint = Read<object>(career, "current");
            // Use the same truthful terminal record as the April progression specialist.
            object terminal = Read<object>(Read<object>(checkpoint, "qualifier"), "result");
            checkpoint.GetType().GetField("practiceResult", Instance).SetValue(checkpoint, terminal);
            checkpoint.GetType().GetField("node", Instance).SetValue(checkpoint, "april:prelim:result");
            File.WriteAllText(path, JsonUtility.ToJson(checkpoint));
            career = Load(path);
            int money = Read<int>(career, "Money");
            Do(career, "ConfirmPracticeResult");
            career = Load(path);
            Require(IsPending(career, "AprilPreliminary") && Read<int>(career, "Money") == money + 500 &&
                !(bool)Call(career, "ConfirmPracticeResult"),
                "The later formal winner reward must post once and open allocation on a real experience threshold.");
            VerifyAllocation(path, ref career, invest: true);
            Require(Node(career, "id") == "april:prelim:win:6" && Read<int>(career, "Money") == money + 500,
                "After allocating, the official prize stays posted and the authored win story resumes.");
        }

        private static void PlayLadder(string path, ref object career)
        {
            var control = Enum.Parse(career.GetType().GetNestedType("LadderControl", BindingFlags.NonPublic), "Automatic");
            int day = Read<DateTime>(career, "Date").DayOfYear;
            var (level, earned) = ((int, float))Call(career, "LadderMemberProgress", 0);
            Debug.Log($"Evening level {level}, XP {earned} of {InvokeStatic(career.GetType(), "ExperienceForLevel", level)}.");
            for (int seed = 183 + day * 10; Read<string>(career, "LadderStartBlock") == null; seed++)
            {
                Do(career, "TrySelectLadderHero", 28, seed);
                var board = Call(career, "TryStartLadderBoard", control);
                object outcome = InvokeStatic(typeof(LegacyCareerPracticeMatchValidation), "ResolveAiBoard", board);
                Require(outcome != null, "A real played ladder encounter must resolve.");
                Debug.Log($"Ladder progression seed={seed} won={Read<int>(outcome, "WinnerSide") == 0}.");
                Do(career, "TryRecordLadderResult", board);
                Do(career, "TryConfirmLadderResult");
                career = Load(path);
                if (Read<bool>(career, "HasPendingSettlementAllocation"))
                    return;
            }
            Do(career, "TryAdvanceEveningCalendar");
        }

        private static void VerifyAllocation(string path, ref object career, bool invest)
        {
            if (Node(career, "id").EndsWith(":stamina", StringComparison.Ordinal))
            {
                Require(Node(career, "action") != "SettlementLevelUp", "Training must display its stamina change before the upgrade notice.");
                Do(career, "Advance", 0);
                career = Load(path);
            }
            Require(Node(career, "action") == "SettlementLevelUp" && !(bool)Call(career, "TryAdvanceEveningCalendar"),
                "A committed new level must restore the notice and block day advance.");
            int budget = Read<int>(career, "AvailableAbilityPoints");
            float before = (float)Call(career, "CareerBattleAbility", 1);
            float experience = (float)Call(career, "AccumulatedExperience", 0);
            Do(career, "Advance", 0);
            career = Load(path);
            Require(Node(career, "action") == "QualifierAllocatePoints" && budget == Read<int>(career, "AvailableAbilityPoints") &&
                !(bool)Call(career, "TryFinishQualifierAllocation", new[] { budget + 1, 0, 0, 0, 0 }) &&
                !(bool)Call(career, "TryFinishQualifierAllocation", new[] { 0, -1, 0, 0, 0 }),
                "The actual original allocation panel must reload and reject invalid spending.");
            int spent = invest ? 1 : 0;
            Do(career, "TryFinishQualifierAllocation", new[] { 0, spent, 0, 0, 0 });
            career = Load(path);
            Require(!Read<bool>(career, "HasPendingSettlementAllocation") &&
                Read<int>(career, "AvailableAbilityPoints") == budget - spent &&
                (float)Call(career, "CareerBattleAbility", 1) == before + spent &&
                Mathf.Approximately((float)Call(career, "AccumulatedExperience", 0), experience) &&
                !(bool)Call(career, "TryFinishQualifierAllocation", new int[5]),
                "Ability confirmation must retain the new attribute, unspent points, and credited experience exactly once.");
        }

        private static bool IsPending(object career, string expected) =>
            Read<object>(Read<object>(Read<object>(career, "current"), "abilityAllocation"), "pending").ToString() == expected;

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
            Require((bool)Call(target, name, args), $"{name} failed at {Node(target, "id")} ({Node(target, "action")}).");
        private static void Require(bool passed, string reason)
        {
            if (!passed)
                throw new InvalidOperationException(reason);
        }
    }
}
