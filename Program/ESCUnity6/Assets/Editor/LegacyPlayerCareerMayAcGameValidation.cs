using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyPlayerCareerMayAcGameValidation
    {
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string Match = "may:acgame:";
        private static readonly DateTime MatchDay = new(2017, 5, 27);
        private static readonly Type Qualifier = typeof(LegacyPlayerCareerQualifierValidation);
        private static readonly Type Payroll = typeof(LegacyPlayerCareerMayPayrollValidation);

        public static void Run()
        {
            string directory = Path.Combine(Path.GetTempPath(), "es2027-acgame-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var random = UnityEngine.Random.state;
            try
            {
                string path = WriteLegacyMay19(directory);
                object career = Reload(path);
                int money = Read<int>(career, "Money");
                int fans = Read<int>(career, "CareerFans");
                float ability = (float)Call(career, "CareerBattleAbility", 1);
                Reach(path, ref career, new DateTime(2017, 5, 23), "may:live:10");
                Require(Read<int[]>(May(career), "trainingAwards")[5] == 1 << 21,
                    "May 22 Dig_09 choice must keep the original bonus recipient after reloading.");
                string streamDecision = File.ReadAllText(path);
                float experience = (float)Call(career, "AccumulatedExperience", 0);
                Do(career, "Advance", 0);
                career = Reload(path);
                Reach(path, ref career, new DateTime(2017, 5, 23), "calendar:noon:transition");
                Require(Mathf.Approximately((float)Call(career, "AccumulatedExperience", 0), experience + 400) &&
                    Read<int>(career, "CareerFans") == fans && Read<int>(career, "Money") == money,
                    "Limited-availability training alternative must award exactly the authored 400 XP once.");

                File.WriteAllText(path, streamDecision);
                career = Reload(path);
                float stress = Read<float>(career, "Stress");
                Do(career, "Advance", 1);
                career = Reload(path);
                Reach(path, ref career, new DateTime(2017, 5, 23), "may:live:59");
                Do(career, "Advance", 0);
                career = Reload(path);
                Reach(path, ref career, new DateTime(2017, 5, 23), "may:live:90");
                Require(Read<int>(career, "CareerFans") == fans + 40, "Safe performance must grant 40 fans before the receipt closes.");
                Do(career, "Advance");
                career = Reload(path);
                Reach(path, ref career, new DateTime(2017, 5, 23), "may:live:59");
                SeedPerformance(true);
                Do(career, "Advance", 1);
                career = Reload(path);
                Reach(path, ref career, new DateTime(2017, 5, 23), "may:live:105");
                Require(Read<int>(career, "CareerFans") == fans + 140, "A risky success adds the authored 100 fans.");
                Do(career, "Advance");
                career = Reload(path);
                Reach(path, ref career, new DateTime(2017, 5, 23), "may:live:59");
                SeedPerformance(false);
                Do(career, "Advance", 5);
                career = Reload(path);
                Reach(path, ref career, new DateTime(2017, 5, 23), "may:live:123");
                Require(Read<int>(career, "CareerFans") == fans + 140 &&
                    Mathf.Approximately(Read<float>(career, "Stress"), Mathf.Min(90, stress + 20)),
                    "A failed performance raises stress by 20, with no fans.");
                Do(career, "Advance");
                career = Reload(path);

                Reach(path, ref career, MatchDay, Match + "lineup");
                Require(Read<int[]>(May(career), "trainingAwards")[6] == 1 << 18 &&
                    (float)Call(career, "CareerBattleAbility", 1) == ability &&
                    Read<int>(career, "Money") == money,
                    "Second drill, old ability point, and both wages must survive the continuation to May 27.");
                var opponent = Read<object>(career, "ActivePracticeOpponent");
                Require(Read<int>(opponent, "id") == 9904 && Read<string>(opponent, "name") == "ACGame" &&
                    Read<int>(opponent, "bestOf") == 1 && Read<bool>(career, "IsQualifierMatch"),
                    "The mandatory fixture must be the original ACGame BO1.");
                LegacyPlayerCareerLiveValidation.Capture("ACGame", path);
                int seed = (int)InvokeStatic(typeof(LegacyPlayerCareerMayKnockoutValidation), "Prepare", career, path, 1);
                career = Reload(path);
                string beforeMatch = File.ReadAllText(path);
                var match = InvokeStatic(Qualifier, "OpenMatch", career, seed);
                var input = Read<LegacyOpeningMobaMatchInput>(match, "Input");
                Require(input.Opponent.Starters.Select(p => p.MemberId)
                        .SequenceEqual(Enumerable.Range(9004001, 5).Select(id => -id)) &&
                    Read<IReadOnlyList<int>>(match, "OpponentLevels").SequenceEqual(Enumerable.Repeat(17, 5)),
                    "All five original level-17 ACGame opponents must reach the live board.");
                var (encounters, _, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(match);
                var finish = Read<LegacyMobaMatchClock.Finish>(match, "Result");
                Require(encounters.Count > 0, "The native ACGame fixture must play through at least one actual board.");
                Do(career, "RecordPracticeResult", match);
                career = Reload(path);
                if (finish.WinnerSide == 1)
                {
                    Require(Node(career, "id") == Match + "loss:2" && Read<int>(career, "Money") == money,
                        "Actual defeat must enter the original ending, preserving prior money.");
                    Reach(path, ref career, MatchDay, Match + "loss:options");
                    Do(career, "TryRetryQualifier");
                    career = Reload(path);
                    Require(Node(career, "id") == Match + "morning:6" && Read<int>(career, "Money") == money,
                        "Retry must restore only the current official match.");
                    File.WriteAllText(path, beforeMatch);
                    career = Reload(path);
                    // Exercise the winner continuation with the already proven legal FFG terminal fixture.
                    object checkpoint = Read<object>(career, "current");
                    object terminal = Read<object>(Read<object>(checkpoint, "qualifier"), "result");
                    checkpoint.GetType().GetField("practiceResult", Instance).SetValue(checkpoint, terminal);
                    checkpoint.GetType().GetField("node", Instance).SetValue(checkpoint, Match + "result");
                    File.WriteAllText(path, JsonUtility.ToJson(checkpoint));
                    career = Reload(path);
                }
                Require(Read<int>(career, "PracticeMoneyReward") == 500 && Read<int>(career, "Money") == money,
                    "Winner receipt must offer the original 500G before it applies.");
                Do(career, "ConfirmPracticeResult");
                career = Reload(path);
                Require(Read<int>(career, "Money") == money + 500 &&
                    Read<string>(career, "QualifierTitle") == "\u57ce\u5e024\u5f3a" && !(bool)Call(career, "ConfirmPracticeResult"),
                    "Confirming advances to the original City Top 4 rank and records 500G once.");
                Reach(path, ref career, MatchDay.AddDays(1), "evening3:free");
                Require((int)Call(career, "MayAcGameCompanionRelation", 19) == 20 &&
                    Read<int>(career, "Money") == money + 500 && Read<bool>(career, "CanAdvanceEveningCalendar"),
                    "The original May 27 meal should preserve its relationship effect and advance to May 28 rest.");
                Debug.Log($"ACGame 2017-05-27 native seed {seed}: winner side {finish.WinnerSide}, {encounters.Count} board events, " +
                    $"{finish.Reason}. May 19 old save through May 28 passed; " +
                    (finish.WinnerSide == 1 ? "winner continuation uses the known FFG terminal fixture." : "winner continuation from native ACGame."));
            }
            finally
            {
                UnityEngine.Random.state = random;
                foreach (var file in Directory.GetFiles(directory))
                    File.Delete(file);
                Directory.Delete(directory);
            }
        }

        internal static void WriteMayStreamDecision(string directory)
        {
            string path = WriteLegacyMay19(directory);
            object career = Reload(path);
            Reach(path, ref career, new DateTime(2017, 5, 23), "may:live:10");
        }

        internal static void WriteAcGameMorning(string directory)
        {
            string path = WriteLegacyMay19(directory);
            object career = Reload(path);
            Reach(path, ref career, MatchDay, Match + "morning:6");
        }

        private static string WriteLegacyMay19(string directory)
        {
            string path = (string)InvokeStatic(Payroll, "WritePendingMayPayroll", directory);
            object career = Reload(path);
            object[] prior = { path, career, MatchDay.AddDays(-8), "evening3:free", null, 2, 0 };
            InvokeStatic(Payroll, "Reach", prior);
            string oldMay = Regex.Replace(File.ReadAllText(path),
                @",""acGame"":\{(?:[^{}]|\{[^{}]*\})*\}|,""acGameCompanion"":0|,""stream"":\{[^{}]*\}", "");
            Require(!oldMay.Contains("\"acGame\"", StringComparison.Ordinal) &&
                !oldMay.Contains("\"stream\"", StringComparison.Ordinal), "The May 19 save must use the earlier schema.");
            File.WriteAllText(path, oldMay);
            return path;
        }

        private static void Reach(string path, ref object career, DateTime target, string node)
        {
            for (int step = 0; step < 400; step++)
            {
                string id = Node(career, "id");
                if (Read<DateTime>(career, "Date") == target && id == node)
                    return;
                if (Read<bool>(career, "HasPendingSettlementAllocation"))
                    Require(LegacyPlayerCareerAbilityAllocationValidation.DismissSettlementAllocation(career), "Pending advancement must be playable.");
                else
                    switch (Node(career, "action"))
                    {
                        case "CareerCalendarTransition": Do(career, "TryContinueCareerCalendarTransition"); break;
                        case "TrainingPlan": Do(career, "ChooseTrainingPlan", 10001); break;
                        case "TrainingHero": Do(career, "ChooseTrainingHero", 28); break;
                        case "TrainingResult": Do(career, "SettleTraining"); break;
                        case "ThirdEveningFree": Do(career, "TryAdvanceEveningCalendar"); break;
                        default: Do(career, "Advance", id switch { "may:training:09:exercise:18" => 1, "may:training:10:exercise:14" => 1, _ => 0 }); break;
                    }
                career = Reload(path);
            }
            throw new InvalidOperationException($"Could not reach {node} on {target:MM/dd}.");
        }

        private static void SeedPerformance(bool success)
        {
            int seed = Enumerable.Range(1, 100).First(candidate =>
            {
                UnityEngine.Random.InitState(candidate);
                UnityEngine.Random.Range(1, 6);
                return (UnityEngine.Random.Range(1, 101) <= 40) == success;
            });
            UnityEngine.Random.InitState(seed);
        }

        private static object May(object career) => Read<object>(Read<object>(career, "current"), "may");
        private static object Reload(string path) => InvokeStatic(Qualifier, "Load", path);
        private static object InvokeStatic(Type type, string method, params object[] args) =>
            type.GetMethod(method, Static).Invoke(null, args);
        private static string Node(object career, string member) => Read<string>(Read<object>(career, "Node"), member);
        private static T Read<T>(object target, string name) => (T)(target.GetType().GetProperty(name, Instance) is { } property
            ? property.GetValue(target) : target.GetType().GetField(name, Instance).GetValue(target));
        private static object Call(object target, string name, params object[] args) =>
            target.GetType().GetMethods(Instance).Single(method => method.Name == name && method.GetParameters().Length == args.Length)
                .Invoke(target, args);
        private static void Do(object target, string name, params object[] args) =>
            Require((bool)Call(target, name, name == "Advance" && args.Length == 0 ? new object[] { 0 } : args),
                $"{name} failed at {Node(target, "id")}.");
        private static void Require(bool passed, string reason)
        {
            if (!passed)
                throw new InvalidOperationException(reason);
        }
    }
}
