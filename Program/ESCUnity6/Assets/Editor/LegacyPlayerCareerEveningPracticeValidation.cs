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

        public static void Run()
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
                Require(Call<bool>(career, "SelectPracticeOpponent", 101) &&
                    Call<bool>(Reopen(), "CancelEveningPractice") && !(bool)Property(Reopen(), "IsEveningPractice"),
                    "The late pregame must be cancellable after reload, with the original Gaint practice restored.");

                bool verifiedFirstWin = false, verifiedRepeatWin = false;
                int games = 0;
                foreach (int opponent in new[] { 101, 102, 103 }.Concat(Enumerable.Repeat(101, 16)))
                {
                    career = Reopen();
                    bool previouslyDefeated = Call<bool>(career, "HasDefeatedEveningTeam", opponent);
                    Require(Call<bool>(career, "SelectPracticeOpponent", opponent), "An authored team must be selectable.");
                    career = Reopen();
                    Require(Call<bool>(career, "ConfirmPracticeLineup") && Call<bool>(career, "EnterPracticeTutorial") &&
                        Call<bool>(career, "BeginPracticeDraft", 1729), "The original lineup and deliberate draft must open.");
                    for (int turn = 0; turn < 16; turn++)
                    {
                        if (turn == 8)
                            career = Reopen();
                        Require(Call<bool>(career, "AdvancePracticeDraft"), "Each authored ban and pick must commit.");
                    }
                    for (int step = 0; step < 3; step++)
                        Require(Call<bool>(career, "AdvancePracticePreparation"), "Each original pregame page must confirm.");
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
                    var finish = Play(career, opponent);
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
                    games++;
                    Require(!(bool)Property(career, "IsEveningPractice") && (int)Property(career, "CompletedEveningPracticeCount") == games &&
                        (int)Field(Property(career, "ActivePracticeOpponent"), "id") == 100 &&
                        (int)Property(career, "Money") == before + (won ? 100 : 0) &&
                        Mathf.Approximately(Call<float>(career, "AccumulatedExperience", 0), beforeExp + experience) &&
                        Call<int>(career, "HeroUnderstanding", rewardHero) == understanding + (won ? 1 : 0) &&
                        Call<bool>(career, "HasDefeatedEveningTeam", opponent) == (won || previouslyDefeated),
                        "The completed temporary slot must retain cash, XP, specific understanding, first-win state, and Gaint exactly once.");
                    verifiedFirstWin |= won && !previouslyDefeated;
                    verifiedRepeatWin |= won && previouslyDefeated;
                    Require(Items(Property(career, "EarnedEveningPracticeSkillLevels")).Length ==
                        new[] { 101, 102, 103 }.Count(id => Call<bool>(career, "HasDefeatedEveningTeam", id)) * 2,
                        "First wins must unlock each of the authored common mastery levels exactly once.");
                    Debug.Log($"April 10 practice team {opponent}, winner side {finish.WinnerSide}, first-win rewards {rewards.Length}.");
                    if (games >= 3 && verifiedRepeatWin)
                        break;
                }
                Require(verifiedFirstWin && verifiedRepeatWin && (int)Property(career, "Money") > openingMoney &&
                    Call<float>(career, "AccumulatedExperience", 0) > openingExperience,
                    "The real match test must verify a first-win payout and a subsequent win without duplicate prizes.");
                Debug.Log("April 10 evening practice: all three original lineups, real live wins and losses, draft and receipt reload, cash/XP/first win, and the original opening save passed.");
            }
            finally
            {
                UnityEngine.Random.state = random;
                if (File.Exists(path))
                    File.Delete(path);
                if (File.Exists(path + ".lock"))
                    File.Delete(path + ".lock");
                Directory.Delete(directory);
            }
            if (Application.isBatchMode)
                EditorApplication.Exit(0);

            object Reopen() => Career.GetConstructors(Members).Single().Invoke(new[] { store, Call<object>(store, "Load") });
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
