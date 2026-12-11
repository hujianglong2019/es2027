using System;
using System.Collections;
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
    public static class LegacyPlayerCareerJuneValidation
    {
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string Prefix = "may:ibox:";
        private static readonly Type May = typeof(LegacyPlayerCareerMayAcGameValidation);
        private static readonly Type Qualifier = typeof(LegacyPlayerCareerQualifierValidation);
        private static readonly DateTime MatchDay = new(2017, 6, 10);
        private static readonly DateTime UnlockDay = new(2017, 6, 1);
        private static readonly DateTime ExamDay = new(2017, 6, 6);

        public static void Run()
        {
            string directory = Path.Combine(Path.GetTempPath(), "es2027-june-career-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var random = UnityEngine.Random.state;
            try
            {
                string path = WriteJuneStartSlot(directory);
                object career = Reload(path);
                int fans = Read<int>(career, "CareerFans");
                int money = Read<int>(career, "Money");
                var next = Read<object>(career, "UpcomingScoutOpponent");
                Require(Read<int>(next, "id") == 9905 && (string)Call(career, "Substitute", "{nextmatch:dayleft} {nextmatch:team} {nextmatch:top}") ==
                    "13 IBOX SevenMan", "May 28 old save must point to the next original competition.");
                Reach(path, ref career, new DateTime(2017, 5, 29), "calendar:noon:transition");
                Require(Read<int>(career, "CareerFans") == fans + 300 && Read<int>(career, "Money") == money,
                    "Fourth interview must have its independent roll, answers and fan award.");
                Reach(path, ref career, UnlockDay, "may:june:ladder:2");
                Require(!Read<bool>(career, "HasJuneLadderGoals") && Teams(career).Count == 6,
                    "The authentic June 1 dialogue must precede the new ladder and friendly registrations.");
                Reach(path, ref career, UnlockDay, "evening3:free");
                Require(Read<bool>(career, "HasJuneLadderGoals") &&
                    Teams(career).Select(team => Read<int>(team, "id")).TakeLast(3).SequenceEqual(new[] { 107, 108, 109 }),
                    "The original three level-25 clubs must be selectable on June 1.");
                object checkpoint = Read<object>(career, "current");
                object progress = Read<object>(checkpoint, "thirdEvening");
                var goals = ((IEnumerable)Invoke(career.GetType(), "LadderGoals", progress)).Cast<object>().TakeLast(4).ToArray();
                Require(goals.Select(goal => Read<int>(goal, "score")).SequenceEqual(new[] { 4250, 4500, 4750, 5000 }) &&
                    ((IEnumerable)Read<object>(goals[0], "rewards")).Cast<object>().Select(reward => Read<int>(reward, "itemId"))
                        .SequenceEqual(new[] { 40409012, 10301 }),
                    "The original four scores and first goal's real technique and plan must be retained.");
                string free = File.ReadAllText(path);
                Do(career, "TryOpenEveningPracticeOpponents");
                Do(career, "SelectPracticeOpponent", 107);
                career = Reload(path);
                Require(Read<int>(Read<object>(career, "ActivePracticeOpponent"), "id") == 107 &&
                    Read<int>(career, "DailyPracticeRemaining") == 0, "New June friendlies must use the daily real match entry.");
                int friendlySeed = Prepare(career, path);
                career = Reload(path);
                var friendly = Invoke(Qualifier, "OpenMatch", career, friendlySeed);
                var friendlyInput = Read<LegacyOpeningMobaMatchInput>(friendly, "Input");
                Require(friendlyInput.Opponent.TeamId == 107 && Read<IReadOnlyList<int>>(friendly, "OpponentLevels")
                    .SequenceEqual(Enumerable.Repeat(25, 5)), "GoAway must enter the original native match at level 25.");
                var (friendlyEvents, _, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(friendly);
                Require(friendlyEvents.Count > 0, "The new friendly opponent must play actual chess encounters.");
                Do(career, "RecordPracticeResult", friendly);
                career = Reload(path);
                Do(career, "ConfirmPracticeResult");
                career = Reload(path);
                Require(Node(career, "id") == "calendar:friendly:close" && Read<int>(career, "DailyPracticeRemaining") == 0,
                    "The actual June friendly result must settle in the daily friendly slot before the calendar resumes.");
                File.WriteAllText(path, free);
                career = Reload(path);

                Reach(path, ref career, ExamDay, "may:june:exam:10");
                string exam = File.ReadAllText(path);
                float experience = Experience(career);
                Reach(path, ref career, ExamDay, "calendar:noon:transition");
                Require(Mathf.Approximately(Experience(career), experience + 1020),
                    "Original high-score exam branch must grant 1020 battle XP once.");
                File.WriteAllText(path, exam);
                career = Reload(path);
                Reach(path, ref career, ExamDay, "calendar:noon:transition", failExam: true);
                Require(Mathf.Approximately(Experience(career), experience), "Original below-60 result must grant no experience.");
                Reach(path, ref career, MatchDay, Prefix + "lineup");
                int seed = Prepare(career, path);
                career = Reload(path);
                string beforeIBox = File.ReadAllText(path);
                var match = Invoke(Qualifier, "OpenMatch", career, seed);
                var input = Read<LegacyOpeningMobaMatchInput>(match, "Input");
                Require(input.Opponent.TeamId == 9905 &&
                    input.Opponent.Starters.Select(start => start.MemberId).SequenceEqual(Enumerable.Range(9005001, 5).Select(id => -id)) &&
                    Read<IReadOnlyList<int>>(match, "OpponentLevels").SequenceEqual(Enumerable.Repeat(22, 5)),
                    "The native IBOX fixture must use the original five level-22 players.");
                var (encounters, _, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(match);
                var finish = Read<LegacyMobaMatchClock.Finish>(match, "Result");
                Require(encounters.Count > 0, "The official June match must resolve actual chess encounters.");
                Do(career, "RecordPracticeResult", match);
                career = Reload(path);
                if (finish.WinnerSide == 1)
                {
                    Require(Node(career, "id") == Prefix + "loss:2" && Read<int>(career, "Money") == money,
                        "Native IBOX loss must use the exact original defeat and leave earlier rewards in place.");
                    Reach(path, ref career, MatchDay, Prefix + "loss:options");
                    Do(career, "TryRetryQualifier");
                    career = Reload(path);
                    Require(Node(career, "id") == Prefix + "morning:6", "The retry must return to the current day's opening.");
                    File.WriteAllText(path, beforeIBox);
                    career = Reload(path);
                    WriteWinReceipt(path, career, Prefix + "result");
                    career = Reload(path);
                }
                Do(career, "ConfirmPracticeResult");
                career = Reload(path);
                Require(Read<int>(career, "Money") == money + 500 && Read<string>(career, "QualifierTitle") == "\u57ce\u5e02\u51b3\u8d5b",
                    "The IBOX win continuation must save the City Final title and the original 500G.");
                string beforeLunch = File.ReadAllText(path);
                Reach(path, ref career, MatchDay.AddDays(1), "evening3:free");
                Require(new[] { 25, 21, 20 }.All(member => (int)Call(career, "JuneIBoxMealRelation", member) == 20) &&
                    Read<int>(career, "Money") == money + 500, "The first original lunch branch adds +20 to three individuals and reaches June 11.");
                File.WriteAllText(path, beforeLunch);
                career = Reload(path);
                Reach(path, ref career, MatchDay.AddDays(1), "evening3:free", avoidLunchRelations: true);
                Require(new[] { 25, 21, 20 }.All(member => (int)Call(career, "JuneIBoxMealRelation", member) == 0) &&
                    Read<int>(career, "Money") == money + 500, "The other original lunch choice must proceed without awarding any relationship.");
                VerifyAdvancedPlan(directory);
                Debug.Log($"June old-save, ladder, exam and IBOX verified. Native seed {seed}, {encounters.Count} encounters, " +
                    $"winner side {finish.WinnerSide}, {finish.Reason}. " +
                    (finish.WinnerSide == 0 ? "June 11 verified from live victory." : "June 11 winner continuation used independent legal FFG terminal."));
            }
            finally
            {
                UnityEngine.Random.state = random;
                foreach (var file in Directory.GetFiles(directory))
                    File.Delete(file);
                Directory.Delete(directory);
            }
        }

        private static void VerifyAdvancedPlan(string directory)
        {
            string planSlot = WriteAdvancedPlanSlot(directory);
            object career = Reload(planSlot);
            Require(((IEnumerable)Read<object>(career, "AvailableCareerTrainingPlans")).Cast<object>()
                .Select(plan => Read<int>(plan, "id")).SequenceEqual(new[] { 10302, 10301, 10001 }),
                "Both original plans must become selectable after their appropriate validated ladder goals.");
            Do(career, "ChooseTrainingPlan", 10302);
            Do(career, "ChooseTrainingHero", 28);
            career = Reload(planSlot);
            var drill = UnlockDay.AddDays(1);
            Reach(planSlot, ref career, drill, "calendar:train:result");
            int understand = (int)Call(career, "HeroUnderstanding", 28);
            float xp = Experience(career);
            Require((int)Read<int>(career, "Stamina") == 50 && Mathf.Approximately((float)Call(career, "AprilTrainingReward", 0), 567),
                "The original level-8 plan must spend 40 stamina and show 315 XP plus the chosen drill's 80% boost.");
            Do(career, "SettleTraining");
            career = Reload(planSlot);
            Reach(planSlot, ref career, drill.AddDays(1), "evening3:free");
            Require(Mathf.Approximately(Experience(career), xp + 567) &&
                (int)Call(career, "HeroUnderstanding", 28) == understand + 30,
                "Training XP and hero understanding must retain the actual chosen plan on the next day and reload.");
        }

        internal static string WriteAdvancedPlanSlot(string directory)
        {
            string path = WriteJuneStartSlot(directory);
            object career = Reload(path);
            Reach(path, ref career, UnlockDay.AddDays(1), "calendar:train:plan");
            Require(!(bool)Call(career, "ChooseTrainingPlan", 10301), "The original 4250-point plan must be locked before its goal.");

            // Create a rules-valid score history for the reward/plan round trip without requiring hundreds of real ladder matches.
            object save = Read<object>(career, "current");
            object phase = Read<object>(save, "thirdEvening");
            object ladder = Read<object>(save, "ladder");
            object calendar = Read<object>(save, "calendar");
            object may = Read<object>(save, "may");
            object june = Read<object>(may, "june");
            Type receiptType = career.GetType().GetNestedType("LadderReceipt", BindingFlags.NonPublic);
            const int mayStart = 60, juneStart = 152;
            var history = Array.CreateInstance(receiptType, juneStart + 1);
            int score = 2000;
            Set(phase, "claimedGoals", 0);
            for (int index = 0; index < history.Length; index++)
            {
                Set(phase, "mayUnlocked", index >= mayStart);
                Set(phase, "juneUnlocked", index >= juneStart);
                int previousFlags = Read<int>(phase, "claimedGoals");
                score += 18;
                object[] argument = { phase, score };
                Invoke(career.GetType(), "SettleThirdEveningLadderGoals", argument);
                phase = argument[0];
                object receipt = Activator.CreateInstance(receiptType);
                Set(receipt, "hero", 28);
                Set(receipt, "winnerSide", 0);
                Set(receipt, "points", 18);
                Set(receipt, "experience", 1f);
                Set(receipt, "understanding", 1);
                Set(receipt, "goalFlags", Read<int>(phase, "claimedGoals") & ~previousFlags);
                history.SetValue(receipt, index);
            }
            Set(calendar, "ladderBaseline", history.Length);
            Set(may, "ladderHistoryBeforeUnlock", mayStart);
            Set(june, "ladderHistoryBeforeUnlock", juneStart);
            Set(ladder, "history", history);
            Set(may, "june", june);
            Set(save, "may", may);
            Set(save, "ladder", ladder);
            Set(save, "calendar", calendar);
            Set(save, "thirdEvening", phase);
            File.WriteAllText(path, JsonUtility.ToJson(save));
            return path;
        }

        private static void Set(object target, string name, object value) =>
            target.GetType().GetField(name, Instance).SetValue(target, value);

        internal static string WriteJuneStartSlot(string directory)
        {
            string path = (string)Invoke(May, "WriteLegacyMay19", directory);
            object career = Reload(path);
            Reach(path, ref career, new DateTime(2017, 5, 27), "may:acgame:lineup");
            Prepare(career, path);
            career = Reload(path);
            WriteWinReceipt(path, career, "may:acgame:result");
            career = Reload(path);
            Do(career, "ConfirmPracticeResult");
            career = Reload(path);
            Reach(path, ref career, new DateTime(2017, 5, 28), "evening3:free");
            string legacy = Regex.Replace(File.ReadAllText(path), @",""june"":\{.*?""mealRelations"":0\}|,""juneUnlocked"":false", "");
            Require(!legacy.Contains("\"june\"", StringComparison.Ordinal), "The starting May 28 checkpoint must omit all new June fields.");
            File.WriteAllText(path, legacy);
            return path;
        }

        private static int Prepare(object career, string path) =>
            (int)Invoke(typeof(LegacyPlayerCareerMayKnockoutValidation), "Prepare", career, path, 1);

        private static void WriteWinReceipt(string path, object career, string node)
        {
            var checkpoint = Read<object>(career, "current");
            object terminal = Read<object>(Read<object>(checkpoint, "qualifier"), "result");
            checkpoint.GetType().GetField("practiceResult", Instance).SetValue(checkpoint, terminal);
            checkpoint.GetType().GetField("node", Instance).SetValue(checkpoint, node);
            File.WriteAllText(path, JsonUtility.ToJson(checkpoint));
        }

        private static void Reach(string path, ref object career, DateTime day, string target, bool failExam = false, bool avoidLunchRelations = false)
        {
            for (int step = 0; step < 800; step++)
            {
                string id = Node(career, "id"), action = Node(career, "action");
                if (Read<DateTime>(career, "Date") == day && id == target)
                    return;
                try
                {
                    if (Read<bool>(career, "HasPendingSettlementAllocation"))
                        Require(LegacyPlayerCareerAbilityAllocationValidation.DismissSettlementAllocation(career), "Ability allocation should complete.");
                    else
                        switch (action)
                        {
                            case "CareerCalendarTransition":
                                if (id == "calendar:day:transition" && Read<DateTime>(career, "Date").Day == 29)
                                    SeedInterview();
                                Do(career, "TryContinueCareerCalendarTransition");
                                break;
                            case "TrainingPlan": Do(career, "ChooseTrainingPlan", 10001); break;
                            case "TrainingHero": Do(career, "ChooseTrainingHero", 28); break;
                            case "TrainingResult": Do(career, "SettleTraining"); break;
                            case "ThirdEveningFree": Do(career, "TryAdvanceEveningCalendar"); break;
                            default:
                                int choice = 0;
                                if (id.StartsWith("interview:", StringComparison.Ordinal) &&
                                    Read<string[]>(Read<object>(career, "Node"), "choices") is { Length: > 0 })
                                    choice = 1;
                                if (failExam && action == "MayExamAnswer" || avoidLunchRelations && id == Prefix + "meal:40")
                                    choice = 1;
                                Do(career, "Advance", choice);
                                break;
                        }
                    career = Reload(path);
                }
                catch (Exception error)
                {
                    throw new InvalidOperationException($"Could not advance {id} on the way to {target} on {day:MM/dd}.", error);
                }
            }
            throw new InvalidOperationException($"Could not reach {target} on {day:MM/dd}.");
        }

        private static void SeedInterview()
        {
            int seed = Enumerable.Range(1, 100).First(i =>
            {
                UnityEngine.Random.InitState(i);
                return UnityEngine.Random.Range(1, 51) is >= 21 and <= 30;
            });
            UnityEngine.Random.InitState(seed);
        }

        private static List<object> Teams(object career) => ((IEnumerable)Read<object>(career, "EveningOpponents")).Cast<object>().ToList();
        private static float Experience(object career) => (float)Call(career, "AccumulatedExperience", 0);
        private static object Reload(string path) => Invoke(Qualifier, "Load", path);
        private static object Invoke(Type type, string method, params object[] args) => type.GetMethod(method, Static).Invoke(null, args);
        private static string Node(object career, string field) => Read<string>(Read<object>(career, "Node"), field);
        private static T Read<T>(object target, string name) =>
            (T)(target.GetType().GetProperty(name, Instance) is { } p ? p.GetValue(target) : target.GetType().GetField(name, Instance).GetValue(target));
        private static object Call(object target, string name, params object[] args) =>
            target.GetType().GetMethods(Instance).Single(method => method.Name == name && method.GetParameters().Length == args.Length).Invoke(target, args);
        private static void Do(object target, string name, params object[] args) =>
            Require((bool)Call(target, name, args), $"{name} failed at {Node(target, "id")}.");
        private static void Require(bool passed, string reason)
        {
            if (!passed)
                throw new InvalidOperationException(reason);
        }
    }
}
