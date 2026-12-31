using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEditor;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyPlayerCareerEveningPracticeValidation
    {
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags Statics = BindingFlags.Static | BindingFlags.NonPublic;
        private static readonly Type Career = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyPlayerCareer", true);
        private static readonly Type Save = Career.GetNestedType("Checkpoint", BindingFlags.NonPublic);
        private static readonly Type Store = Career.Assembly.GetType("ESportsClub.Club.LegacyPlayerCareerStore", true);
        private static readonly Type Match = Career.Assembly.GetType("ESportsClub.Simulation.LegacyCareerPracticeMatch", true);

        public static void Run() => Run(false);
        public static void RunMixed()
        {
            var allowed = Career.GetMethod("HasLadderStressCapacity", Statics);
            var save = JsonUtility.FromJson(LegacyCareerPracticeMatchValidation.PracticeFixture(1, false), Save);
            bool Allows(float stress) => (bool)allowed.Invoke(null, new[] { save, (object)stress });
            Require(Allows(42f) && Allows(80f) && !Allows(81f), "Only stress above 80 should block a ten-point ladder charge.");
            Run(true);
        }

        private static void Run(bool mixed)
        {
            string directory = Path.Combine(Path.GetTempPath(), "es2027-evening-practice-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            object store = Store.GetMethod("New", Statics).Invoke(null, new object[] { directory });
            string path = Path.Combine(directory, (string)Field(store, "FileName"));
            var random = UnityEngine.Random.state;
            UnityEngine.Random.InitState(3025);
            try
            {
                var opening = JsonUtility.FromJson(LegacyCareerPracticeMatchValidation.PracticeFixture(1, false), Save);
                File.WriteAllText(path, JsonUtility.ToJson(opening));
                var career = Reopen();
                Play(career, 100);
                Require(Call<bool>(career, "ConfirmPracticeResult"), "The actual first practice must confirm.");
                var checkpoint = JsonUtility.FromJson(File.ReadAllText(path), Save);
                object training = Field(checkpoint, "training");
                object unlocks = Field(checkpoint, "thirdEvening");
                Set(unlocks, "unlocked", true);
                Set(checkpoint, "thirdEvening", unlocks);
                Set(checkpoint, "morningTraining", training);
                Set(checkpoint, "node", "evening3:free");
                File.WriteAllText(path, JsonUtility.ToJson(checkpoint));

                career = Reopen();
                int openingMoney = (int)Property(career, "Money");
                float openingExperience = Call<float>(career, "AccumulatedExperience", 0);
                Require(!Call<bool>(career, "SelectPracticeOpponent", 104), "Unregistered opposition must remain unavailable.");

                if (mixed)
                {
                    career = Reopen();
                    FinishLadder(ref career);
                }
                Require(Call<bool>(career, "SelectPracticeOpponent", 101), "Select a practice team to configure the player lists.");
                int[] squad = CheckBenchPriorities(career, Reopen);
                Require(Call<bool>(Reopen(), "CancelEveningPractice") && !(bool)Property(Reopen(), "IsEveningPractice"),
                    "The late pregame must be cancellable after reload, with the original Gaint practice restored.");
                bool verifiedFirstWin = false, verifiedRepeatWin = false;
                int games = 0;
                foreach (int opponent in new[] { 101, 102, 103, 101, 101 })
                {
                    career = Reopen();
                    if (games > 0)
                        AdvanceNight(ref career);
                    bool previouslyDefeated = Call<bool>(career, "HasDefeatedEveningTeam", opponent);
                    Require(Call<bool>(career, "SelectPracticeOpponent", opponent), "An authored team must be selectable.");
                    career = Reopen();
                    CheckPriorities(career, squad, games == 0 ? "CustomAuto" : "FullAuto");
                    Require(Call<bool>(career, "ConfirmPracticeLineup") &&
                        Call<bool>(career, "SetPracticeDraftMode", Enum.Parse(Property(career, "PreferredDraftMode").GetType(), "FullAuto")) &&
                        Call<bool>(career, "EnterPracticeTutorial") &&
                        Call<bool>(career, "BeginPracticeDraft", 1729), "The original lineup and deliberate draft must open.");
                    for (int turn = 0; turn < 16; turn++)
                    {
                        if (turn == 8)
                            career = Reopen();
                        Require(Call<bool>(career, "AdvancePracticeDraft"), "Each authored ban and pick must commit.");
                    }
                    for (int step = 0; step < 3; step++)
                    {
                        if (step == 2 && games >= 3)
                            UnityEngine.Random.InitState(games == 3 ? 3601 : 3602);
                        Require(Call<bool>(career, "AdvancePracticePreparation"), "Each original pregame page must confirm.");
                    }
                    int seed = Call<int>(career, "PreparePracticeSimulationSeed");
                    career = Reopen();
                    object setup = Property(career, "PracticeChessSetup");
                    Require(Call<int>(career, "PreparePracticeSimulationSeed") == seed &&
                        (int)Property(setup, "OpponentId") == opponent && Items(Property(setup, "Red"))
                            .Select(member => (int)Property(member, "MemberId"))
                            .SequenceEqual(Enumerable.Range(1001001 + (opponent - 101) * 1000, 5).Select(id => -id)),
                        "The active opponent and exact original five stable IDs must survive reload.");
                    int before = (int)Property(career, "Money");
                    float beforeExp = Call<float>(career, "AccumulatedExperience", 0);
                    int stamina = (int)Property(career, "Stamina");
                    var finish = Play(career, opponent);
                    float finalStress = (float)Field(Property(career, "CurrentPracticeResult"), "playerStress");
                    bool won = finish.WinnerSide == 0;
                    float experience = Call<float>(career, "PracticeExperienceReward", 0);
                    Require(Mathf.Approximately(experience, (won ? 5f : 2f) * 1.21f),
                        "An eligible starter earns the original level-three opposition XP.");
                    int rewardHero = (int)Property(career, "PracticeRewardHero");
                    int understanding = Call<int>(career, "HeroUnderstanding", rewardHero);
                    string pending = File.ReadAllText(path);
                    career = Reopen();
                    object[] rewards = Items(Property(career, "PendingPracticeFirstWinRewards"));
                    Require(pending == File.ReadAllText(path) && (int)Property(career, "Money") == before &&
                        Call<float>(career, "AccumulatedExperience", 0) == beforeExp &&
                        rewards.Length == (won && !previouslyDefeated ? 2 : 0),
                        "A pending win or loss must reopen with the actual authored first-win prizes and zero credited payout.");
                    Require(Call<bool>(career, "ConfirmPracticeResult") && !Call<bool>(career, "ConfirmPracticeResult"),
                        "Only the first confirmation may settle a recorded practice result.");
                    career = Reopen();
                    LegacyPlayerCareerAbilityAllocationValidation.DismissSettlementAllocation(career);
                    games++;
                    Require(!(bool)Property(career, "IsEveningPractice") && (int)Property(career, "CompletedEveningPracticeCount") == games &&
                        (int)Property(career, "DailyPracticeRemaining") == 0 &&
                        (int)Field(Property(career, "ActivePracticeOpponent"), "id") == 100 &&
                        (int)Property(career, "Money") == before + (won ? 100 : 0) &&
                        Mathf.Approximately(Call<float>(career, "AccumulatedExperience", 0), beforeExp + experience) &&
                        Call<int>(career, "HeroUnderstanding", rewardHero) == understanding + (won ? 1 : 0) &&
                        Call<bool>(career, "HasDefeatedEveningTeam", opponent) == (won || previouslyDefeated),
                        "The completed temporary slot must retain cash, XP, specific understanding, first-win state, and Gaint exactly once.");
                    if (mixed)
                        Require((int)Property(career, "LadderSpentStamina") == 10 &&
                            (int)Property(career, "Stamina") == stamina && Mathf.Approximately((float)Property(career, "Stress"), finalStress),
                            "The practice result must retain the already-played ladder stamina and its exact match pressure without reapplying ladder stress.");
                    verifiedFirstWin |= won && !previouslyDefeated;
                    verifiedRepeatWin |= won && previouslyDefeated;
                    Require(Items(Property(career, "EarnedEveningPracticeSkillLevels")).Length ==
                        new[] { 101, 102, 103 }.Count(id => Call<bool>(career, "HasDefeatedEveningTeam", id)) * 2,
                        "First wins must unlock each of the authored common mastery levels exactly once.");
                    Debug.Log($"{(DateTime)Property(career, "Date"):M/d} practice team {opponent}, seed {seed}, winner side {finish.WinnerSide}, first-win rewards {rewards.Length}.");
                    if (mixed || games >= 3 && verifiedRepeatWin)
                        break;
                }
                if (!mixed)
                    Require(verifiedFirstWin && verifiedRepeatWin && (int)Property(career, "Money") > openingMoney &&
                        Call<float>(career, "AccumulatedExperience", 0) > openingExperience,
                        "The real match test must verify a first-win payout and a subsequent win without duplicate prizes.");
                if (mixed)
                {
                    AdvanceNight(ref career);
                    object blocker = Property(career, "LadderStartBlock");
                    if (blocker == null)
                        FinishLadder(ref career);
                    else
                        Require((float)Property(career, "Stress") + 10f > 90f &&
                            !Call<bool>(career, "TrySelectLadderHero", 28, 183), "Only the real pressure limit may stop the next ladder.");
                    Debug.Log("April 10 mixed ladder and practice: real boards, pending source costs, mid-draft reload, practice pressure, and persistent ladder history passed.");
                    Debug.Log("Ladder stress 42/80/81 and mixed match reload passed.");
                }
                if (!mixed)
                    Debug.Log("April 10 evening practice: all three original lineups, real live wins and losses, draft and receipt reload, cash/XP/first win, and the original opening save passed.");
            }
            finally
            {
                UnityEngine.Random.state = random;
                foreach (string file in Directory.GetFiles(directory))
                    File.Delete(file);
                Directory.Delete(directory);
            }
            if (Application.isBatchMode)
                EditorApplication.Exit(0);

            object Reopen() => Career.GetConstructors(Members).Single().Invoke(new[] { store, Call<object>(store, "Load") });

            void AdvanceNight(ref object current)
            {
                Require(Call<bool>(current, "TryAdvanceEveningCalendar"), "An exhausted evening must continue to the next authored day.");
                current = Reopen();
                Require(Call<bool>(current, "TryContinueCareerCalendarTransition"), "The next-day transition must open the actual morning.");
                AdvanceUntil(current, "TrainingPlan");
                Require(Call<bool>(current, "ChooseTrainingPlan", 10001) && Call<bool>(current, "ChooseTrainingHero", 28),
                    "The authored common training must be available.");
                AdvanceUntil(current, "TrainingResult");
                Require(Call<bool>(current, "SettleTraining"), "Each morning's own training receipt must confirm.");
                AdvanceUntil(current, "CareerCalendarTransition");
                Require(Call<bool>(current, "TryContinueCareerCalendarTransition") && Call<bool>(current, "Advance", 0) &&
                    Call<bool>(current, "TryContinueCareerCalendarTransition"), "The afternoon must continue to the original evening availability.");
                current = Reopen();
                Require((int)Property(current, "DailyPracticeRemaining") == 1, "The daily friendly allowance must refresh after advancing the date.");
            }

            void AdvanceUntil(object current, string action)
            {
                int lines = 0;
                while ((string)Field(Property(current, "Node"), "action") != action)
                    Require(++lines <= 30 && (LegacyPlayerCareerAbilityAllocationValidation.DismissSettlementAllocation(current) ||
                        Call<bool>(current, "Advance", 0)), "Authored schedule did not reach " + action);
            }

            void FinishLadder(ref object current)
            {
                float stress = (float)Property(current, "Stress");
                float exp = Call<float>(current, "AccumulatedExperience", 0);
                int stamina = (int)Property(current, "Stamina");
                int understanding = Call<int>(current, "HeroUnderstanding", 28);
                Require(Call<bool>(current, "TrySelectLadderHero", 28, 183) &&
                    !Call<bool>(current, "SelectPracticeOpponent", 101),
                    "Preparing a real ladder board must prevent opening a second match simultaneously.");
                current = Reopen();
                object automatic = Enum.Parse(Career.GetNestedType("LadderControl", BindingFlags.NonPublic), "Automatic");
                object board = Call<object>(current, "TryStartLadderBoard", automatic);
                Require(board is LegacyCareerChessBoard, "A legal ladder attempt must create the original combat board.");
                var outcome = typeof(LegacyCareerPracticeMatchValidation).GetMethod("ResolveAiBoard", Statics).Invoke(null, new[] { board });
                Require(outcome != null && Call<bool>(current, "TryRecordLadderResult", board), "The actual ladder board must finish.");
                current = Reopen();
                var result = Property(current, "PendingLadderResult");
                var battle = (LegacyCareerChessOutcome)outcome;
                Require((bool)Property(current, "PendingLadderRetreat") == battle.AttackerEscaped &&
                    (int)Field(result, "winnerSide") == battle.WinnerSide,
                    "An AI withdrawal must reload with the actual victor and reason.");
                Debug.Log($"Automatic ladder winner={battle.WinnerSide} retreat={battle.AttackerEscaped}.");
                Require((int)Property(current, "Stamina") == stamina - 10 &&
                    Mathf.Approximately((float)Property(current, "Stress"), stress + 10f) &&
                    Call<float>(current, "AccumulatedExperience", 0) == exp &&
                    Call<bool>(current, "TryConfirmLadderResult"), "Ladder costs must appear exactly once before reward confirmation.");
                current = Reopen();
                LegacyPlayerCareerAbilityAllocationValidation.DismissSettlementAllocation(current);
                Require((int)Property(current, "Stamina") == stamina - 10 &&
                    Mathf.Approximately((float)Property(current, "Stress"), stress + 10f) &&
                    Mathf.Approximately(Call<float>(current, "AccumulatedExperience", 0), exp + (float)Field(result, "experience")) &&
                    Call<int>(current, "HeroUnderstanding", 28) == understanding + (int)Field(result, "understanding"),
                    "Confirmed ladder progression must survive the same temporary career slot.");
            }
        }

        private static LegacyMobaMatchClock.Finish Play(object career, int opponent)
        {
            int seed = Call<int>(career, "PreparePracticeSimulationSeed");
            var match = Activator.CreateInstance(Match, Members, null, new object[] { career, seed }, null);
            var input = (LegacyOpeningMobaMatchInput)Property(match, "Input");
            var (events, _, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(match);
            var result = (LegacyMobaMatchClock.Finish)Property(match, "Result");
            Require(input.Opponent.TeamId == opponent && events.Count > 0 &&
                Call<bool>(career, "RecordPracticeResult", match) && !Call<bool>(career, "RecordPracticeResult", match),
                "Real simulation combat must produce, bind and record one terminal result.");
            return result;
        }

        private static int[] CheckBenchPriorities(object career, Func<object> reload)
        {
            var squad = Items(Call<object>(career, "TeamMembers")).Cast<int>().ToArray();
            var mode = Enum.Parse(Property(career, "PreferredDraftMode").GetType(), "CustomAuto");
            Require(squad.Length == 6 && Call<bool>(career, "ConfirmPracticeLineup") &&
                Call<bool>(career, "SetPracticeDraftMode", mode) &&
                Call<bool>(career, "SavePracticeBans", new[] { 8, 7 }), "Set two bans in custom auto.");
            for (int slot = 0; slot < 5; slot++)
                Require(Call<bool>(career, "SavePracticePicks", squad[slot], new[] { slot + 1 }),
                    "Set a distinct pick for each starter.");
            for (int slot = 0; slot < 5; slot++)
            {
                Require(Call<bool>(career, "ReopenPracticeLineup") && Call<bool>(career, "SwapPracticeLineup", slot, 5) &&
                    Call<bool>(career, "ConfirmPracticeLineup"), "Bring the reserve into a new position.");
                career = reload();
                Require(!Call<bool>(career, "SavePracticePicks", squad[slot], new[] { 6 }) &&
                    !Call<bool>(career, "SavePracticePicks", 999999, new[] { 6 }),
                    "A benched or unknown player cannot change the starting five's picks.");
                if (slot == 0)
                    Require(Call<bool>(career, "SavePracticePicks", squad[5], new[] { 6 }), "The sixth player owns a separate list.");
                CheckPriorities(reload(), squad, "CustomAuto");
                Require(Call<bool>(career, "ReopenPracticeLineup") && Call<bool>(career, "SwapPracticeLineup", slot, 5) &&
                    Call<bool>(career, "ConfirmPracticeLineup"), "Restore the original five.");
                career = reload();
                CheckPriorities(career, squad, "CustomAuto");
            }
            Debug.Log("Career BP retained all six pick lists across five bench swaps, returns and reloads.");
            return squad;
        }

        private static void CheckPriorities(object career, int[] squad, string mode)
        {
            Require(Property(career, "PreferredDraftMode").ToString() == mode &&
                Items(Property(career, "PracticeBans")).Cast<int>().SequenceEqual(new[] { 8, 7 }),
                "The pre-match mode and bans must survive the bench, cancellation and a completed practice.");
            for (int i = 0; i < squad.Length; i++)
                Require(Items(Call<object>(career, "PracticePicks", squad[i])).Cast<int>().SequenceEqual(new[] { i + 1 }),
                    $"Keep the original owner's pick at index {i}.");
        }

        private static T Call<T>(object target, string name, params object[] args) =>
            (T)target.GetType().GetMethods(Members).Single(method => method.Name == name && method.GetParameters().Length == args.Length).Invoke(target, args);
        private static object Property(object target, string name) => target.GetType().GetProperty(name, Members).GetValue(target);
        private static object Field(object target, string name) => target.GetType().GetField(name, Members).GetValue(target);
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, Members).SetValue(target, value);
        private static object[] Items(object table) => ((IEnumerable)table).Cast<object>().ToArray();
        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
