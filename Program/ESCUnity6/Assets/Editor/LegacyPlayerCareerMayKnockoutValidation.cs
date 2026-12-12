using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyPlayerCareerMayKnockoutValidation
    {
        private const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Type April = typeof(LegacyPlayerCareerAprilValidation);
        private static readonly Type May = typeof(LegacyPlayerCareerMayValidation);
        private static readonly Type Qualifier = typeof(LegacyPlayerCareerQualifierValidation);
        private static readonly DateTime MatchDay = new(2017, 5, 13);

        public static void Run()
        {
            string directory = Path.Combine(Path.GetTempPath(), "es2027-career-kingbilil-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = (string)Static(typeof(LegacyPlayerCareerInterviewValidation), "WriteWonWeekend", directory);
                object career = Reload(path);
                Static(April, "Reach", career, new DateTime(2017, 4, 29), "PracticeLineup", path);
                // Reuse the verified legal April advancement fixture. The subsequent KingBilil BO1 runs natively.
                Static(April, "VerifyWinningReceipt", career, path);
                career = Reload(path);
                Reach(path, ref career, MatchDay.AddDays(-4), "may:exam:10");
                var exam = new object[] { path, career, new[] { 1, 0, 0, 1, 1 } };
                Static(May, "AnswerExam", exam);
                career = exam[1];
                Reach(path, ref career, MatchDay.AddDays(-3), "evening3:free");
                object oldCheckpoint = Read<object>(career, "current");
                object oldMayProgress = Read<object>(oldCheckpoint, "may");
                var threeTrainingAwards = Read<int[]>(oldMayProgress, "trainingAwards").Take(3).ToArray();
                oldMayProgress.GetType().GetField("trainingAwards", Instance).SetValue(oldMayProgress, threeTrainingAwards);
                oldCheckpoint.GetType().GetField("may", Instance).SetValue(oldCheckpoint, oldMayProgress);
                File.WriteAllText(path, JsonUtility.ToJson(oldCheckpoint));
                career = Reload(path);
                int before = Read<int>(career, "Money");
                var scout = Read<object>(career, "UpcomingScoutOpponent");
                Require(Read<string>(scout, "name") == "KingBilil",
                    "Pre-match preparation after April must identify the actual upcoming opponent.");

                Reach(path, ref career, MatchDay, "may:knockout:lineup");
                Require(Read<int[]>(Read<object>(Read<object>(career, "current"), "may"), "trainingAwards").Length == 4,
                    "The old three-award save must migrate on the next original special training.");
                Require(Read<bool>(career, "IsQualifierMatch") &&
                    Read<object>(career, "ActivePracticeOpponent") == Read<object>(career, "UpcomingScoutOpponent") &&
                    !(bool)Call(career, "CancelEveningPractice") && Read<int>(career, "DailyPracticeRemaining") == 1,
                    "The league round must be mandatory and distinct from the daily friendly.");
                LegacyPlayerCareerLiveValidation.Capture("KingBilil", path);
                string lineup = File.ReadAllText(path);
                int lossSeed = Prepare(career, path, 1);
                career = Reload(path);
                var match = Static(Qualifier, "OpenMatch", career, lossSeed);
                var input = Read<LegacyOpeningMobaMatchInput>(match, "Input");
                Require(input.Opponent.TeamId == 9903 && input.Opponent.Starters.Select(p => p.MemberId)
                        .SequenceEqual(Enumerable.Range(9003001, 5).Select(id => -id)) &&
                    Read<IReadOnlyList<int>>(match, "OpponentLevels").SequenceEqual(Enumerable.Repeat(13, 5)),
                    "The shipped five KingBilil players and their original levels must reach the native BO1.");
                var (encounters, _, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(match);
                var finish = Read<LegacyMobaMatchClock.Finish>(match, "Result");
                Require(finish.WinnerSide == 1 && encounters.Count > 0, "The real KingBilil defeat fixture must reach the native terminal state.");
                Do(career, "RecordPracticeResult", match);
                career = Reload(path);
                Require(Node(career, "id") == "may:knockout:loss:2" && Read<int>(career, "Money") == before,
                    "A native loss must preserve the previous reward and enter the actual defeat ending.");
                Reach(path, ref career, MatchDay, "may:knockout:loss:options");
                Do(career, "TryRetryQualifier");
                career = Reload(path);
                Require(Node(career, "id") == "may:knockout:morning:6" &&
                    Read<bool>(career, "QualifiedForPreliminaries") && Read<int>(career, "Money") == before,
                    "Retry must reset only the May match and keep qualifying history and money.");
                Debug.Log($"KingBilil native defeat verified. Seed {lossSeed}, {encounters.Count} chess encounters, {finish.Reason}.");

                File.WriteAllText(path, lineup);
                career = Reload(path);
                Prepare(career, path, 1);
                career = Reload(path);
                object checkpoint = Read<object>(career, "current");
                // Check the winner receipt and authored continuation using the earlier real FFG terminal record.
                object winningTerminal = Read<object>(Read<object>(checkpoint, "qualifier"), "result");
                checkpoint.GetType().GetField("practiceResult", Instance).SetValue(checkpoint, winningTerminal);
                checkpoint.GetType().GetField("node", Instance).SetValue(checkpoint, "may:knockout:result");
                File.WriteAllText(path, JsonUtility.ToJson(checkpoint));
                career = Reload(path);
                Require(Read<int>(career, "PracticeMoneyReward") == 500 && Read<int>(career, "Money") == before,
                    "The valid winner receipt must offer the official reward without applying it early.");
                Do(career, "ConfirmPracticeResult");
                career = Reload(path);
                Require(Read<int>(career, "Money") == before + 500 &&
                    !(bool)Call(career, "ConfirmPracticeResult") && Read<string>(career, "QualifierTitle") == "\u57ce\u5e028\u5f3a",
                    "The official win must commit once and advance to the actual City Top 8 title.");
                Reach(path, ref career, MatchDay.AddDays(1), "evening3:free");
                Require((int)Call(career, "MayKnockoutCompanionRelation", 20) == 20 &&
                    Read<int>(career, "Money") == before + 500,
                    "The first meal choice must persist its original relationship and reach Sunday without repeating payout.");
                Do(career, "TryAdvanceEveningCalendar");
                career = Reload(path);
                Require(Read<DateTime>(career, "Date") == MatchDay.AddDays(2) && Node(career, "id") == "calendar:day:transition",
                    "The old May 14 boundary must now continue to the original May 15 morning.");
                Debug.Log("KingBilil winner receipt, celebration, and May 14 Sunday passed with the independently validated FFG terminal fixture.");
            }
            finally
            {
                foreach (string file in Directory.GetFiles(directory))
                    File.Delete(file);
                Directory.Delete(directory);
            }
        }

        private static int Prepare(object career, string path, int randomSeed)
        {
            Do(career, "ConfirmPracticeLineup");
            Do(career, "EnterPracticeTutorial");
            Do(career, "BeginPracticeDraft", 1729);
            for (int turn = 0; turn < 16; turn++)
                Do(career, "AdvancePracticeDraft");
            career = Reload(path);
            UnityEngine.Random.InitState(randomSeed);
            for (int step = 0; step < 3; step++)
                Do(career, "AdvancePracticePreparation");
            return (int)Call(career, "PreparePracticeSimulationSeed");
        }

        private static void Reach(string path, ref object career, DateTime date, string node)
        {
            var args = new[] { path, career, (object)date, node, 1 };
            Static(May, "Reach", args);
            career = args[1];
        }

        private static object Reload(string path) => Static(Qualifier, "Load", path);
        private static object Static(Type type, string method, params object[] args) =>
            type.GetMethod(method, PrivateStatic).Invoke(null, args);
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
