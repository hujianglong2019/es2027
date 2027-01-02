using System;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyPlayerCareerAprilValidation
    {
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Type Qualifier = typeof(LegacyPlayerCareerQualifierValidation);
        private static readonly DateTime April16 = new(2017, 4, 16);

        public static void Run()
        {
            string directory = Path.Combine(Path.GetTempPath(), "es2027-career-april-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = (string)typeof(LegacyPlayerCareerInterviewValidation).GetMethod("WriteWonWeekend", Static)
                    .Invoke(null, new object[] { directory });
                VerifyStreamChoices(path);
                object career = Load(path);
                Reach(career, April16.AddDays(9), "AprilLiveDecision", path);
                string livestream = File.ReadAllText(path);
                int oldFans = Read<int>(career, "CareerFans");
                float oldExperience = (float)Call(career, "AccumulatedExperience", 0);
                int salary = Read<int>(career, "CareerSalary");

                Do(career, "Advance", 0);
                Reach(career, April16.AddDays(9), "CareerCalendarTransition", path);
                Require(Read<int>(career, "CareerFans") == oldFans &&
                    Mathf.Approximately((float)Call(career, "AccumulatedExperience", 0), oldExperience + 40),
                    "Declining the 25 April livestream must give only the original 40 experience.");

                File.WriteAllText(path, livestream);
                career = Load(path);
                Do(career, "Advance", 1);
                for (int round = 0; round < 3; round++)
                {
                    Reach(career, April16.AddDays(9), "AprilLivePerformance", path);
                    Require(Read<string[]>(Read<object>(career, "Node"), "choices").Length == 6,
                        "The original livestream must present all six performances.");
                    Do(career, "Advance", 0);
                    career = Load(path);
                }
                Reach(career, April16.AddDays(9), "CareerCalendarTransition", path);
                Require(Read<int>(career, "CareerFans") == oldFans + 120 && Read<int>(career, "CareerSalary") == salary &&
                    Mathf.Approximately((float)Call(career, "AccumulatedExperience", 0), oldExperience),
                    "Three original safe broadcasts must give 120 fans and leave the previously paid salary unchanged.");

                Reach(career, April16.AddDays(13), "PracticeLineup", path);
                Require(Read<string>(Read<object>(career, "ActivePracticeOpponent"), "name") == "CrazyPink",
                    "The 29 April mandatory match must use the real CrazyPink roster.");
                // Rule 9 now wins the former loss fixture. Exercise both outcomes from this same pre-match save.
                string beforeMatch = File.ReadAllText(path);
                VerifyNativeResult(career, path, 1, won: true);
                File.WriteAllText(path, beforeMatch);
                VerifyNativeResult(Load(path), path, 2, won: false);
                VerifyGrownVictory(path);
                Debug.Log("April player career passed. Original daily training, livestream, CrazyPink, and next date reloaded.");
            }
            finally
            {
                foreach (string file in Directory.GetFiles(directory))
                    File.Delete(file);
                Directory.Delete(directory);
            }
        }

        private static void VerifyStreamChoices(string path)
        {
            string start = File.ReadAllText(path);
            var random = UnityEngine.Random.state;
            try
            {
                object career = Load(path);
                DateTime live = April16.AddDays(9);
                int shifts = 0;
                ReachWithVisits(career, live, "AprilLiveDecision", path, () =>
                {
                    if (!Read<bool>(career, "IsNoonFreeTime"))
                        return false;
                    // The qualifier may leave stress capped. Nap after the shifts so the
                    // failed broadcast can award all 20 points through normal settlement.
                    if (shifts == 3)
                    {
                        Do(career, "TryBeginDormActivity", false);
                        return true;
                    }
                    // Help at the barbecue and accept the owner's gift. Each shift earns 10 Labour.
                    Do(career, "TryStartOuting", 7, false);
                    for (int step = 0; step < 40 && Read<bool>(career, "InOuting"); step++)
                        Do(career, "Advance", Node(career, "id") == "calendar:outing:7:0:10" ? 1 : 0);
                    shifts++;
                    Require((int)Call(Load(path), "OutingTrait", 4) == shifts * 10, "Reload the earned Labour.");
                    return true;
                });
                Require(shifts == 3 && (int)Call(career, "OutingTrait", 0) < 30, "Only Labour should qualify here.");
                Do(career, "Advance", 1);
                int fans = Read<int>(career, "CareerFans");
                float stress = Read<float>(career, "Stress");
                Require(stress + 20 <= Read<float>(career, "StressLimit"),
                    $"Expected room for the failed performance after naps, got {stress}/{Read<float>(career, "StressLimit")}.");
                foreach (var (choice, probe, node, gain, pressure) in new[]
                {
                    (5, 41, "177", 100, 0), (1, 40, "101", 100, 0), (1, 41, "119", 0, 20)
                })
                {
                    Reach(career, live, "AprilLivePerformance", path);
                    int seed = Enumerable.Range(1, 4096).First(value =>
                    {
                        UnityEngine.Random.InitState(value);
                        UnityEngine.Random.Range(1, 6);
                        return UnityEngine.Random.Range(1, 101) == probe;
                    });
                    UnityEngine.Random.InitState(seed);
                    UnityEngine.Random.Range(1, 6);
                    if (choice != 5)
                        UnityEngine.Random.Range(1, 101);
                    var expected = UnityEngine.Random.state;
                    UnityEngine.Random.InitState(seed);
                    Do(career, "Advance", choice);
                    Require(UnityEngine.Random.state.Equals(expected), "Roll for an unmet requirement only.");
                    career = Load(path);
                    Require(Node(career, "id") == "april:live:" + node && Read<int>(career, "CareerFans") == fans &&
                        Mathf.Approximately(Read<float>(career, "Stress"), stress), "Do not settle an unanswered receipt.");
                    Reach(career, live, "AprilLiveFinishRound", path);
                    career = Load(path);
                    fans += gain;
                    stress += pressure;
                    Require(Read<int>(career, "CareerFans") == fans && Mathf.Approximately(Read<float>(career, "Stress"), stress),
                        "Settle the broadcast once at the original 40/41 boundary.");
                }
                // A pre-fix save could have rolled 41 even with level-one Labour.
                // Reuse the actual failed third round, changing only the selected topic.
                var saved = Read<object>(career, "current");
                var rounds = Read<Array>(Read<object>(saved, "april"), "streamChoices");
                object last = rounds.GetValue(2);
                Require(Read<int>(rounds.GetValue(0), "roll") == 0 && Read<int>(last, "roll") == 41,
                    "Keep unrolled and rolled performances distinct.");
                last.GetType().GetField("choice").SetValue(last, 5);
                rounds.SetValue(last, 2);
                File.WriteAllText(path, JsonUtility.ToJson(saved));
                career = Load(path);
                Require(Read<int>(career, "CareerFans") == fans && Mathf.Approximately(Read<float>(career, "Stress"), stress),
                    "An old failed roll must not become a guaranteed win on reload.");
                Debug.Log("Career livestream passed: three barbecue shifts, Labour 30, rolls 40/41 and legacy loss.");
            }
            finally
            {
                UnityEngine.Random.state = random;
                File.WriteAllText(path, start);
            }
        }

        private static int PreparePreliminary(object career, int randomState = 1)
        {
            Do(career, "ConfirmPracticeLineup");
            Do(career, "EnterPracticeTutorial");
            Do(career, "BeginPracticeDraft", 1729);
            for (int turn = 0; turn < 16; turn++)
                Do(career, "AdvancePracticeDraft");
            UnityEngine.Random.InitState(randomState);
            for (int step = 0; step < 3; step++)
                Do(career, "AdvancePracticePreparation");
            return (int)Call(career, "PreparePracticeSimulationSeed");
        }

        private static void VerifyNativeResult(object career, string path, int randomState, bool won)
        {
            int seed = PreparePreliminary(career, randomState);
            career = Load(path);
            var match = Qualifier.GetMethod("OpenMatch", Static).Invoke(null, new[] { career, (object)seed });
            Require(Read<LegacyOpeningMobaMatchInput>(match, "Input").Opponent.Starters
                .Select(p => p.MemberId).SequenceEqual(Enumerable.Range(9002001, 5).Select(id => -id)),
                "CrazyPink's original five roles must reach the native BO1.");
            var (encounters, _, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(match);
            var result = Read<LegacyMobaMatchClock.Finish>(match, "Result");
            Debug.Log($"CrazyPink original lineup, seed {seed}, side {result.WinnerSide}, {result.Reason}, " +
                $"{encounters.Count} encounters, tick {Read<int>(match, "TickCount")}.");
            Require(result.WinnerSide == (won ? 0 : 1) && encounters.Count > 0,
                $"The unmodified CrazyPink matchup must finish its witnessed {(won ? "win" : "loss")} through native chess.");
            int money = Read<int>(career, "Money");
            Do(career, "RecordPracticeResult", match);
            if (won)
            {
                CheckWinnerContinuation(path, money);
                return;
            }
            career = Load(path);
            Require(Node(career, "id") == "april:prelim:loss:2" && Read<int>(career, "Money") == money &&
                Read<string>(career, "QualifierTitle") == "城市16强",
                "The actual loss must save the original round title and take the source ending without payout.");
            Reach(career, April16.AddDays(13), "QualifierEndingOptions", path);
            Do(career, "TryRetryQualifier");
            career = Load(path);
            Require(Node(career, "id") == "april:prelim:morning:6" && Read<bool>(career, "QualifiedForPreliminaries") &&
                Read<string>(career, "QualifierTitle") != "城市16强",
                "Retry must restore the 29 April pre-match story and retain the earned FFG qualification.");
            Debug.Log($"29 April CrazyPink native loss (original lineup), seed {seed}, {encounters.Count} encounters.");
        }

        private static void VerifyGrownVictory(string path)
        {
            var (receipt, money) = LegacyPlayerCareerLiveValidation.CaptureReleaseAprilVictory();
            File.Copy(receipt, path, true);
            CheckWinnerContinuation(path, money);
            Debug.Log("CrazyPink live victory: restored growth route, payout, dinner and April 30 reloaded.");
        }

        private static void VerifyLiveVictory(object career, string path)
        {
            var checkpoint = Read<object>(career, "current");
            bool release = Read<int>(checkpoint, "rosterVersion") != 0;
            int money = Read<int>(career, "Money");
            if (release)
            {
                var team = (System.Collections.Generic.IEnumerable<int>)Call(career, "TeamMembers");
                int position = Array.IndexOf(team.ToArray(), 0);
                if (position != 2)
                    Do(career, "SwapPracticeLineup", position, 2);
            }
            int seed = LegacyPlayerCareerLiveValidation.Prepare(career, release ? 5 : 15, true,
                release ? new[] { 8, 12, 9 } : null, prefer28: release);
            career = Load(path);
            var match = Qualifier.GetMethod("OpenMatch", Static).Invoke(null, new[] { career, (object)seed });
            LegacyCareerPracticeMatchValidation.ResolveMatch(match, focusFire: true);
            var finish = Read<LegacyMobaMatchClock.Finish>(match, "Result");
            Require(finish.WinnerSide == 0 && finish.Reason == LegacyMobaMatchClock.EndReason.NexusDestroyed,
                "The selected CrazyPink checkpoint needs a witnessed Live win; capture a new input or use an archived win with its receipt.");
            Do(career, "RecordPracticeResult", match);
            CheckWinnerContinuation(path, money);
        }

        private static void VerifyWinningReceipt(object career, string path)
        {
            PreparePreliminary(career);
            int money = Read<int>(career, "Money");
            object checkpoint = Read<object>(career, "current");
            // Reuse the native FFG terminal record to exercise the April 29 winner receipt
            // and checkpoint checks. This does not claim an original CrazyPink victory.
            object earlierWin = Read<object>(Read<object>(checkpoint, "qualifier"), "result");
            checkpoint.GetType().GetField("practiceResult", Instance).SetValue(checkpoint, earlierWin);
            checkpoint.GetType().GetField("node", Instance).SetValue(checkpoint, "april:prelim:result");
            File.WriteAllText(path, JsonUtility.ToJson(checkpoint));
            CheckWinnerContinuation(path, money);
            Debug.Log("29 April continuation from the FFG receipt fixture.");
        }

        private static void CheckWinnerContinuation(string path, int money)
        {
            var career = Load(path);
            Require(Read<int>(career, "PracticeMoneyReward") == 500 && Read<int>(career, "Money") == money,
                "The valid winner receipt must show the original 500G without paying before confirmation.");
            Do(career, "ConfirmPracticeResult");
            career = Load(path);
            Require(Read<int>(career, "Money") == money + 500 && Read<string>(career, "QualifierTitle") == "城市16强" &&
                !(bool)Call(career, "ConfirmPracticeResult"), "The winner receipt must save the original round title and settle exactly once.");
            Reach(career, April16.AddDays(14), "CareerCalendarTransition", path);
            Require(Read<int>(career, "Money") == money + 500 &&
                new[] { 17, 18, 21 }.Sum(member => (int)Call(career, "AprilCompanionRelation", member)) == 20,
                "The source dinner decision must save one 20-point relationship change and retain the payout.");
            career = Load(path);
            Require(Read<DateTime>(career, "Date") == April16.AddDays(14) && Read<int>(career, "Money") == money + 500,
                "The next day's checkpoint must reload after the dinner.");
        }

        public static void RunCapacity()
        {
            string directory = Path.Combine(Path.GetTempPath(), "es2027-career-slots-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = (string)typeof(LegacyPlayerCareerInterviewValidation).GetMethod("WriteWonWeekend", Static)
                    .Invoke(null, new object[] { directory });
                object career = Load(path);
                Require(Read<int>(career, "ResearchCapacity") == 5, "No expansion before the first rank reward.");
                DateTime lastVisit = default;
                int level = 0;
                ReachWithVisits(career, April16.AddDays(12), "ThirdEveningFree", path, Visit);
                Require(level == 4 && Read<int>(Load(path), "ResearchCapacity") == 6,
                    $"The fourth relationship rank must unlock one extra skill slot. Last level: {level}.");
                var attacks = ((System.Collections.IEnumerable)Call(career, "ResearchAttacks", 5, 0))
                    .Cast<object>().Select(attack => Read<int>(attack, "id")).ToArray();
                int Count() => ((System.Collections.IEnumerable)Read<object>(career, "ResearchDraftSkills")).Cast<object>().Count();
                int FreePoints() => (int)Call(career, "HeroUnderstanding", 5);
                int initial = Count(), knowledge = FreePoints();
                Require(initial is > 0 and <= 5 && attacks.Length > 0 && knowledge >= (6 - initial) * 10,
                    $"Expected enough morning practice for the sixth slot, got {initial} skills, {knowledge} points.");
                for (int index = initial; index < 6; index++)
                {
                    int attack = attacks[(index - initial) / 2 % attacks.Length];
                    int effect = index % 2 == 0 ? 40409011 : 40409013;
                    Require(Call(career, "ResearchBlock", 5, 0, 1, attack, effect) == null,
                        $"Available skill {index + 1} for hero 5 should be usable.");
                    Do(career, "TryStartResearch", 5, 0, 1, attack, effect);
                    career = Load(path);
                    Require(Count() == index + 1 && FreePoints() == knowledge - (index + 1 - initial) * 10,
                        "The pending skill should occupy one slot and deduct knowledge once.");
                    Do(career, "TryConfirmResearch");
                    career = Load(path);
                }
                string full = File.ReadAllText(path);
                Require(Count() == 6 && !(bool)Call(career, "TryStartResearch", 5, 0, 1, attacks[0], 40409011) &&
                    File.ReadAllText(path) == full, "A seventh skill must not overwrite the sixth or spend more knowledge.");
                string sample = Environment.GetEnvironmentVariable("ES2027_CAPACITY_SAMPLE");
                if (!string.IsNullOrEmpty(sample)) File.Copy(path, sample);
                Debug.Log($"Career skills {initial} -> 6. Knowledge {knowledge} -> {FreePoints()}.");
                Debug.Log("Original relationship skill capacity passed.");

                bool Visit()
                {
                    DateTime today = Read<DateTime>(career, "Date");
                    if (level >= 4 || today == lastVisit || !Read<bool>(career, "CanVisitFreeTime") ||
                        !Read<bool>(career, "IsNoonFreeTime"))
                        return false;
                    lastVisit = today;
                    if ((bool)Call(career, "TryStartNpcAppointment")) Finish();
                    if (!(bool)Call(career, "TryStartNpc", 2, 17)) return false;
                    Finish();
                    Debug.Log($"Career visit {today:MM/dd} rank {level} capacity {Read<int>(career, "ResearchCapacity")}.");
                    return true;
                }

                void Finish()
                {
                    for (int step = 0; Read<bool>(career, "InNpcDialogue"); step++)
                    {
                        Require(step < 160, "The authored conversation must finish.");
                        int earned = Read<int>(career, "PendingRelationshipLevel");
                        if (earned > 0)
                        {
                            Require(earned == level + 1, "Only one rank per reward.");
                            level = earned;
                            var saved = Load(path);
                            Require(Read<int>(saved, "PendingRelationshipLevel") == earned &&
                                Read<int>(saved, "ResearchCapacity") == (level < 4 ? 5 : 6),
                                "Reloading an unacknowledged reward must not grant another slot.");
                        }
                        Do(career, "Advance", 0);
                    }
                }
            }
            finally
            {
                foreach (string file in Directory.GetFiles(directory)) File.Delete(file);
                Directory.Delete(directory);
            }
        }

        internal static void Reach(object career, DateTime day, string destination, string path) =>
            ReachWithVisits(career, day, destination, path, null);

        private static void ReachWithVisits(object career, DateTime day, string destination, string path, Func<bool> visit)
        {
            for (int step = 0; step < 640; step++)
            {
                if (LegacyPlayerCareerAbilityAllocationValidation.DismissSettlementAllocation(career))
                    continue;
                DateTime date = Read<DateTime>(career, "Date");
                string action = Node(career, "action"), id = Node(career, "id");
                if (date == day && action == destination)
                    return;
                if (visit?.Invoke() == true)
                    continue;
                switch (action)
                {
                    case "CareerCalendarTransition": Do(career, "TryContinueCareerCalendarTransition"); break;
                    case "TrainingPlan": Do(career, "ChooseTrainingPlan", 10001); break;
                    case "TrainingHero": Do(career, "ChooseTrainingHero", 5); break;
                    case "TrainingResult":
                        float before = (float)Call(career, "AccumulatedExperience", 0);
                        Do(career, "SettleTraining");
                        // The last dialogue option also gives the player the April 12 and 14 bonus.
                        float expected = date.Day is 12 or 14 or 20 or 24 or 27 ? 7.2f : 4f;
                        Require(Mathf.Approximately((float)Call(career, "AccumulatedExperience", 0) - before, expected),
                            $"{date:MM/dd} must settle the correct authored training experience.");
                        break;
                    case "ThirdEveningFree": Do(career, "TryAdvanceEveningCalendar"); break;
                    default:
                        int choice = id == "april:prelim:meal:20" ? 1 : 0;
                        var choices = Read<string[]>(Read<object>(career, "Node"), "choices");
                        if (choices is { Length: > 0 } && id.Contains(":exercise:", StringComparison.Ordinal))
                            choice = choices.Length - 1;
                        Do(career, "Advance", choice);
                        break;
                }
                object reloaded = Load(path);
                Require(Node(career, "id") == Node(reloaded, "id"), "Every original step must reload at its saved node.");
            }
            throw new InvalidOperationException($"Could not reach {day:MM/dd} {destination} from {Node(career, "id")}.");
        }

        private static object Load(string path)
        {
            try { return Qualifier.GetMethod("Load", Static).Invoke(null, new object[] { path }); }
            catch (TargetInvocationException error)
            {
                throw new InvalidOperationException($"April checkpoint {UnityEngine.JsonUtility.FromJson<NodeMarker>(File.ReadAllText(path)).node} did not reload.", error);
            }
        }

        [Serializable]
        private sealed class NodeMarker { public string node; }

        private static string Node(object career, string member) => Read<string>(Read<object>(career, "Node"), member);

        private static T Read<T>(object target, string name) => (T)(target.GetType().GetProperty(name, Instance) is { } property
            ? property.GetValue(target) : target.GetType().GetField(name, Instance).GetValue(target));

        private static object Call(object target, string name, params object[] args) =>
            target.GetType().GetMethods(Instance).Single(method => method.Name == name && method.GetParameters().Length == args.Length)
                .Invoke(target, args);

        private static void Do(object target, string name, params object[] args) =>
            Require((bool)Call(target, name, args), $"{name} failed at {Node(target, "id")}.");

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
