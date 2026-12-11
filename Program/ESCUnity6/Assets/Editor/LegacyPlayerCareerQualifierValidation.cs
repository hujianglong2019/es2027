using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Editor
{
    [InitializeOnLoad]
    public static class LegacyPlayerCareerQualifierValidation
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
        private static readonly Assembly Gameplay = typeof(LegacyOpeningLeague).Assembly;
        private static readonly Type Career = Gameplay.GetType("ESportsClub.Club.LegacyPlayerCareer", true);
        private static readonly Type Store = Gameplay.GetType("ESportsClub.Club.LegacyPlayerCareerStore", true);
        private static readonly Type Match = Gameplay.GetType("ESportsClub.Simulation.LegacyCareerPracticeMatch", true);
        private static readonly DateTime MatchDate = new(2017, 4, 15);
        // The shipped Unity 5 role bundle sets all five FFG players to level three.
        internal const int VictoryDraftSeed = 110656;
        internal const int VictoryRandomState = 64;
        private const int VictorySimulationSeed = 512996334;
        private const int FfgRoleLevel = 3;
        private const int MaximumRewardedLevel = FfgRoleLevel + 5;
        private const float VictoryExperiencePool = 5 * 6.05f;
        private const string ViewTestKey = "ES2027.ValidateCareerQualifierView";
        private static IEnumerator overviewTest;
        private static readonly float[][] FfgAbilities =
        {
            new[] { 6f, 8.4f, 7.2f, 6f, 8.4f },
            new[] { 8.4f, 6f, 6f, 8.4f, 7.2f },
            new[] { 8.4f, 6f, 7.2f, 6f, 8.4f },
            new[] { 6f, 8.4f, 8.4f, 6f, 7.2f },
            new[] { 6f, 6f, 7.2f, 8.4f, 8.4f }
        };

        static LegacyPlayerCareerQualifierValidation() => EditorApplication.playModeStateChanged += state =>
        {
            if (!SessionState.GetBool(ViewTestKey, false))
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                overviewTest = ValidateView();
                EditorApplication.update += StepView;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(ViewTestKey);
                if (Application.isBatchMode)
                    EditorApplication.Exit(SessionState.GetBool(ViewTestKey + ".Failed", false) ? 1 : 0);
            }
        };

        public static void RunOverview()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/LegacyOpeningLeaguePreview.unity");
            SessionState.SetBool(ViewTestKey + ".Failed", false);
            SessionState.SetBool(ViewTestKey, true);
            EditorApplication.EnterPlaymode();
        }

        private static void StepView()
        {
            try
            {
                if (overviewTest.MoveNext())
                    return;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                SessionState.SetBool(ViewTestKey + ".Failed", true);
            }
            EditorApplication.update -= StepView;
            EditorApplication.ExitPlaymode();
        }

        private static IEnumerator ValidateView()
        {
            string directory = NewDirectory();
            var random = UnityEngine.Random.state;
            try
            {
                WriteQualifierSlot(directory, playApril14Friendly: false);
                var host = UnityEngine.Object.FindFirstObjectByType<LegacyOpeningPreview>();
                Call(host, "EnableCareerMenu", directory);
                Call(host, "OpenPlayerCareer");
                yield return null;
                Click("Continue Player Career");
                yield return null;
                Require(host.GetComponentsInChildren<Text>().Any(label => label.text.Contains("FFG")) &&
                    !host.GetComponentsInChildren<Button>().Any(button => button.name == "Return from Player Career Practice Overview"),
                    "The original scheduled FFG overview must show the opponent and offer no cancel.");
                Click("Confirm Player Career Practice Lineup");
                yield return null;
                Require(!host.GetComponentsInChildren<Button>().Any(button => button.name == "Return from Player Career Draft Preferences"),
                    "The mandatory qualifier's BP preferences must offer no cancellation.");
                foreach (string mode in new[] { "Hand", "CustomAuto", "FullAuto" })
                {
                    Click("Set Player Career Draft " + mode);
                    yield return null;
                    Require(!Button("Set Player Career Draft " + mode).IsInteractable(),
                        "The original BP options must respond to actual pointer input.");
                }
                Click("Proceed to Player Career Draft Tutorial");
                yield return null;
                Require(host.GetComponentsInChildren<Button>().Any(button => button.name == "Skip Player Career Draft Tutorial"),
                    "Confirming the original preferences must reach the BP screen before gameplay.");
                Debug.Log("April 15 FFG overview mouse validation passed: real team, no cancel, three BP modes, explicit start.");

                Button Button(string name) => host.GetComponentsInChildren<Button>().Single(button => button.name == name);
                void Click(string name)
                {
                    Canvas.ForceUpdateCanvases();
                    var button = Button(name);
                    Require(button.IsInteractable(), name + " must be available.");
                    var target = (RectTransform)button.transform;
                    var canvas = button.GetComponentInParent<Canvas>();
                    var pointer = new PointerEventData(EventSystem.current)
                    {
                        button = PointerEventData.InputButton.Left,
                        position = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, target.TransformPoint(target.rect.center))
                    };
                    var hits = new List<RaycastResult>();
                    EventSystem.current.RaycastAll(pointer, hits);
                    Require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button,
                        $"A real pointer must hit {name} at {pointer.position} in {Screen.width}x{Screen.height}. " +
                        $"Hits: {string.Join(", ", hits.Take(5).Select(hit => hit.gameObject.name))}.");
                    ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                }
            }
            finally
            {
                UnityEngine.Random.state = random;
                DeleteDirectory(directory);
            }
        }

        public static void Run()
        {
            ValidateOutcome(false);
            ValidateOutcome(true);
            Debug.Log("Original April 15 qualification passed: authored entry, modes, actual FFG lineup, both outcomes, rewards and reload.");
        }

        private static void ValidateOutcome(bool won)
        {
            TestSlot((_, path) =>
            {
                object Reload() => Load(path);
                var career = Reload();
                Require(Read<DateTime>(career, "Date") == MatchDate && Read<bool>(career, "IsQualifierMatch") &&
                    Read<int>(career, "DailyPracticeRemaining") == 1 && Read<int>(career, "CompletedEveningPracticeCount") == (won ? 1 : 0),
                    "The scheduled April 15 FFG match must keep the separate daily friendly allowance.");
                Require(!(bool)Call(career, "CancelEveningPractice") && !(bool)Call(career, "SelectPracticeOpponent", 101),
                    "Mandatory qualification must retain FFG and must not offer friendly cancellation.");
                Do(career, "ConfirmPracticeLineup");
                VerifyDraftMethods(career);
                Do(career, "EnterPracticeTutorial");
                int randomSeed = won ? VictoryRandomState : 1;
                int draftSeed = won ? VictoryDraftSeed : 1729;
                Do(career, "BeginPracticeDraft", draftSeed);
                for (int turn = 0; turn < 16; turn++)
                    Do(career, "AdvancePracticeDraft");
                career = Reload();
                Require(Node(career, "id") == "qualifier:duty", "The completed FFG BP must reload into original duties.");
                UnityEngine.Random.InitState(randomSeed);
                Do(career, "AdvancePracticePreparation");
                Do(career, "AdvancePracticePreparation");
                Do(career, "AdvancePracticePreparation");
                int seed = (int)Call(career, "PreparePracticeSimulationSeed");
                career = Reload();
                Require(seed == (won ? VictorySimulationSeed : 1543501229) && (int)Call(career, "PreparePracticeSimulationSeed") == seed,
                    "The formal match's original setup and simulation seed must resume before kickoff.");
                var native = OpenMatch(career, seed);
                VerifyKickoff(native);
                var castTalents = new HashSet<uint>();
                var (encounters, _, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(native, board =>
                {
                    if (board.LastTalent is { Side: 1 } cast)
                        castTalents.Add(cast.TalentId);
                });
                var finish = Read<LegacyMobaMatchClock.Finish>(native, "Result");
                Require(encounters.Count > 0 && !(bool)Call(native, "AdvanceTick"),
                    "FFG must progress through actual chess encounters to a terminal BO1.");
                Require((finish.WinnerSide == 0) == won, "The fixed original match must take its witnessed outcome route.");
                Require(castTalents.Count != 0 && castTalents.All(id => id is 30001 or 20001 or 10001 or 40003 or 50004),
                    "FFG must actually cast its equipped original talents during the formal match.");

                int before = Read<int>(career, "Money");
                int hero = Read<int>(career, "PracticeRewardHero");
                int understanding = (int)Call(career, "HeroUnderstanding", hero);
                var field = Read<LegacyMobaBattlefield>(native, "Battlefield");
                float endingStress = field.GetPlayers(0).Cast<LegacyMobaHeroActor>().Single(player => player.MemberId == 0).Stress;
                var lineup = Read<LegacyOpeningMobaMatchInput>(native, "Input").Player.Starters.Select(p => p.MemberId).ToArray();
                int[] levels = lineup.Select(member => (int)Call(career, "SettledMemberLevel", member)).ToArray();
                var xp = lineup.Select(member => (float)Call(career, "AccumulatedExperience", member)).ToArray();
                Do(career, "RecordPracticeResult", native);
                Require(!(bool)Call(career, "RecordPracticeResult", native),
                    "The same actual terminal match cannot be recorded more than once.");
                career = Reload();
                if (won)
                {
                    Require(Node(career, "id") == "qualifier:result" && Read<int>(career, "PracticeMoneyReward") == 500 &&
                        Read<int>(career, "PracticeUnderstandingReward") == 1 && Read<int>(career, "Money") == before,
                        "A true qualifier victory must offer the original 500 and one understanding before confirmation.");
                    int eligible = levels.Count(level => level <= MaximumRewardedLevel);
                    for (int seat = 0; seat < lineup.Length; seat++)
                    {
                        float awarded = (float)Call(career, "PracticeExperienceReward", lineup[seat]);
                        Require(Mathf.Approximately(awarded, levels[seat] <= MaximumRewardedLevel ? VictoryExperiencePool / eligible : 0f),
                            $"Role {lineup[seat]} must get its original share of FFG's published experience pool.");
                    }
                    Do(career, "ConfirmPracticeResult");
                    Require(!(bool)Call(career, "ConfirmPracticeResult"), "The formal payout must settle only once.");
                }
                else
                {
                    Require(Node(career, "id") == "qualifier:loss" && !(bool)Call(career, "ConfirmPracticeResult"),
                        "A real defeat must open the original defeat ending directly, before any payout screen.");
                }
                career = Reload();
                Require(Read<bool>(career, "QualifierCompleted") && Read<bool>(career, "QualifiedForPreliminaries") == won &&
                    Read<DateTime>(career, "Date") == MatchDate && Read<int>(career, "Money") == before + (won ? 500 : 0) &&
                    (int)Call(career, "HeroUnderstanding", hero) == understanding + (won ? 1 : 0) &&
                    Mathf.Approximately(Read<float>(career, "Stress"), endingStress) &&
                    Read<int>(career, "DailyPracticeRemaining") == 1 && Read<int>(career, "CompletedEveningPracticeCount") == (won ? 1 : 0),
                    "The persisted formal result must gate preliminaries and apply only its own, outcome-specific rewards.");
                for (int seat = 0; seat < lineup.Length; seat++)
                {
                    float award = won && levels[seat] <= MaximumRewardedLevel
                        ? VictoryExperiencePool / levels.Count(level => level <= MaximumRewardedLevel) : 0f;
                    Require(Mathf.Approximately((float)Call(career, "AccumulatedExperience", lineup[seat]), xp[seat] + award),
                        $"Role {lineup[seat]} must retain exactly the settled qualifier experience.");
                }
                Debug.Log($"April 15 FFG actual {(won ? "victory" : "defeat")}: draft seed {draftSeed}, simulation seed {seed}, {encounters.Count} chess encounters, " +
                    $"{finish.Reason} at tick {Read<int>(native, "TickCount")}; cast talents {string.Join(", ", castTalents.OrderBy(id => id))}; " +
                    $"formal payout and reload verified.");
                if (won)
                {
                    Require((int)Call(career, "SettledMemberLevel", 0) == levels[Array.IndexOf(lineup, 0)] + 1 &&
                        Node(career, "id") == "qualifier:win:level-up",
                        $"The original FFG reward must cross a real level threshold; before: {xp[Array.IndexOf(lineup, 0)]:R} XP.");
                    Do(career, "Advance", 0);
                    career = Reload();
                    const int attribute = 0;
                    float original = (float)Call(career, "CareerBattleAbility", attribute);
                    int points = Read<int>(career, "AvailableAbilityPoints");
                    Require(Node(career, "id") == "qualifier:win:allocate" && points >= 3 &&
                        !(bool)Call(career, "TryFinishQualifierAllocation", new int[] { points + 1, 0, 0, 0, 0 }),
                        "Reload must retain the earned point budget and reject overspending.");
                    Do(career, "TryFinishQualifierAllocation", new int[] { 3, 0, 0, 0, 0 });
                    career = Reload();
                    Require((float)Call(career, "CareerBattleAbility", attribute) == original + 3 &&
                        Read<int>(career, "AvailableAbilityPoints") == points - 3,
                        "The original allocation must persist and raise the selected battle ability once.");
                    for (int step = 0; step < 64 && Node(career, "id") != "qualifier:next-morning"; step++)
                    {
                        if (Node(career, "action") == "CareerCalendarTransition")
                            Do(career, "TryContinueCareerCalendarTransition");
                        else
                            Do(career, "Advance", 0);
                    }
                    career = Reload();
                    Require(Node(career, "id") == "qualifier:next-morning" &&
                        Read<DateTime>(career, "Date") == MatchDate.AddDays(1) && Read<bool>(career, "QualifiedForPreliminaries") &&
                        Read<int>(career, "Money") == before + 500, "The original win route must reach the next authored day with a single payout.");
                }
                else
                {
                    AdvanceStory(career, "QualifierEndingOptions");
                    Do(career, "TryRetryQualifier");
                    career = Reload();
                    Require(Node(career, "id") == "qualifier:morning" && Read<DateTime>(career, "Date") == MatchDate &&
                        !Read<bool>(career, "QualifierCompleted") && Read<int>(career, "Money") == before,
                        "The original retry route must reopen April 15 without granting the failed match's rewards.");
                }
            }, playApril14Friendly: won);
        }

        private static void TestSlot(Action<string, string> check, bool playApril14Friendly = false)
        {
            string directory = NewDirectory();
            var random = UnityEngine.Random.state;
            try
            {
                check(directory, WriteQualifierSlot(directory, playApril14Friendly));
            }
            finally
            {
                UnityEngine.Random.state = random;
                DeleteDirectory(directory);
            }
        }

        private static string NewDirectory()
        {
            string path = Path.Combine(Path.GetTempPath(), "es2027-career-qualifier-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }

        private static string WriteQualifierSlot(string directory, bool playApril14Friendly)
        {
            var store = Store.GetMethod("New", Static).Invoke(null, new object[] { directory });
            string path = Path.Combine(directory, (string)Store.GetField("FileName", Instance).GetValue(store));
            File.WriteAllText(path, LegacyCareerPracticeMatchValidation.PracticeFixture(1, playerBenched: false));
            var career = Load(path);
            var gaint = OpenMatch(career, 1);
            LegacyCareerPracticeMatchValidation.ResolveMatch(gaint);
            Do(career, "RecordPracticeResult", gaint);
            ReachQualifier(career, playApril14Friendly);
            return path;
        }

        private static void DeleteDirectory(string directory)
        {
            foreach (string file in Directory.GetFiles(directory))
                File.Delete(file);
            Directory.Delete(directory);
        }

        private static object Load(string path)
        {
            string directory = Path.GetDirectoryName(path);
            var fresh = Activator.CreateInstance(Store, Instance, null, new object[] { directory, Path.GetFileName(path) }, null);
            try
            {
                return Activator.CreateInstance(Career, Instance, null, new[] { fresh, Call(fresh, "Load") }, null);
            }
            catch (TargetInvocationException error) when (error.InnerException is InvalidDataException)
            {
                var type = Career.GetNestedType("Checkpoint", BindingFlags.NonPublic);
                var save = JsonUtility.FromJson(File.ReadAllText(path), type);
                var broken = Career.GetMethods(Static).Where(method => method.Name.StartsWith("Valid", StringComparison.Ordinal) &&
                    method.ReturnType == typeof(bool) && method.GetParameters().Length == 1 &&
                    method.GetParameters()[0].ParameterType == type && !(bool)method.Invoke(null, new[] { save })).Select(method => method.Name);
                throw new InvalidOperationException(
                    $"Cannot resume {type.GetField("node", Instance).GetValue(save)}; failed predicates: {string.Join(", ", broken)}.", error);
            }
        }

        private static void ReachQualifier(object career, bool playApril14Friendly)
        {
            bool enteredOriginalMorning = false;
            for (int step = 0; step < 300; step++)
            {
                if (LegacyPlayerCareerAbilityAllocationValidation.DismissSettlementAllocation(career))
                    continue;
                if (Node(career, "id") == "qualifier:lineup")
                {
                    Require(enteredOriginalMorning, "The qualifier must begin through its authored April 15 morning dialogue.");
                    return;
                }
                if (Node(career, "id") == "qualifier:morning")
                {
                    Require(Read<DateTime>(career, "Date") == MatchDate, "The FFG dialogue must occur on April 15.");
                    enteredOriginalMorning = true;
                }
                if (playApril14Friendly && Node(career, "id") == "evening3:free" &&
                    Read<DateTime>(career, "Date") == MatchDate.AddDays(-1))
                    SettleApril14Friendly(career);
                switch (Node(career, "action"))
                {
                    case "PracticeResult": Do(career, "ConfirmPracticeResult"); break;
                    case "PracticeNextMorning":
                    case "PracticeNextNoon":
                    case "PracticeNextEvening": Do(career, "ContinueThirdDayTransition"); break;
                    case "TrainingPlan": Do(career, "ChooseTrainingPlan", 10001); break;
                    case "TrainingHero": Do(career, "ChooseTrainingHero", 28); break;
                    case "TrainingResult": Do(career, "SettleTraining"); break;
                    case "CareerCalendarTransition": Do(career, "TryContinueCareerCalendarTransition"); break;
                    default: Do(career, "Advance", 0); break;
                }
            }
            throw new InvalidOperationException("The actual Gaint result and authored days did not reach the scheduled April 15 qualifier.");
        }

        private static void SettleApril14Friendly(object career)
        {
            Do(career, "SelectPracticeOpponent", 101);
            Do(career, "ConfirmPracticeLineup");
            Do(career, "EnterPracticeTutorial");
            Do(career, "BeginPracticeDraft", 1729);
            for (int turn = 0; turn < 16; turn++)
                Do(career, "AdvancePracticeDraft");
            UnityEngine.Random.InitState(8129);
            for (int page = 0; page < 3; page++)
                Do(career, "AdvancePracticePreparation");
            var match = OpenMatch(career, (int)Call(career, "PreparePracticeSimulationSeed"));
            var (encounters, _, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(match);
            Require(Read<LegacyMobaMatchClock.Finish>(match, "Result").WinnerSide == 0 && encounters.Count > 0,
                "A genuine April 14 friendly win must supply the prior experience for the level-up route.");
            Do(career, "RecordPracticeResult", match);
            Do(career, "ConfirmPracticeResult");
        }

        private static void VerifyDraftMethods(object career)
        {
            var mode = Career.GetNestedType("DraftMode", BindingFlags.NonPublic);
            foreach (string name in new[] { "Hand", "CustomAuto", "FullAuto" })
            {
                Do(career, "SetPracticeDraftMode", Enum.Parse(mode, name));
                Require(Read<object>(career, "EffectivePracticeDraftMode").ToString() == name,
                    "The formal qualifier must support the original " + name + " draft mode.");
            }
        }

        private static void VerifyKickoff(object native)
        {
            var input = Read<LegacyOpeningMobaMatchInput>(native, "Input");
            var field = Read<LegacyMobaBattlefield>(native, "Battlefield");
            Require(input.Opponent.TeamId == 9901 && input.GameNumber == 1 &&
                input.Opponent.Starters.Select(starter => starter.MemberId)
                    .SequenceEqual(Enumerable.Range(9001001, 5).Select(id => -id)) &&
                input.Opponent.Starters.Select(starter => starter.Nickname)
                    .SequenceEqual(new[] { "JokerA", "Me.W", "Ase", "Couch", "Oho" }) &&
                Read<IReadOnlyList<int>>(native, "OpponentLevels").SequenceEqual(Enumerable.Repeat(FfgRoleLevel, 5)),
                "The formal BO1 must use the five original FFG players, in order and at their original career level.");
            for (int seat = 0; seat < FfgAbilities.Length; seat++)
                Require(input.Opponent.Starters[seat].Abilities.Zip(FfgAbilities[seat], Mathf.Approximately).All(same => same),
                    $"FFG player {seat + 1} must use the five combat abilities from the original release.");
            Require(field.GetPlayers(1).Cast<LegacyMobaHeroActor>().All(actor =>
                actor.Spirit == 50 && actor.SpiritLimit == 50 && actor.Stress == 0 && actor.StressLimit == 90),
                "FFG must enter with its original mental resource budgets.");
            Require(input.Player.Starters.Concat(input.Opponent.Starters).Select(starter => starter.HeroId).Distinct().Count() == 10,
                "All ten original draft selections must be used at kickoff.");
        }

        private static void AdvanceStory(object career, string action)
        {
            for (int line = 0; line < 32 && Node(career, "action") != action; line++)
                Do(career, "Advance", 0);
            Require(Node(career, "action") == action, "The original FFG dialogue must reach " + action + ".");
        }

        private static object OpenMatch(object career, int seed) =>
            Activator.CreateInstance(Match, Instance, null, new[] { career, (object)seed }, null);

        private static string Node(object career, string member)
        {
            var node = Read<object>(career, "Node");
            return (string)node.GetType().GetField(member, Instance).GetValue(node);
        }

        private static TValue Read<TValue>(object target, string property) =>
            (TValue)target.GetType().GetProperty(property, Instance).GetValue(target);

        private static object Call(object target, string method, params object[] args) =>
            target.GetType().GetMethods(Instance).Single(candidate =>
                candidate.Name == method && candidate.GetParameters().Length == args.Length).Invoke(target, args);

        private static void Do(object career, string method, params object[] args) =>
            Require((bool)Call(career, method, args), $"{Node(career, "id")} rejected {method}.");

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
