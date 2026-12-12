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
                LegacyPlayerCareerLiveValidation.Capture("May28", path);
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
                    .SequenceEqual(Enumerable.Repeat(25, 5)), "GoAway must use the current project roster at level 25.");
                var field = Read<LegacyMobaBattlefield>(friendly, "Battlefield");
                Require(field.GetPlayers(1).Cast<LegacyMobaHeroActor>().All(actor =>
                    actor.Spirit == 50 && actor.SpiritLimit == 50 && actor.Stress == 0 && actor.StressLimit == 90),
                    "June friendly opponents must use the configured limits at kickoff.");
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
                int earned = Read<int>(career, "AvailableAbilityPoints");
                Require(Node(career, "action") == "SettlementLevelUp" && earned > 0,
                    "Exam level-ups must offer the earned ability points after the XP receipt.");
                Do(career, "Advance", 0);
                career = Reload(path);
                Require(Node(career, "action") == "QualifierAllocatePoints", "Reload lost the exam allocation.");
                Do(career, "TryFinishQualifierAllocation", new[] { 0, 1, 0, 0, 0 });
                career = Reload(path);
                Require(Node(career, "action") == "CareerCalendarTransition" &&
                    Read<int>(career, "AvailableAbilityPoints") == earned - 1 &&
                    Mathf.Approximately(Experience(career), experience + 1020), "Exam allocation changed XP or ran twice.");
                File.WriteAllText(path, exam);
                career = Reload(path);
                Reach(path, ref career, ExamDay, "calendar:noon:transition", failExam: true);
                Require(!Read<bool>(career, "HasPendingSettlementAllocation") &&
                    Mathf.Approximately(Experience(career), experience), "Failed exam must not grant XP or allocation.");
                Reach(path, ref career, MatchDay, Prefix + "lineup");
                LegacyPlayerCareerLiveValidation.Capture("IBOX", path);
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
                // Replay the previous preview's June 11 schema, including the original IBOX result.
                string oldJune = Regex.Replace(File.ReadAllText(path), @",""finalInterview"":\{.*?""preFinalInvested"":\[\]", "");
                Require(!oldJune.Contains("\"finalInterview\"", StringComparison.Ordinal) &&
                    !oldJune.Contains("\"lg\"", StringComparison.Ordinal), "The old checkpoint still has city final fields.");
                File.WriteAllText(path, oldJune);
                LegacyPlayerCareerLiveValidation.Capture("June11", path);
                VerifyFinal(path, Reload(path));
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

        // Shortcuts only the already tested IBOX outcome. All subsequent actions use the normal save store.
        internal static (string Path, string Live, string Morning, string Noon) WriteCityFinalSlots(string directory)
        {
            string path = WriteJuneStartSlot(directory);
            var career = Reload(path);
            Reach(path, ref career, MatchDay, Prefix + "lineup");
            Prepare(career, path);
            WriteWinReceipt(path, Reload(path), Prefix + "result");
            career = Reload(path);
            Do(career, "ConfirmPracticeResult");
            career = Reload(path);
            Reach(path, ref career, MatchDay.AddDays(2), "calendar:noon:free");
            string noon = File.ReadAllText(path);
            Reach(path, ref career, MatchDay.AddDays(10), "may:june:live:10");
            string live = File.ReadAllText(path);
            Reach(path, ref career, MatchDay.AddDays(14), "may:lg:morning:6");
            return (path, live, File.ReadAllText(path), noon);
        }

        private static void VerifyFinal(string path, object career)
        {
            const string final = "may:lg:";
            const string live = "may:june:live:";
            DateTime interview = MatchDay.AddDays(2), payday = MatchDay.AddDays(6);
            DateTime stream = MatchDay.AddDays(10), matchDay = MatchDay.AddDays(14);
            Require(Read<int>(Read<object>(career, "UpcomingScoutOpponent"), "id") == 9906,
                "LG must replace IBOX in the scout view on June 11.");
            int money = Read<int>(career, "Money");
            int initialFans = Read<int>(career, "CareerFans");
            string weekend = File.ReadAllText(path);
            for (int variant = 1; variant <= 5; variant++)
            {
                Reach(path, ref career, interview, $"interview:{variant}:start", previewInterview: variant);
                Reach(path, ref career, interview, "calendar:noon:transition", previewInterview: variant);
                Require(Read<int>(career, "CareerFans") == initialFans + 300,
                    $"Preview answers failed for June interview {variant} after reload.");
                File.WriteAllText(path, weekend);
                career = Reload(path);
            }
            Debug.Log("All five June interview variants awarded 300 fans with the preview answers.");
            Reach(path, ref career, interview, "calendar:noon:transition", alternateJune: true);
            Require(Read<int>(career, "CareerFans") == initialFans, "The low interview branch must not grant new fans.");
            Reach(path, ref career, matchDay, final + "morning:6", alternateJune: true);
            CheckTraining(career, new[] { 1 << 18, 1 << 18, 1 << 20, 1 << 17 });
            File.WriteAllText(path, weekend);
            career = Reload(path);
            Reach(path, ref career, interview, "calendar:noon:transition");
            int fans = Read<int>(career, "CareerFans");
            Require(fans == initialFans + 300, "Fifth interview did not post its own +300 fans.");
            Reach(path, ref career, payday, "salary:morning");
            Require(Read<int>(career, "Money") == money, "June salary posted too early.");
            int salary = Read<int>(career, "CareerSalary");
            Reach(path, ref career, payday, "salary:thanks");
            Require(Read<int>(career, "Money") == money + salary, "June payroll failed after reload.");
            Reach(path, ref career, stream, live + "10");
            string beforeStream = File.ReadAllText(path);
            float prior = Experience(career);
            int level = (int)Call(career, "SettledMemberLevel", 0);
            Reach(path, ref career, stream, "calendar:noon:transition");
            Require(Mathf.Approximately(Experience(career), prior + .85f * Mathf.CeilToInt(18f * Mathf.Pow(1.1f, level - 1))) &&
                Read<int>(career, "CareerFans") == fans, "The Steam training route must post 85% of the current level cost exactly once.");
            File.WriteAllText(path, beforeStream);
            career = Reload(path);
            Do(career, "Advance", 1);
            career = Reload(path);
            Reach(path, ref career, stream, "calendar:noon:transition");
            Require(Read<int>(career, "CareerFans") == fans + 120 && Read<int>(career, "Money") == money + salary,
                "Three normal stream responses must add 120 fans without recalculating the earlier salary.");
            Reach(path, ref career, matchDay, final + "lineup");
            CheckTraining(career, new[] { 1, 1, 1, 1 });
            LegacyPlayerCareerLiveValidation.Capture("LG", path);
            int seed = Prepare(career, path);
            career = Reload(path);
            string prepared = File.ReadAllText(path);
            var match = Invoke(Qualifier, "OpenMatch", career, seed);
            var input = Read<LegacyOpeningMobaMatchInput>(match, "Input");
            Require(input.Opponent.TeamId == 9906 &&
                input.Opponent.Starters.Select(p => p.MemberId).SequenceEqual(Enumerable.Range(9006001, 5).Select(id => -id)) &&
                Read<IReadOnlyList<int>>(match, "OpponentLevels").SequenceEqual(Enumerable.Repeat(25, 5)), "Wrong city final lineup.");
            var (encounters, _, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(match);
            var finish = Read<LegacyMobaMatchClock.Finish>(match, "Result");
            Do(career, "RecordPracticeResult", match);
            career = Reload(path);
            if (finish.WinnerSide == 1)
            {
                Reach(path, ref career, matchDay, final + "loss:options");
                Do(career, "TryRetryQualifier");
                career = Reload(path);
                Require(Node(career, "id") == final + "morning:6" && Read<int>(career, "Money") == money + salary,
                    "LG loss should return to the morning with no prize.");
                File.WriteAllText(path, prepared);
                career = Reload(path);
                WriteWinReceipt(path, career, final + "result");
                career = Reload(path);
            }
            Do(career, "ConfirmPracticeResult");
            career = Reload(path);
            Reach(path, ref career, matchDay, final + "win:options");
            Require(Read<int>(career, "Money") == money + salary + 500 && Read<string>(career, "QualifierTitle") == "\u57ce\u5e02\u51a0\u519b",
                "The city champion must keep the prize and title through END_Choose.");
            Do(career, "TryRetryQualifier");
            career = Reload(path);
            Require(Node(career, "id") == final + "morning:6" && Read<int>(career, "Money") == money + salary,
                "Returning to the final must not duplicate its settlement.");
            Debug.Log($"June 12-24 verified, payroll {salary}, stream +120 fans, LG seed {seed}, {encounters.Count} encounters, " +
                $"side {finish.WinnerSide}, {finish.Reason}, ending from " + (finish.WinnerSide == 0 ? "live victory." : "FFG fixture."));
        }

        private static void CheckTraining(object career, int[] expected)
        {
            var may = Read<object>(Read<object>(career, "current"), "may");
            Require(Read<int[]>(may, "trainingAwards").Skip(11).SequenceEqual(expected),
                "Dig_15 through Dig_18 must retain the selected beneficiaries after reload.");
        }

        private static void VerifyAdvancedPlan(string directory)
        {
            VerifyEarlyPlans(directory);
            string planSlot = WriteAdvancedPlanSlot(directory);
            object career = Reload(planSlot);
            CheckPlans(career, 6);
            Do(career, "ChooseTrainingPlan", 10302);
            Do(career, "ChooseTrainingHero", 28);
            career = Reload(planSlot);
            var drill = UnlockDay.AddDays(1);
            Reach(planSlot, ref career, drill, "calendar:train:result");
            int understand = (int)Call(career, "HeroUnderstanding", 28);
            float xp = Experience(career);
            Require(Read<int>(career, "Stamina") == 50 && Mathf.Approximately((float)Call(career, "AprilTrainingReward", 0), 189),
                "The shipped level-8 plan must spend 40 stamina and show 105 XP plus the chosen drill's 80% boost.");
            string pending = File.ReadAllText(planSlot);
            string legacy = Regex.Replace(pending, @",""releasePlansFrom"":\d+", "");
            Require(legacy != pending, "The new training selection must persist its rules before payout.");
            Do(career, "SettleTraining");
            career = Reload(planSlot);
            Reach(planSlot, ref career, drill.AddDays(1), "evening3:free");
            Require(Mathf.Approximately(Experience(career), xp + 189) &&
                (int)Call(career, "HeroUnderstanding", 28) == understand + 30,
                "Training XP and hero understanding must retain the actual chosen plan on the next day and reload.");

            // A pending pre-migration result must settle as displayed, then switch only future choices.
            File.WriteAllText(planSlot, legacy);
            career = Reload(planSlot);
            Require(Mathf.Approximately((float)Call(career, "AprilTrainingReward", 0), 567), "Lost the previous June result.");
            Do(career, "SettleTraining");
            career = Reload(planSlot);
            Reach(planSlot, ref career, drill.AddDays(3), "calendar:train:plan");
            Require(Mathf.Approximately(Experience(career), xp + 567), "Previous plan must retain 315 XP and its own boost.");
            Do(career, "ChooseTrainingPlan", 10301);
            Do(career, "ChooseTrainingHero", 28);
            Reach(planSlot, ref career, drill.AddDays(3), "calendar:train:result");
            float added = (float)Call(career, "AprilTrainingReward", 0);
            Require(Mathf.Approximately(added, 75) || Mathf.Approximately(added, 135), "New selection must use 75 XP.");
            Do(career, "SettleTraining");
            Reach(planSlot, ref career, drill.AddDays(4), "calendar:day:transition");
            Require(Mathf.Approximately(Experience(Reload(planSlot)), xp + 567 + added), "Old and new training must coexist.");
            Debug.Log("Six ladder training plans and mixed legacy/release XP passed.");
        }

        private static void CheckPlans(object career, int count)
        {
            var plans = ((IEnumerable)Read<object>(career, "AvailableCareerTrainingPlans")).Cast<object>().ToArray();
            Require(plans.Length == count + 1 && Read<int>(plans[^1], "id") == 10001, "Unexpected set of unlocked plans.");
            for (int i = 0; i < count; i++)
            {
                object plan = plans[count - i - 1];
                Require(Read<int>(plan, "id") == new[] { 10101, 10102, 10201, 10202, 10301, 10302 }[i] &&
                    Read<int>(plan, "exp") == new[] { 10, 14, 30, 36, 75, 105 }[i] &&
                    Read<int>(plan, "understand") == new[] { 6, 7, 15, 20, 25, 30 }[i] &&
                    Read<int>(plan, "stamina") == 40 && Resources.Load<Sprite>(Read<string>(plan, "icon")) != null,
                    $"Unexpected shipped training card {i + 1}.");
            }
        }

        private static void VerifyEarlyPlans(string directory)
        {
            foreach (bool april in new[] { true, false })
            {
                string path = april ? (string)Invoke(typeof(LegacyPlayerCareerInterviewValidation), "WriteWonWeekend", directory)
                    : WriteJuneStartSlot(directory);
                object career = Reload(path);
                var day = april ? new DateTime(2017, 4, 20) : new DateTime(2017, 5, 30);
                if (april)
                    Invoke(typeof(LegacyPlayerCareerAprilValidation), "Reach", career, day, "TrainingPlan", path);
                else
                    Reach(path, ref career, day, "calendar:train:plan");
                career = Reload(path);
                CheckPlans(career, 0);
                Require(!(bool)Call(career, "ChooseTrainingPlan", 10101), "Unclaimed ladder reward became usable.");
                WriteScoreHistory(path, career, april ? 42 : 98);
                career = Reload(path);
                CheckPlans(career, april ? 2 : 4);
                Require(!(bool)Call(career, "ChooseTrainingPlan", april ? 10201 : 10301), "Future ladder tier unlocked early.");
                Do(career, "ChooseTrainingPlan", april ? 10102 : 10202);
                Do(career, "ChooseTrainingHero", 28);
                Reach(path, ref career, day, "calendar:train:result");
                int[] members = { 0, 17, 18, 19, 20, 21 };
                float[] rewards = members.Select(m => (float)Call(career, "AprilTrainingReward", m)).ToArray();
                float[] before = members.Select(m => (float)Call(career, "AccumulatedExperience", m)).ToArray();
                Require(rewards.Any(r => Mathf.Approximately(r, (april ? 14 : 36) * 1.8f)), "Drill missed the selected plan bonus.");
                Do(career, "SettleTraining");
                Reach(path, ref career, day.AddDays(1), "calendar:day:transition");
                career = Reload(path);
                for (int i = 0; i < members.Length; i++)
                    Require(Mathf.Approximately((float)Call(career, "AccumulatedExperience", members[i]), before[i] + rewards[i]),
                        "Training preview and actual experience diverged after reload.");
            }
        }

        internal static string WriteAdvancedPlanSlot(string directory)
        {
            string path = WriteJuneStartSlot(directory);
            object career = Reload(path);
            Reach(path, ref career, UnlockDay.AddDays(1), "calendar:train:plan");
            Require(!(bool)Call(career, "ChooseTrainingPlan", 10301), "The original 4250-point plan must be locked before its goal.");
            WriteScoreHistory(path, career, 153);
            return path;
        }

        private static void WriteScoreHistory(string path, object career, int count)
        {
            // Create a rules-valid score history for the reward/plan round trip without requiring hundreds of real ladder matches.
            object save = Read<object>(career, "current");
            object phase = Read<object>(save, "thirdEvening");
            object ladder = Read<object>(save, "ladder");
            object calendar = Read<object>(save, "calendar");
            object may = Read<object>(save, "may");
            object june = Read<object>(may, "june");
            Type receiptType = career.GetType().GetNestedType("LadderReceipt", BindingFlags.NonPublic);
            const int mayStart = 60, juneStart = 152;
            var history = Array.CreateInstance(receiptType, count);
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
            Set(may, "ladderHistoryBeforeUnlock", count > mayStart ? mayStart : 0);
            Set(june, "ladderHistoryBeforeUnlock", count > juneStart ? juneStart : 0);
            Set(ladder, "history", history);
            Set(may, "june", june);
            Set(save, "may", may);
            Set(save, "ladder", ladder);
            Set(save, "calendar", calendar);
            Set(save, "thirdEvening", phase);
            File.WriteAllText(path, JsonUtility.ToJson(save));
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

        internal static void VerifyNoonRest(string path, ref object career)
        {
            float previous = Read<float>(career, "Stress");
            int stamina = Read<int>(career, "Stamina");
            Do(career, "Advance", 1);
            career = Reload(path);
            Do(career, "Advance", 0);
            Do(career, "Advance", 1);
            Do(career, "UseRoomExit");
            career = Reload(path);
            Require(Node(career, "id") == "calendar:noon:free" && Read<float>(career, "Stress") == previous,
                "Cancel and exit must preserve the noon slot and pressure.");
            Do(career, "Advance", 1);
            Do(career, "Advance", 0);
            Do(career, "Advance", 0);
            career = Reload(path);
            Do(career, "Advance", 0);
            career = Reload(path);
            float expected = Mathf.Max(0, previous - 20);
            Require(Node(career, "id") == "calendar:noon:rest-stress" && Read<float>(career, "Stress") == expected &&
                Mathf.Approximately(Read<float>(career, "RestStressRelief"), previous - expected),
                "Noon rest must deduct up to 20 stress exactly once.");
            Do(career, "Advance", 0);
            Do(career, "Advance", 0);
            career = Reload(path);
            Require(Node(career, "id") == "calendar:evening:transition" && Read<float>(career, "Stress") == expected &&
                Read<int>(career, "Stamina") == stamina, "Re-entering the evening must not change pressure or stamina.");
            Debug.Log($"Noon rest {Read<DateTime>(career, "Date"):MM/dd} stress={previous}->{expected} reload passed.");
        }

        internal static void Reach(string path, ref object career, DateTime day, string target, bool failExam = false,
            bool avoidLunchRelations = false, bool alternateJune = false, bool invest = false, bool rest = false,
            bool useEarnedPlans = false, int previewInterview = 0)
        {
            for (int step = 0; step < 800; step++)
            {
                string id = Node(career, "id"), action = Node(career, "action");
                if (Read<DateTime>(career, "Date") == day && id == target)
                    return;
                try
                {
                    if (Read<bool>(career, "HasPendingSettlementAllocation"))
                        // Reproduce the archived choice to carry exam points to the next non-exam level-up.
                        Require(LegacyPlayerCareerAbilityAllocationValidation.SettleAllocation(career,
                            invest && id != "calendar:noon:transition"), "Ability allocation should complete.");
                    else
                        switch (action)
                        {
                            case "PracticeResult": Do(career, "ConfirmPracticeResult"); break;
                            case "PracticeNextMorning":
                            case "PracticeNextNoon":
                            case "PracticeNextEvening": Do(career, "ContinueThirdDayTransition"); break;
                            case "QualifierAllocatePoints": Do(career, "TryFinishQualifierAllocation", new int[5]); break;
                            case "CareerCalendarTransition":
                                if (id == "calendar:day:transition" && Read<DateTime>(career, "Date").Day is 29 or 12)
                                    SeedInterview(previewInterview == 0 ? 3 : previewInterview);
                                Do(career, "TryContinueCareerCalendarTransition");
                                break;
                            case "TrainingPlan":
                                int plan = useEarnedPlans ? Read<int>(((IEnumerable)Read<object>(career,
                                    "AvailableCareerTrainingPlans")).Cast<object>().First(), "id") : 10001;
                                if (plan != 10001)
                                    Debug.Log($"Earned training {Read<DateTime>(career, "Date"):MM/dd} plan={plan}");
                                Do(career, "ChooseTrainingPlan", plan);
                                break;
                            case "TrainingHero": Do(career, "ChooseTrainingHero", 28); break;
                            case "TrainingResult": Do(career, "SettleTraining"); break;
                            case "CalendarNoonFree" when rest: VerifyNoonRest(path, ref career); break;
                            case "ThirdEveningFree": Do(career, "TryAdvanceEveningCalendar"); break;
                            default:
                                int choice = 0;
                                if (id.StartsWith("interview:", StringComparison.Ordinal) &&
                                    Read<string[]>(Read<object>(career, "Node"), "choices") is { Length: > 0 })
                                    choice = previewInterview == 0 ? (alternateJune ? 0 : 1) :
                                        LegacyCareerPreviewValidation.BestInterviewAnswer(Read<int[]>(Read<object>(career, "Node"), "scoreDelta"));
                                if (alternateJune && id.StartsWith("may:training:", StringComparison.Ordinal) &&
                                    Read<string[]>(Read<object>(career, "Node"), "choices") is { Length: 2 })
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

        private static void SeedInterview(int variant)
        {
            int seed = Enumerable.Range(1, 100).First(i =>
            {
                UnityEngine.Random.InitState(i);
                return (UnityEngine.Random.Range(1, 51) - 1) / 10 + 1 == variant;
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
