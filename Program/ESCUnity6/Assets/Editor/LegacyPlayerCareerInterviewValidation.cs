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
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    [InitializeOnLoad]
    public static class LegacyPlayerCareerInterviewValidation
    {
        private const string RunKey = "ESportsClub.ValidatePlayerCareerInterview";
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
        private const string InterviewAdvance = "Advance Player Career Interview";
        private const string QualifierAdvance = "Advance Player Career Qualifier Story";
        private const string StoryAdvance = "Advance Player Career Story";
        private static readonly DateTime Weekend = new(2017, 4, 16);
        private static readonly DateTime InterviewDay = Weekend.AddDays(1);
        private static readonly DateTime Payday = InterviewDay.AddDays(1);
        private static IEnumerator test;

        static LegacyPlayerCareerInterviewValidation() => EditorApplication.playModeStateChanged += PlayModeChanged;

        [MenuItem("Tools/ESports Club/Validate Original Career Interview and Salary")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/LegacyOpeningLeaguePreview.unity");
            SessionState.SetBool(RunKey, true);
            SessionState.SetBool(RunKey + ".Failed", false);
            EditorApplication.isPlaying = true;
        }

        private static void PlayModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(RunKey, false))
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                test = Validate();
                EditorApplication.update += Step;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                bool failed = SessionState.GetBool(RunKey + ".Failed", false);
                SessionState.EraseBool(RunKey);
                SessionState.EraseBool(RunKey + ".Failed");
                if (Application.isBatchMode)
                    EditorApplication.Exit(failed ? 1 : 0);
            }
        }

        private static void Step()
        {
            try
            {
                if (test.MoveNext())
                    return;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                SessionState.SetBool(RunKey + ".Failed", true);
            }
            EditorApplication.update -= Step;
            EditorApplication.isPlaying = false;
        }

        private static IEnumerator Validate()
        {
            string directory = Path.Combine(Path.GetTempPath(), "es2027-interview-qa-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var random = UnityEngine.Random.state;
            try
            {
                string path = WriteWonWeekend(directory);
                string weekend = File.ReadAllText(path);
                var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
                Call(host, "EnableCareerMenu", directory);
                Call(host, "OpenPlayerCareer");
                var view = Read<object>(host, "playerCareer");
                var fixtures = new[]
                {
                    (Answers: new[] { 1, 1, 1 }, Fans: 300, Stress: 0, Pay: 4600),
                    (Answers: new[] { 0, 1, 1 }, Fans: 100, Stress: 0, Pay: 4600),
                    (Answers: new[] { 0, 0, 0 }, Fans: 0, Stress: 70, Pay: 4500)
                };
                int rollSeed = Enumerable.Range(1, 100).First(seed =>
                {
                    UnityEngine.Random.InitState(seed);
                    return UnityEngine.Random.Range(1, 51) is >= 21 and <= 30;
                });
                UnityEngine.Random.InitState(rollSeed);
                int expectedRoll = UnityEngine.Random.Range(1, 51);

                foreach (var fixture in fixtures)
                {
                    File.WriteAllText(path, weekend);
                    yield return null;
                    OpenSlot();
                    yield return null;
                    Require(Read<DateTime>(Career(), "Date") == Weekend && Node("id") == "qualifier:next-morning" &&
                        Read<bool>(Career(), "QualifiedForPreliminaries"), "The live FFG victory must load at the original April 16 rest day.");

                    int startingMoney = Read<int>(Career(), "Money");
                    Require(Read<int>(Career(), "CareerFans") == 0, "The three interview runs must all begin with the same zero-fan winner.");
                    for (int steps = 0; Node("id") != "evening3:free"; steps++)
                    {
                        Require(steps < 12, "The April 16 original rest day must reach its real evening.");
                        if (Node("action") == "CareerCalendarTransition")
                            TickDay();
                        else
                            PointerClick(Node("id").StartsWith("qualifier:", StringComparison.Ordinal) ? QualifierAdvance : StoryAdvance);
                        yield return null;
                    }
                    if (fixture.Stress != 0)
                    {
                        var career = Career();
                        var control = Enum.Parse(career.GetType().GetNestedType("LadderControl", BindingFlags.NonPublic), "Automatic");
                        var resolve = typeof(LegacyCareerPracticeMatchValidation).GetMethod("ResolveAiBoard", Static);
                        for (int game = 0; game < 3 && Read<float>(career, "Stress") <= 20; game++)
                        {
                            Do(career, "TrySelectLadderHero", 28, 183 + game);
                            var board = Call(career, "TryStartLadderBoard", control);
                            Require(resolve.Invoke(null, new[] { board }) != null, "A real weekend ladder must resolve before the interview.");
                            Do(career, "TryRecordLadderResult", board);
                            Do(career, "TryConfirmLadderResult");
                            LegacyPlayerCareerAbilityAllocationValidation.DismissSettlementAllocation(career);
                        }
                        OpenSlot();
                        yield return null;
                    }
                    float startingStress = Read<float>(Career(), "Stress");
                    PointerClick(StoryAdvance);
                    Require(Read<DateTime>(Career(), "Date") == InterviewDay && Node("id") == "calendar:day:transition",
                        "Continuing after the real rest day must save April 17.");
                    UnityEngine.Random.InitState(rollSeed);
                    TickDay();
                    yield return null;
                    Require(Node("id") == "interview:3:start" && Roll() == expectedRoll,
                        "The authored 21-30 roll must select and persist original interview three.");

                    bool dynamicFixtureText = false;
                    bool coloredInterviewCue = false;
                    for (int answer = 0; answer < fixture.Answers.Length; answer++)
                    {
                        for (int lines = 0; Read<string[]>(Read<object>(Career(), "Node"), "choices") is not { Length: > 0 }; lines++)
                        {
                            Require(lines < 16, "The authored interview must present its next original question.");
                            string raw = Read<string>(Read<object>(Career(), "Node"), "text") ?? "";
                            if (raw.Contains("<color=", StringComparison.Ordinal))
                            {
                                var cue = host.GetComponentsInChildren<Text>().Single(label =>
                                    label.name == "Player Career Qualifier Line");
                                Require(cue.text == raw && cue.supportRichText,
                                    "The media preference must display its color without literal tags.");
                                coloredInterviewCue = true;
                            }
                            if (raw.Contains("{nextmatch:", StringComparison.Ordinal))
                            {
                                string visible = (string)Call(Career(), "Substitute", raw);
                                Require(!visible.Contains("{nextmatch:", StringComparison.Ordinal) &&
                                    (visible.Contains("12") || visible.Contains("CrazyPink") || visible.Contains("MaHao")),
                                    "The original interview must resolve the actual future roster and fixture details.");
                                dynamicFixtureText = true;
                            }
                            PointerClick(InterviewAdvance);
                            yield return null;
                        }
                        Require(Read<bool>(Read<object>(Career(), "Node"), "blackout"), "The interview questions must use the recorded original blackout phase.");
                        PointerClick("Player Career Interview Answer " + fixture.Answers[answer]);
                        var answers = fixture.Answers.Take(answer + 1).ToArray();
                        string node = Node("id"), saved = File.ReadAllText(path);
                        UnityEngine.Random.InitState(2200 + answer);
                        OpenSlot();
                        yield return null;
                        Require(Node("id") == node && Roll() == expectedRoll && File.ReadAllText(path) == saved &&
                            Read<int[]>(Read<object>(Read<object>(Career(), "current"), "interview"), "answers").SequenceEqual(answers) &&
                            host.GetComponentsInChildren<CanvasGroup>().Any(layer =>
                                layer.name == "Original Career Interview Black Screen" && layer.alpha == 1f),
                            "Every answer must restore the original blackout without rerolling or applying a second effect.");
                    }
                    Require(dynamicFixtureText && coloredInterviewCue,
                        "Interview three must show the authored media preference and next-match line.");
                    bool sawStressReceipt = false;
                    for (int lines = 0; Node("id") != "calendar:noon:transition"; lines++)
                    {
                        Require(lines < 16, "The resolved interview must move to the real noon transition.");
                        if (host.GetComponentsInChildren<RectTransform>().Any(layer => layer.name == "Original Career Interview Stress Result"))
                        {
                            Require(!sawStressReceipt && host.GetComponentsInChildren<Text>().Any(label => label.text == "+70"),
                                "The original pressure receipt must appear once with the authored amount.");
                            sawStressReceipt = true;
                        }
                        PointerClick(InterviewAdvance);
                        yield return null;
                    }
                    float expectedStress = Mathf.Min(90, startingStress + fixture.Stress);
                    Require(fixture.Stress == 0 || startingStress + fixture.Stress > 90,
                        "The witnessed weekend ladders must supply enough pressure to exercise the interview cap.");
                    Require(sawStressReceipt == (fixture.Stress != 0) && Read<int>(Career(), "CareerFans") == fixture.Fans &&
                        Read<int>(Career(), "Money") == startingMoney &&
                        Mathf.Approximately(Read<float>(Career(), "Stress"), expectedStress),
                        "The interview outcome must award the original fans or clamped stress exactly once.");

                    for (int steps = 0; Read<DateTime>(Career(), "Date") != Payday || Node("id") != "salary:morning"; steps++)
                    {
                        Require(steps < 12, "The April 17 afternoon and evening must lead to the April 18 salary story.");
                        if (Node("action") == "CareerCalendarTransition")
                            TickDay();
                        else
                            PointerClick(StoryAdvance);
                        yield return null;
                    }
                    Require(Read<int>(Career(), "Money") == startingMoney && Read<int>(Career(), "CareerSalary") == fixture.Pay,
                        "Payday must use the actual social reward and preserve the balance until its receipt.");
                    PointerClick(InterviewAdvance);
                    yield return null;
                    Require(Node("id") == "salary:notice" && host.GetComponentsInChildren<Text>()
                        .Any(label => label.name == "Player Career Qualifier Line" && label.text.Contains(fixture.Pay + "G")),
                        "The original salary notice must show the correct amount and original G unit.");
                    PointerClick(InterviewAdvance);
                    yield return null;
                    Require(Node("id") == "salary:thanks" && Read<int>(Career(), "Money") == startingMoney + fixture.Pay,
                        "The authored pay action must credit the total once and continue.");
                    OpenSlot();
                    yield return null;
                    Require(Node("id") == "salary:thanks" && Read<int>(Career(), "Money") == startingMoney + fixture.Pay,
                        "Reloading the end of the salary receipt must retain one payment.");

                    float beforeXp = (float)Call(Career(), "AccumulatedExperience", 0);
                    int beforeUnderstanding = (int)Call(Career(), "HeroUnderstanding", 1);
                    PointerClick(InterviewAdvance);
                    yield return null;
                    PointerClick(StoryAdvance);
                    yield return null;
                    PointerClick(StoryAdvance);
                    yield return null;
                    PointerClick("Confirm Player Career Training Plan");
                    yield return null;
                    PointerClick("Select Player Career Training Hero 1");
                    yield return null;
                    PointerClick("Confirm Player Career Training Hero");
                    yield return null;
                    for (int lines = 0; Node("action") != "TrainingResult"; lines++)
                    {
                        Require(lines < 8, "The first paid day must run the normal authored training.");
                        PointerClick(StoryAdvance);
                        yield return null;
                    }
                    OpenSlot();
                    yield return null;
                    Require(Node("action") == "TrainingResult" && Read<int>(Career(), "Stamina") == 50 &&
                        Mathf.Approximately((float)Call(Career(), "AccumulatedExperience", 0), beforeXp),
                        "The pending training receipt must restore without charging twice or prematurely granting experience.");
                    PointerClick("Confirm Player Career Training Result");
                    OpenSlot();
                    yield return null;
                    Require(Read<int>(Career(), "Money") == startingMoney + fixture.Pay &&
                        Mathf.Approximately((float)Call(Career(), "AccumulatedExperience", 0), beforeXp + 4) &&
                        (int)Call(Career(), "HeroUnderstanding", 1) == beforeUnderstanding + 5,
                        "The post-salary training receipt must retain its original +4 XP and +5 hero understanding once.");
                    Debug.Log($"Career interview 3 choices {string.Join(",", fixture.Answers)}: fans {fixture.Fans}, stress {startingStress:F1} to {expectedStress:F1}, salary {fixture.Pay}G, training receipt reloaded.");
                }

                LegacyPlayerCareerAbilityAllocationValidation.ReachPendingTraining(path);
                OpenSlot();
                yield return null;
                Require(Node("id").EndsWith(":stamina", StringComparison.Ordinal), "The actual training level-up must first show its stamina change.");
                PointerClick(StoryAdvance);
                yield return null;
                Require(Node("action") == "SettlementLevelUp", "The stamina dialogue must enter the original upgrade notice.");
                PointerClick("Advance Player Career Settlement Level Up");
                yield return null;
                OpenSlot();
                yield return null;
                Require(Node("action") == "QualifierAllocatePoints", "The real allocation prefab must reactivate from the current save.");
                int pointsBefore = Read<int>(Career(), "AvailableAbilityPoints");
                float abilityBefore = (float)Call(Career(), "CareerBattleAbility", 1);
                PointerClick("Add Player Career Qualifier Ability 1");
                PointerClick("Confirm Player Career Qualifier Ability Points");
                yield return null;
                OpenSlot();
                yield return null;
                Require(!Read<bool>(Career(), "HasPendingSettlementAllocation") &&
                    Read<int>(Career(), "AvailableAbilityPoints") == pointsBefore - 1 &&
                    (float)Call(Career(), "CareerBattleAbility", 1) == abilityBefore + 1,
                    "A real mouse must invest the point and restore the authored continuation without a second prompt.");
                Debug.Log("Original career training level-up Play Mode passed. Reloaded allocation and mouse-confirmed the persistent attribute.");

                LegacyPlayerCareerMayPayrollValidation.WritePendingMayPayroll(directory);
                OpenSlot();
                yield return null;
                int beforeMaySalary = Read<int>(Career(), "Money");
                Require(Read<DateTime>(Career(), "Date") == new DateTime(2017, 5, 18) && Node("id") == "salary:notice" &&
                    host.GetComponentsInChildren<Text>().Any(label => label.text.Contains("4800G", StringComparison.Ordinal)),
                    "The normal load flow must show the original May salary dialogue with its actual quoted amount.");
                PointerClick(InterviewAdvance);
                yield return null;
                OpenSlot();
                yield return null;
                Require(Node("id") == "salary:thanks" && Read<int>(Career(), "Money") == beforeMaySalary + 4800,
                    "The actual pointer confirmation must pay May wages once and reload the original follow-up.");
                PointerClick(InterviewAdvance);
                yield return null;
                Require(Node("id") == "calendar:train:start00" && Read<int>(Career(), "Money") == beforeMaySalary + 4800,
                    "The paid follow-up must open the same-day normal training once.");
                Debug.Log("Original May payroll Play Mode passed. Receipts, 4800G, and same-day training reached by pointer.");

                LegacyPlayerCareerMayAcGameValidation.WriteMayStreamDecision(directory);
                OpenSlot();
                yield return null;
                Require(Node("id") == "may:live:10", "The original May 23 livestream must open from a real current-slot save.");
                PointerClick("Player Career April Choice 1");
                yield return null;
                for (int steps = 0; Node("id") != "may:live:59"; steps++)
                {
                    Require(steps < 10, "The original May live stream introduction must reach its performance choice.");
                    PointerClick("Advance Player Career April Story");
                    yield return null;
                }
                int beforeLiveFans = Read<int>(Career(), "CareerFans");
                PointerClick("Player Career April Choice 0");
                yield return null;
                PointerClick("Advance Player Career April Story");
                yield return null;
                OpenSlot();
                yield return null;
                Require(Node("id") == "may:live:90" && Read<int>(Career(), "CareerFans") == beforeLiveFans + 40 &&
                    host.GetComponentsInChildren<Text>().Any(label => label.text == "+40"),
                    "The actual performance reward overlay must show the persisted 40 fans after a reload.");

                LegacyPlayerCareerMayAcGameValidation.WriteAcGameMorning(directory);
                OpenSlot();
                yield return null;
                for (int steps = 0; Node("id") != "may:acgame:lineup"; steps++)
                {
                    Require(steps < 10, "May 27 must reach the official lineup through authored narration.");
                    PointerClick("Advance Player Career April Story");
                    yield return null;
                }
                Require(host.GetComponentsInChildren<Text>().Any(label => label.text.Contains("ACGame", StringComparison.Ordinal)) &&
                    host.GetComponentsInChildren<Text>().Any(label => label.text.Contains("KingBi", StringComparison.Ordinal)),
                    "The visible lineup must show the original opposing club and first starter.");
                PointerClick("Confirm Player Career Practice Lineup");
                yield return null;
                OpenSlot();
                yield return null;
                Require(Node("id") == "may:acgame:preferences",
                    "Confirming the visible official lineup must persist the correct pre-draft route.");
                Debug.Log("Original May 23 stream and May 27 ACGame Play Mode passed, including real pointer clicks, reward and lineup reload.");

                LegacyPlayerCareerJuneValidation.WriteAdvancedPlanSlot(directory);
                OpenSlot();
                yield return null;
                Require(Read<DateTime>(Career(), "Date") == new DateTime(2017, 6, 2) &&
                    host.GetComponentsInChildren<Button>().Count(button => button.name.StartsWith("Select Player Career Training Plan ", StringComparison.Ordinal)) == 7,
                    "The training panel must show six earned plans and the starting plan.");
                var planScroll = host.GetComponentsInChildren<Button>().Single(button =>
                    button.name == "Select Player Career Training Plan 10101").GetComponentInParent<ScrollRect>();
                planScroll.verticalNormalizedPosition = 0;
                yield return null;
                PointerClick("Select Player Career Training Plan 10101");
                planScroll.verticalNormalizedPosition = 1;
                yield return null;
                PointerClick("Select Player Career Training Plan 10301");
                PointerClick("Confirm Player Career Training Plan");
                yield return null;
                OpenSlot();
                yield return null;
                Require(Node("action") == "TrainingHero" &&
                    Read<int>(Read<object>(Career(), "ActiveCareerTrainingPlan"), "id") == 10301,
                    "A genuine pointer must select and confirm the original 4250 plan and load the same plan in hero selection.");
                Debug.Log("June training plans Play Mode passed with original cards and pointer-confirmed plan on reload.");

                var finalSlots = LegacyPlayerCareerJuneValidation.WriteCityFinalSlots(directory);
                File.WriteAllText(finalSlots.Path, finalSlots.Noon);
                OpenSlot();
                yield return null;
                float pressure = Read<float>(Career(), "Stress");
                PointerClick("Open Player Career Noon Bedroom");
                yield return null;
                PointerClick("Use Original Player Career Bed");
                yield return null;
                PointerClick("Player Career Rest Choice 1");
                yield return null;
                Require(Node("id") == "calendar:noon:room" && Read<float>(Career(), "Stress") == pressure, "Rest cancel lost pressure.");
                PointerClick("Use Original Player Career Bed");
                yield return null;
                PointerClick("Player Career Rest Choice 0");
                yield return null;
                PointerClick("Advance Player Career Rest");
                OpenSlot();
                yield return null;
                Require(Node("id") == "calendar:noon:rest-stress" && Read<float>(Career(), "Stress") == Mathf.Max(0, pressure - 20),
                    "Midday bedroom result must reload exactly once.");
                Debug.Log("June 12 bedroom cancel, sleep and reload passed.");
                File.WriteAllText(finalSlots.Path, finalSlots.Live);
                OpenSlot();
                yield return null;
                Require(Node("id") == "may:june:live:10", "The June 20 stream must open independently of May.");
                int fansBeforeJune = Read<int>(Career(), "CareerFans");
                PointerClick("Player Career April Choice 1");
                yield return null;
                for (int steps = 0; Node("id") != "may:june:live:59"; steps++)
                {
                    Require(steps < 10, "The third stream introduction did not reach the first question.");
                    PointerClick("Advance Player Career April Story");
                    yield return null;
                }
                PointerClick("Player Career April Choice 0");
                yield return null;
                PointerClick("Advance Player Career April Story");
                yield return null;
                OpenSlot();
                yield return null;
                Require(Node("id") == "may:june:live:90" && Read<int>(Career(), "CareerFans") == fansBeforeJune + 40 &&
                    host.GetComponentsInChildren<Text>().Any(label => label.text == "+40"), "June stream receipt not restored.");

                File.WriteAllText(finalSlots.Path, finalSlots.Morning);
                OpenSlot();
                yield return null;
                for (int steps = 0; Node("id") != "may:lg:lineup"; steps++)
                {
                    Require(steps < 10, "The city final must reach the LG lineup.");
                    PointerClick("Advance Player Career April Story");
                    yield return null;
                }
                var labels = host.GetComponentsInChildren<Text>();
                Require(labels.Any(label => label.text.Contains("LG", StringComparison.Ordinal)) &&
                    labels.Any(label => label.text.Contains("Ninboon", StringComparison.Ordinal)), "LG roster missing in the real lineup.");
                PointerClick("Confirm Player Career Practice Lineup");
                yield return null;
                OpenSlot();
                yield return null;
                Require(Node("id") == "may:lg:preferences", "LG lineup confirmation was lost after reload.");
                Debug.Log("June 20 stream and June 24 LG lineup passed pointer and reload validation.");

                object Career() => Read<object>(view, "career");
                string Node(string field) => Read<string>(Read<object>(Career(), "Node"), field);
                int Roll() => Read<int>(Read<object>(Read<object>(Career(), "current"), "interview"), "roll");

                void OpenSlot()
                {
                    Call(view, "Show");
                    host.GetComponentsInChildren<Button>().Single(button => button.name == "Continue Player Career").onClick.Invoke();
                    if (Career() == null)
                        throw new InvalidOperationException("The active career slot could not load.");
                }

                void TickDay() => Call(view, "AdvancePracticeMatch", 4f);

                void PointerClick(string name)
                {
                    Canvas.ForceUpdateCanvases();
                    var found = host.GetComponentsInChildren<Button>().Where(button => button.name == name).ToArray();
                    Require(found.Length == 1 && found[0].IsInteractable(), $"Expected one active {name} at {Node("id")}. Found {found.Length}.");
                    var button = found[0];
                    var hitArea = button.targetGraphic.rectTransform;
                    var canvas = button.GetComponentInParent<Canvas>();
                    var pointer = new PointerEventData(EventSystem.current)
                    {
                        button = PointerEventData.InputButton.Left,
                        position = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, hitArea.TransformPoint(hitArea.rect.center))
                    };
                    var hits = new List<RaycastResult>();
                    EventSystem.current.RaycastAll(pointer, hits);
                    Require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button,
                        $"A real pointer must reach {name} at {Node("id")}. Hits {string.Join(", ", hits.Take(4).Select(hit => hit.gameObject.name))}.");
                    ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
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

        private static string WriteWonWeekend(string directory)
        {
            var qualifier = typeof(LegacyPlayerCareerQualifierValidation);
            string path = (string)qualifier.GetMethod("WriteQualifierSlot", Static).Invoke(null, new object[] { directory, true });
            var match = qualifier.GetMethod("OpenMatch", Static);
            var load = qualifier.GetMethod("Load", Static);
            object career = load.Invoke(null, new object[] { path });
            Do(career, "ConfirmPracticeLineup");
            Do(career, "EnterPracticeTutorial");
            Do(career, "BeginPracticeDraft", LegacyPlayerCareerQualifierValidation.VictoryDraftSeed);
            for (int turn = 0; turn < 16; turn++)
                Do(career, "AdvancePracticeDraft");
            UnityEngine.Random.InitState(LegacyPlayerCareerQualifierValidation.VictoryRandomState);
            for (int step = 0; step < 3; step++)
                Do(career, "AdvancePracticePreparation");
            int seed = (int)Call(career, "PreparePracticeSimulationSeed");
            var native = match.Invoke(null, new[] { career, (object)seed });
            var (encounters, _, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(native);
            Require(Read<LegacyMobaMatchClock.Finish>(native, "Result").WinnerSide == 0 && encounters.Count > 0,
                "The existing witnessed FFG seed must produce a real qualifying victory.");
            Do(career, "RecordPracticeResult", native);
            Do(career, "ConfirmPracticeResult");
            for (int steps = 0; Read<string>(Read<object>(career, "Node"), "id") != "qualifier:next-morning"; steps++)
            {
                Require(steps < 64, "The real win must reach the April 16 morning save.");
                switch (Read<string>(Read<object>(career, "Node"), "action"))
                {
                    case "CareerCalendarTransition": Do(career, "TryContinueCareerCalendarTransition"); break;
                    case "QualifierAllocatePoints": Do(career, "TryFinishQualifierAllocation", new int[5]); break;
                    default: Do(career, "Advance", 0); break;
                }
            }
            return path;
        }

        private static void Do(object target, string name, params object[] args) =>
            Require((bool)Call(target, name, args), $"{name} must advance the original career.");

        private static object Call(object target, string name, params object[] args) =>
            target.GetType().GetMethods(Instance).Single(method => method.Name == name && method.GetParameters().Length == args.Length)
                .Invoke(target, args);

        private static T Read<T>(object target, string name) => (T)(target.GetType().GetProperty(name, Instance) is { } property
            ? property.GetValue(target) : target.GetType().GetField(name, Instance).GetValue(target));

        private static void Require(bool passed, string reason)
        {
            if (!passed)
                throw new InvalidOperationException(reason);
        }
    }
}
