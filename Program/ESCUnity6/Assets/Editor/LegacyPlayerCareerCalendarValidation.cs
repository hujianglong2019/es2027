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
    public static class LegacyPlayerCareerCalendarValidation
    {
        private const string Key = "ESportsClub.PlayerCareerCalendar";
        private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private static IEnumerator validation;

        static LegacyPlayerCareerCalendarValidation() => EditorApplication.playModeStateChanged += OnModeChanged;

        [MenuItem("Tools/ESports Club/Validate Original Career Calendar")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/LegacyOpeningLeaguePreview.unity");
            SessionState.SetBool(Key, true);
            SessionState.SetBool(Key + ".Failed", false);
            EditorApplication.isPlaying = true;
        }

        private static void OnModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Key, false))
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                validation = Validate();
                EditorApplication.update += Step;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                bool failed = SessionState.GetBool(Key + ".Failed", false);
                SessionState.EraseBool(Key);
                SessionState.EraseBool(Key + ".Failed");
                if (Application.isBatchMode)
                    EditorApplication.Exit(failed ? 1 : 0);
            }
        }

        private static void Step()
        {
            try
            {
                if (validation.MoveNext())
                    return;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                SessionState.SetBool(Key + ".Failed", true);
            }
            EditorApplication.update -= Step;
            EditorApplication.isPlaying = false;
        }

        private static IEnumerator Validate()
        {
            var assembly = typeof(LegacyOpeningPreview).Assembly;
            var type = assembly.GetType("ESportsClub.Club.LegacyPlayerCareer", true);
            var storeType = assembly.GetType("ESportsClub.Club.LegacyPlayerCareerStore", true);
            var matchType = assembly.GetType("ESportsClub.Simulation.LegacyCareerPracticeMatch", true);
            var panelType = assembly.GetType("ESportsClub.Club.LegacyPlayerCareerCoachView", true);
            string directory = Path.Combine(Path.GetTempPath(), "es2027-career-calendar-check-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string name = "legacy-player-career." + Guid.NewGuid().ToString("N") + ".json";
            string path = Path.Combine(directory, name);
            var random = UnityEngine.Random.state;
            var noonByWeekday = new Dictionary<DayOfWeek, string>();
            UnityEngine.Random.InitState(1729);
            var testCanvas = new GameObject("Career Calendar Play Mode Test Surface",
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            try
            {
                // These are the prerequisites of the authored NPC branch. From this checkpoint onward
                // every receipt is generated through the live match, and no standings/rewards are seeded.
                string day = LegacyCareerPracticeMatchValidation.PracticeFixture(1, false).Replace("practice:chess", "evening3:free");
                day = day[..^1] + ",\"practiceResult\":{\"tick\":800,\"winnerSide\":0,\"reason\":0,\"playerStress\":25}," +
                    "\"morningTraining\":{\"plan\":10001,\"hero\":28,\"charged\":true,\"settled\":true}," +
                    "\"thirdEvening\":{\"unlocked\":true},\"calendar\":{\"coach\":{\"relationLevel\":1,\"relationValue\":100}}}";
                File.WriteAllText(path, day);
                object career = Reload();
                int openedPractice = 0, openedResearch = 0;
                var canvas = testCanvas.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 32760;
                var scale = testCanvas.GetComponent<CanvasScaler>();
                scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scale.referenceResolution = new Vector2(1920, 1080);
                object panel = Activator.CreateInstance(panelType, Members, null, new object[]
                {
                    canvas.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                    (Action)(() => { }), (Action)(() =>
                    {
                        Require(Pass("TryOpenEveningPracticeOpponents"), "The coach entry must reserve today's authored opportunity.");
                        openedPractice++;
                    }), (Action)(() => openedResearch++),
                    (Action)(() => { }), (Action)(() => { })
                }, null);
                Require(Read<bool>(career, "CoachAppointmentAvailable"), "Source minimum level and 100 relation must offer the authored coach appointment.");
                Invoke(panel, "ShowAppointment", career);
                yield return null;
                Require(Shown("Original Player Career Coach Appointment"), "The original coach appointment prefab must be visible.");
                Click("Player Career Coach Choice 0");
                career = Reload();
                Require(!Read<bool>(career, "CoachAppointmentAvailable") && Shown("Original Player Career Coach Scene"),
                    "Accepting the appointment must lead to the coach and consume that level's notification across reload.");
                Invoke(panel, "Show", career);
                yield return null;
                Click("Player Career Coach Choice 4");
                Require(openedResearch == 1, "The authored learn technique choice must invoke the active research route.");
                Invoke(panel, "Show", career);
                yield return null;
                Click("Player Career Coach Choice 3");
                yield return null;
                Click("Advance Player Career Coach Dialogue");
                Click("Advance Player Career Coach Dialogue");
                Require(openedPractice == 1 && Read<int>(career, "DailyPracticeRemaining") == 0,
                    "The original coach dialogue must hand off one authored practice allowance.");
                career = Reload();
                Require(!Pass("TryOpenEveningPracticeOpponents") && Pass("SelectPracticeOpponent", 101) && Pass("CancelEveningPractice"),
                    "Reopening a reserved selector and cancelling the pregame must retain the same booking.");
                career = Reload();
                Require(Read<int>(career, "DailyPracticeRemaining") == 0, "Backing out to the opponent picker must not restore another booking.");
                int firstWinner = Play(101);
                career = Reload();
                Require(Read<int>(career, "DailyPracticeRemaining") == 0 && Read<int>(career, "CompletedEveningPracticeCount") == 1 &&
                    !Pass("SelectPracticeOpponent", 102), "The completed genuine result must use up the current day's opportunity.");
                float stress = Read<float>(career, "Stress");
                LegacyPlayerCareerAbilityAllocationValidation.DismissSettlementAllocation(career);
                Require(Pass("TryAdvanceEveningCalendar"), "The authored exhausted-practice line must advance to the next day.");
                career = Reload();
                Require(Read<DateTime>(career, "Date") == new DateTime(2017, 4, 11) && Read<int>(career, "Stamina") == 90 &&
                    Mathf.Approximately(Read<float>(career, "Stress"), stress) && Read<int>(career, "DailyPracticeRemaining") == 1,
                    "Midnight must save the schedule date, restore stamina, preserve stress and reset today's practice count.");
                Require(Pass("TryContinueCareerCalendarTransition"), "April 11 must start its authored morning.");
                float previousExperience = (float)Invoke(career, "AccumulatedExperience", 0);
                int priorUnderstanding = (int)Invoke(career, "HeroUnderstanding", 1);
                for (int line = 0; line < 24 && CurrentAction() != "TrainingPlan"; line++)
                    Require(Pass("Advance", 0), "The original morning practice conversation must advance.");
                Require(Pass("ChooseTrainingPlan", 10001) && Pass("ChooseTrainingHero", 1), "April 11 must use the original plan and hero chooser.");
                for (int line = 0; line < 24 && CurrentAction() != "TrainingResult"; line++)
                    Require(Pass("Advance", 0), "The authored morning choice and award must advance.");
                career = Reload();
                float expectedExperience = previousExperience + 20;
                float earnedExperience = (float)Invoke(career, "AccumulatedExperience", 0);
                int trainingStamina = Read<int>(career, "Stamina");
                Require(trainingStamina == 50 && Mathf.Approximately(earnedExperience, expectedExperience),
                    $"The original training choice grants 20 XP and charges 40 action points. XP {earnedExperience:R}/{expectedExperience:R}, stamina {trainingStamina}/50.");
                Require(Pass("SettleTraining"), "The normal training receipt must settle.");
                career = Reload();
                Require(Mathf.Approximately((float)Invoke(career, "AccumulatedExperience", 0), previousExperience + 24) &&
                    (int)Invoke(career, "HeroUnderstanding", 1) == priorUnderstanding + 5,
                    "Training XP and understanding must persist separately from the April 10 receipts.");
                while (CurrentAction() != "CareerCalendarTransition")
                    Require(LegacyPlayerCareerAbilityAllocationValidation.DismissSettlementAllocation(career) || Pass("Advance", 0),
                        "April 11 must present the original morning ending.");
                FinishNoon();
                career = Reload();
                Require(Read<bool>(career, "CanVisitEveningCoach") && !Read<bool>(career, "CoachAppointmentAvailable"),
                    "The following evening must restore the coach, keeping the same relationship level's response.");
                int secondWinner = Play(102);
                career = Reload();
                Require(Read<int>(career, "CompletedEveningPracticeCount") == 2 && Read<int>(career, "DailyPracticeRemaining") == 0 &&
                    Read<DateTime>(career, "Date") == new DateTime(2017, 4, 11),
                    "Each day must retain its own legitimate result after reloading the second evening.");
                LegacyPlayerCareerAbilityAllocationValidation.DismissSettlementAllocation(career);
                OpenMorning(12, "教练不在");
                string april12 = File.ReadAllText(path);
                VerifyTraining(1, playerBonus: true, teammateBonus: false);
                File.WriteAllText(path, april12);
                career = Reload();
                VerifyTraining(0, playerBonus: false, teammateBonus: true);
                FinishMorning();

                OpenMorning(13, "");
                ChoosePlanAndHero();
                while (CurrentAction() != "TrainingResult")
                    Require(Pass("Advance", 0), "April 13 must keep its normal training.");
                Require(Pass("SettleTraining"), "Normal training should settle.");
                FinishMorning();

                OpenMorning(14, "训练");
                string april14 = File.ReadAllText(path);
                for (int choice = 0; choice < 3; choice++)
                {
                    File.WriteAllText(path, april14);
                    career = Reload();
                    VerifyTraining(choice, playerBonus: choice != 1, teammateBonus: choice != 0);
                }
                while (CurrentAction() != "CareerCalendarTransition")
                    Require(LegacyPlayerCareerAbilityAllocationValidation.DismissSettlementAllocation(career) || Pass("Advance", 0),
                        "The last April 14 branch must reach noon.");
                Require(Pass("TryContinueCareerCalendarTransition") && Read<bool>(career, "IsNoonFreeTime"), "The correct noon slot must open.");
                int beforeMoney = Read<int>(career, "Money"), beforeStamina = Read<int>(career, "Stamina");
                float beforeStress = Read<float>(career, "Stress");
                var freeTimeType = assembly.GetType("ESportsClub.Club.LegacyPlayerCareerFreeTimeView", true);
                var mealKind = type.GetNestedType("MealKind", BindingFlags.NonPublic);
                var hotPot = Enum.Parse(mealKind, "HotPot");
                string noon = File.ReadAllText(path);
                noonByWeekday.Add(DayOfWeek.Friday, noon);
                int orders = 0;
                object travel = null;
                travel = Activator.CreateInstance(freeTimeType, Members, null, new object[]
                {
                    canvas.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                    (Action)(() => { }), (Action)(() => { }), (Action<int>)(kind =>
                    {
                        if (Pass("TryDine", Enum.ToObject(mealKind, kind)))
                            orders++;
                    }),
                    (Action<int, bool>)((site, randomEvent) =>
                    {
                        if (Pass("TryStartOuting", site, randomEvent))
                            Invoke(travel, "ShowOuting", career, Read<object>(career, "Node"));
                    }),
                    (Action<int>)(choice =>
                    {
                        if (!Pass("Advance", choice))
                            return;
                        if (Read<bool>(career, "InNpcDialogue"))
                            Invoke(travel, "ShowNpc", career);
                        else if (Read<bool>(career, "InOuting"))
                            Invoke(travel, "ShowOuting", career, Read<object>(career, "Node"));
                    })
                }, null);
                Invoke(travel, "Show", career);
                yield return null;
                Require(HasSite("网吧") && !HasSite("深夜酒吧"), "The original afternoon map must use actual time conditions.");
                TravelTo("网吧");
                yield return null;
                Click("Enter Free Time Activity");
                yield return null;
                for (int step = 0; step < 10 && !HasOutingChoice(); step++)
                {
                    Click("Advance Free Time Dialogue");
                    yield return null;
                }
                Require(HasOutingChoice() && !Read<bool>(career, "IsNoonFreeTime"), "Starting the actual netbar dialogue must persist its own stage.");
                Click("Career Outing Choice 1");
                Require(Pass("Advance", 0), "The original refusal must return to the same noon slot.");
                career = Reload();
                Require(Read<bool>(career, "IsNoonFreeTime") && Read<int>(career, "Money") == beforeMoney &&
                    (int)Invoke(career, "OutingTrait", 0) == 0, "Leaving the netbar must have no charge or trait reward.");

                VerifyOutings();
                VerifyEveningOuting();
                File.WriteAllText(path, noon);
                career = Reload();
                Require(!Pass("CanOpenRestaurant", 10) && Pass("CanOpenRestaurant", 11) && Pass("CanOpenRestaurant", 12),
                    "The original Wednesday and weekend rules must not be substituted for Friday openings.");
                Invoke(travel, "Show", career);
                yield return null;
                TravelTo("美食街");
                yield return null;
                TravelTo("菜多多快餐店");
                yield return null;
                Click("Enter Free Time Activity");
                yield return null;
                for (int line = 0; line < 5; line++)
                {
                    Click("Advance Free Time Dialogue");
                    yield return null;
                }
                Click("Open Career Restaurant Shop");
                yield return null;
                Click("Increase Career Goods Quantity");
                Click("Increase Career Goods Quantity");
                Click("Confirm Career Goods");
                Require((int)Invoke(career, "FoodCount", 2) == 0, "An unconfirmed purchase must leave the bag unchanged.");
                yield return null;
                Click("Confirm Career Goods");
                yield return null;
                Require((int)Invoke(career, "FoodCount", 2) == 3 && (int)Invoke(career, "FoodStock", 2) == 0,
                    "The actual store UI must consume all three stock units on confirmation.");
                Click("Career Goods Sell Tab");
                yield return null;
                Click("Confirm Career Goods");
                yield return null;
                Click("Confirm Career Goods");
                yield return null;
                Click("Close Career Goods");
                career = Reload();
                Require(Read<int>(career, "Money") == beforeMoney - 250 && (int)Invoke(career, "FoodCount", 2) == 2 &&
                    (int)Invoke(career, "FoodStock", 2) == 0 && !Pass("TryBuyFood", 11, 2, 1),
                    "The original half-price sale changes the bag and cash without replenishing the sold-out store.");
                VerifyFoodWeekend();
                VerifyBarPromotion();
                foreach (var frame in VerifyTrainingShops())
                    yield return frame;
                foreach (var frame in VerifySocialNotices())
                    yield return frame;
                foreach (var frame in VerifyCoachRelationship())
                    yield return frame;
                File.WriteAllText(path, noon);
                career = Reload();
                Invoke(travel, "Show", career);
                yield return null;
                TravelTo("美食街");
                yield return null;
                TravelTo("辣出火火锅店");
                yield return null;
                Click("Enter Free Time Activity");
                yield return null;
                for (int line = 0; line < 5; line++)
                {
                    Click("Advance Free Time Dialogue");
                    yield return null;
                }
                Click("Order Career Lunch");
                Require(orders == 1 && !Pass("TryDine", hotPot), "An original order from the scene can consume the free slot only once.");
                career = Reload();
                Require(Read<int>(career, "Money") == beforeMoney - 50 && Read<int>(career, "Stamina") == Math.Min(90, beforeStamina + 40) &&
                    Mathf.Approximately(Read<float>(career, "Stress"), Mathf.Max(0, beforeStress - 30)),
                    "The original hot pot purchase, recovery and time slot must survive immediate reload.");
                for (int line = 0; line < 6; line++)
                    Require(Pass("Advance", 0), "The original meal and its receipt must advance.");
                Require(Pass("TryContinueCareerCalendarTransition") && Read<bool>(career, "CanVisitFreeTime") &&
                    !Read<bool>(career, "IsNoonFreeTime") && !Pass("TryDine", hotPot),
                    "The meal must reach evening free time without reopening noon dining.");
                Invoke(travel, "Show", career);
                Require(HasSite("深夜酒吧") && !HasSite("网吧") && !HasSite("美食街"),
                    "Night free time must close day-only destinations and open the bar.");
                Invoke(travel, "Hide");
                var automatic = Enum.Parse(type.GetNestedType("LadderControl", BindingFlags.NonPublic), "Automatic");
                for (int game = 0; game < 6; game++)
                {
                    Require(Pass("TrySelectLadderHero", 1, 19000 + game),
                        "The original meal should grant enough action points to start all six evening ladder games.");
                    var chess = (LegacyCareerChessBoard)Invoke(career, "TryStartLadderBoard", automatic);
                    for (int step = 0; step < 6000 && !chess.IsComplete; step++)
                    {
                        if (chess.Capture().ActiveIndex < 0)
                            chess.Advance(1f);
                        else
                            chess.TryAutoTurn();
                    }
                    Require(chess.IsComplete && Pass("TryRecordLadderResult", chess) && Pass("TryConfirmLadderResult"),
                        "Each evening ladder game must finish and settle live before exercise validation continues.");
                    LegacyPlayerCareerAbilityAllocationValidation.DismissSettlementAllocation(career);
                    career = Reload();
                }
                Require(Read<int>(career, "Stamina") == 30 && Pass("TryAdvanceEveningCalendar"),
                    "The saved same-day meal allowance must permit six matches before daily reset.");
                career = Reload();
                Require(Read<DateTime>(career, "Date") == new DateTime(2017, 4, 15) && Read<int>(career, "Stamina") == 90,
                    "A later day must accept the six recorded ladder receipts and reset meal recovery.");
                foreach (var (kind, destination, expectedExp, expectedUnderstanding) in new[]
                {
                    ("FastFood", "菜多多快餐店", 1f, 2), ("Noodles", "康帅傅牛肉面馆", 2f, 1)
                })
                {
                    File.WriteAllText(path, noon);
                    career = Reload();
                    Require(Pass("TryDine", Enum.Parse(mealKind, kind)), "The original meal branch should make its actual purchase.");
                    career = Reload();
                    for (int line = 0; line < 5; line++)
                        Require(Pass("Advance", 0), "Each meal script should deliver its saved ending and receipt.");
                    Require(Pass("TryContinueCareerCalendarTransition"), "The meal should open the next time slot.");
                    Require(Read<int>(career, "Money") == beforeMoney - 50 && Read<int>(career, "Stamina") == 90,
                        "Each original meal should have one charge and restore action points.");
                    float startExp = (float)Invoke(career, "AccumulatedExperience", 0);
                    int startUnderstanding = (int)Invoke(career, "HeroUnderstanding", 1);
                    string prepared = File.ReadAllText(path);
                    bool won = false;
                    for (int seed = 19000; seed < 19016 && !won; seed++)
                    {
                        File.WriteAllText(path, prepared);
                        career = Reload();
                        Require(Pass("TrySelectLadderHero", 1, seed), "The actual ladder should accept the selected hero.");
                        var board = (LegacyCareerChessBoard)Invoke(career, "TryStartLadderBoard", automatic);
                        for (int i = 0; i < 6000 && !board.IsComplete; i++)
                            if (board.Capture().ActiveIndex < 0)
                                board.Advance(1f);
                            else
                                board.TryAutoTurn();
                        Require(board.IsComplete, "The meal test ladder game must reach an actual ending.");
                        if (board.Outcome.WinnerSide != 0)
                            continue;
                        won = true;
                        Require(Pass("TryRecordLadderResult", board) && Pass("TryConfirmLadderResult"), "The actual victory must pay once.");
                        career = Reload();
                        Require(Mathf.Approximately((float)Invoke(career, "AccumulatedExperience", 0), startExp + expectedExp) &&
                            (int)Invoke(career, "HeroUnderstanding", 1) == startUnderstanding + expectedUnderstanding,
                            destination + " must keep the original day's exact bonus after reloading.");
                    }
                    Require(won, destination + " must yield an actual ladder victory for the reward check.");
                }
                Debug.Log($"Original career calendar Play Mode passed. Coach appointment and April 10/11 native friendlies ({firstWinner}/{secondWinner}); April 12/14 original dialogue, five choices, saved bonuses, hot pot and six ladder saves. Three meals and original buffs validated.");

                bool HasSite(string destination) => Sites().Any(button => button.GetComponentInChildren<Text>().text == destination);

                void TravelTo(string destination) => Click(Sites().Single(button => button.GetComponentInChildren<Text>().text == destination).name);

                IEnumerable<Button> Sites() => canvas.GetComponentsInChildren<Button>().Where(button => button.name.StartsWith("Free Time Site", StringComparison.Ordinal));

                void OpenMorning(int dayNumber, string firstLine)
                {
                    Require(Pass("TryAdvanceEveningCalendar") && Pass("TryContinueCareerCalendarTransition"),
                        "The next date must open at the scheduled morning.");
                    career = Reload();
                    Require(Read<DateTime>(career, "Date") == new DateTime(2017, 4, dayNumber) &&
                        Read<string>(Read<object>(career, "Node"), "text").Contains(firstLine),
                        "The actual morning must reload at the first authored dialogue.");
                }

                void ChoosePlanAndHero()
                {
                    for (int line = 0; line < 24 && CurrentAction() != "TrainingPlan"; line++)
                        Require(Pass("Advance", 0), "The morning dialogue should advance to the training plan.");
                    Require(Pass("ChooseTrainingPlan", 10001) && Pass("ChooseTrainingHero", 1),
                        "The morning should retain the original training plan and hero picker.");
                }

                void VerifyTraining(int choice, bool playerBonus, bool teammateBonus)
                {
                    float playerBefore = (float)Invoke(career, "AccumulatedExperience", 0);
                    float teammateBefore = (float)Invoke(career, "AccumulatedExperience", 18);
                    ChoosePlanAndHero();
                    career = Reload();
                    for (int line = 0; line < 12 && Read<string[]>(Read<object>(career, "Node"), "choices")?.Length is not > 0; line++)
                        Require(Pass("Advance", 0), "The new exercise must open its original branch.");
                    career = Reload();
                    Require(Read<string[]>(Read<object>(career, "Node"), "choices")?.Length > choice &&
                        Pass("Advance", choice), "Each original exercise choice must be selectable after load.");
                    for (int line = 0; line < 12 && CurrentAction() != "TrainingResult"; line++)
                        Require(Pass("Advance", 0), "The original exercise must conclude at its training receipt.");
                    career = Reload();
                    Require(Pass("SettleTraining"), "Each original exercise branch must settle its training.");
                    career = Reload();
                    Require(Mathf.Approximately((float)Invoke(career, "AccumulatedExperience", 0), playerBefore + (playerBonus ? 7.2f : 4f)) &&
                        Mathf.Approximately((float)Invoke(career, "AccumulatedExperience", 18), teammateBefore + (teammateBonus ? 7.2f : 4f)),
                        "The 80% exercise bonus must survive reloading and apply to the original recipients once.");
                }

                void FinishMorning(bool captureNoon = true)
                {
                    while (CurrentAction() != "CareerCalendarTransition")
                        Require(LegacyPlayerCareerAbilityAllocationValidation.DismissSettlementAllocation(career) || Pass("Advance", 0),
                            "The morning ending must advance after settlement.");
                    FinishNoon(captureNoon);
                }

                void FinishNoon(bool captureNoon = true)
                {
                    Require(Pass("TryContinueCareerCalendarTransition") && Read<bool>(career, "IsNoonFreeTime"),
                        "The original morning needs to reach noon.");
                    if (captureNoon)
                        noonByWeekday.Add(Read<DateTime>(career, "Date").DayOfWeek, File.ReadAllText(path));
                    Require(Pass("Advance", 0) && Pass("TryContinueCareerCalendarTransition"),
                        "The midday and evening slots must remain available.");
                }

                bool HasOutingChoice() => Read<string[]>(Read<object>(career, "Node"), "choices") is { Length: > 0 };

                void VerifyOutings()
                {
                    foreach (var (site, trait, cost) in new[] { (6, 0, 0), (7, 4, 0), (14, 1, 50), (15, 2, 50), (16, 3, 50) })
                    {
                        File.WriteAllText(path, noon);
                        career = Reload();
                        Require(Pass("TryStartOuting", site, false) && !Pass("TryStartOuting", site, false),
                            "A single active dialogue must exclude another outing.");
                        WalkOuting(site == 7 ? new[] { 1, 0 } : new[] { 0, 0 });
                        Require(Read<int>(career, "Money") == beforeMoney - cost && (int)Invoke(career, "OutingTrait", trait) == 10 &&
                            Read<string>(Read<object>(career, "Node"), "id") == "calendar:evening:transition",
                            $"Site {site} must use the authored charge and trait award and end noon exactly once.");
                    }

                    File.WriteAllText(path, noon);
                    career = Reload();
                    UnityEngine.Random.InitState(128);
                    int fans = Read<int>(career, "CareerFans");
                    Require(Pass("TryStartOuting", 14, false), "The bookstore must open on a normal weekday.");
                    int bookChoices = 0;
                    for (int step = 0; step < 24 && !Read<bool>(career, "OutingPhone"); step++)
                    {
                        if (Read<string>(Read<object>(career, "Node"), "id") == "calendar:outing:14:0:52")
                        {
                            string beforePost = File.ReadAllText(path);
                            var beforeRoll = UnityEngine.Random.state;
                            using (new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                            {
                                bool failed = false;
                                try { Pass("Advance", 0); }
                                catch (TargetInvocationException error) when (error.InnerException is IOException) { failed = true; }
                                Require(failed && File.ReadAllText(path) == beforePost && beforeRoll.Equals(UnityEngine.Random.state),
                                    "A write lock must preserve the story, money, reward and random stream until the successful retry.");
                            }
                        }
                        int choice = HasOutingChoice() ? bookChoices++ : 0;
                        Require(Pass("Advance", choice), "The original bookstore choices must reach the social post.");
                        career = Reload();
                    }
                    int added = Read<int>(career, "CareerFans") - fans;
                    Require(Read<bool>(career, "OutingPhone") && added is >= 45 and <= 54 &&
                        !string.IsNullOrEmpty(Read<string>(career, "OutingPost")) && (int)Invoke(career, "OutingTrait", 1) == 5,
                        "The original alternative must persist the one rolled post award and five intelligence.");
                    WalkOuting(Array.Empty<int>());
                    Require(Read<int>(career, "CareerFans") == fans + added && Read<int>(career, "Money") == beforeMoney - 50,
                        "Completing the post and advancing the time must not pay the outing again.");

                    foreach (var (site, day) in new[] { (6, DayOfWeek.Thursday), (7, DayOfWeek.Friday), (14, DayOfWeek.Friday),
                         (15, DayOfWeek.Wednesday), (16, DayOfWeek.Thursday) })
                    {
                        var rollSeeds = Enumerable.Range(1, 150).GroupBy(seed =>
                        {
                            UnityEngine.Random.InitState(seed);
                            return UnityEngine.Random.Range(0, 5);
                        }).Select(roll => (Choice: Math.Min(roll.Key + 1, 4), Seed: roll.First())).ToArray();
                        Require(rollSeeds.Length == 5 && rollSeeds.Count(roll => roll.Choice == 4) == 2,
                            "All five inclusive random values must enter the four authored variants, including both final-branch values.");
                        foreach (var (variant, seed) in rollSeeds)
                            foreach (int answer in new[] { 0, 1 })
                            {
                                File.WriteAllText(path, noonByWeekday[day]);
                                career = Reload();
                                UnityEngine.Random.InitState(seed);
                                Require(Pass("TryStartOuting", site, true), $"Site {site} must offer its encounter on {day}.");
                                career = Reload();
                                Require(Read<string>(Read<object>(career, "Node"), "id").StartsWith($"calendar:outing:{site}:{variant}:", StringComparison.Ordinal),
                                    "A loaded random dialogue must retain its original rolled branch.");
                                float judgement = (float)Invoke(career, "CareerBattleAbility", 4);
                                WalkOuting(new[] { answer });
                                if (site == 6 && variant == 4 && answer == 0)
                                    Require((float)Invoke(career, "CareerBattleAbility", 4) == judgement - 1,
                                        "The netbar's easy-match branch must post the original judgement penalty to live match abilities.");
                            }
                    }
                    File.WriteAllText(path, noon);
                    career = Reload();
                    Require(!Pass("TryStartOuting", 6, true) && !Pass("TryStartOuting", 15, true),
                        "A legal noon location must still hide its encounter on the wrong weekday.");
                    VerifyLowFunds();
                    Debug.Log("Original free-time outings passed: five repeatable activities, both choices in twenty weekday encounters, saved cash, traits and SNS rewards.");
                }

                void VerifyLowFunds()
                {
                    var original = type.GetProperty("Original", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
                    var startMoney = original.GetType().GetField("startingMoney");
                    int startingBalance = (int)startMoney.GetValue(original);
                    try
                    {
                        startMoney.SetValue(original, startingBalance - beforeMoney + 25);
                        foreach (int site in new[] { 14, 15, 16 })
                        {
                            File.WriteAllText(path, noon);
                            career = Reload();
                            Require(Read<int>(career, "Money") == 25 && Pass("TryStartOuting", site, false),
                                "Every purchase fixture must begin with only 25G.");
                            WalkOuting(new[] { 0, 0 });
                            Require(Read<int>(career, "Money") == (site == 15 ? -25 : 25),
                                "The bookstore and cinema must enforce the money checks and the gym must retain its authored direct charge.");
                        }
                    }
                    finally { startMoney.SetValue(original, startingBalance); }
                }

                void VerifyEveningOuting()
                {
                    string wednesday = noonByWeekday[DayOfWeek.Wednesday].Replace("\"teamPressureVersion\":0", "\"teamPressureVersion\":1");
                    File.WriteAllText(path, wednesday);
                    career = Reload();
                    Require(Pass("Advance", 0) && Pass("TryContinueCareerCalendarTransition") && Pass("TryOpenEveningPracticeOpponents"),
                        "The dinner fixture must open a real Wednesday friendly.");
                    Play(101);
                    career = Reload();
                    LegacyPlayerCareerAbilityAllocationValidation.DismissSettlementAllocation(career);
                    career = Reload();
                    var members = (IReadOnlyList<int>)Invoke(career, "TeamMembers");
                    var pressure = members.ToDictionary(id => id, id => (float)Invoke(career, "MatchOpeningStress", id));
                    Require(pressure.Any(member => member.Key != 0 && member.Value > 0f) && Read<bool>(career, "CanVisitFreeTime"),
                        "A genuine match needs to retain positive teammate pressure and allow the team outing after settlement.");
                    string afterFriendly = File.ReadAllText(path);
                    int before = Read<int>(career, "Money");

                    Require(Pass("TryStartOuting", 7, false), "The original nighttime barbecue dialogue must open after the friendly.");
                    WalkOuting(new[] { 0, 1 });
                    Require(Read<int>(career, "Money") == before && Read<DateTime>(career, "Date") == new DateTime(2017, 4, 12) &&
                        pressure.All(member => (float)Invoke(career, "MatchOpeningStress", member.Key) == member.Value),
                        "Refusing the bill must retain the evening, funds and the actual previous match pressure.");

                    File.WriteAllText(path, afterFriendly);
                    career = Reload();
                    Require(Pass("TryStartOuting", 7, false), "The original barbeque shopkeeper must be available in the evening.");
                    WalkOuting(new[] { 0, 0 });
                    Require(Read<int>(career, "Money") == before - 300 && Read<DateTime>(career, "Date") == new DateTime(2017, 4, 13) &&
                        !Pass("TryStartOuting", 7, false), "A single original dinner must charge 300G and advance to the next day.");
                    var reduced = pressure.ToDictionary(member => member.Key, member => Mathf.Max(0f, member.Value - 60));
                    Require(reduced.All(member => Mathf.Approximately((float)Invoke(career, "MatchOpeningStress", member.Key), member.Value)),
                        "Every active or benched club member must keep the original clamped -60 pressure after the date changes.");
                    string afterDinner = File.ReadAllText(path);

                    OpenNextFriendly(reduced);
                    File.WriteAllText(path, afterFriendly);
                    career = Reload();
                    Require(Pass("TryAdvanceEveningCalendar"), "The same night without the meal must still advance normally.");
                    OpenNextFriendly(pressure);
                    Debug.Log("Original evening barbecue passed: refusal and 300G team dinner, -60 pressure across reload, both follow-up native match openings.");

                    void OpenNextFriendly(IReadOnlyDictionary<int, float> expected)
                    {
                        Require(Pass("TryContinueCareerCalendarTransition"), "April 13 must open at the saved morning.");
                        ChoosePlanAndHero();
                        for (int step = 0; step < 18 && CurrentAction() != "TrainingResult"; step++)
                            Require(Pass("Advance", 0), "The original Thursday training must progress.");
                        Require(Pass("SettleTraining"), "Thursday training must settle before the real follow-up game.");
                        FinishMorning(captureNoon: false);
                        Require(Pass("TryOpenEveningPracticeOpponents"), "The next evening must allow a new friendly.");
                        Play(102, expected);
                    }
                }

                void WalkOuting(IEnumerable<int> choices)
                {
                    var selected = new Queue<int>(choices);
                    for (int step = 0; step < 90 && Read<bool>(career, "InOuting"); step++)
                    {
                        var nodeChoices = Read<string[]>(Read<object>(career, "Node"), "choices");
                        int choice = nodeChoices is { Length: > 0 } && selected.Count > 0
                            ? Math.Min(selected.Dequeue(), nodeChoices.Length - 1) : 0;
                        Require(Pass("Advance", choice), "An original outing must advance every reachable choice.");
                        career = Reload();
                    }
                    Require(!Read<bool>(career, "InOuting"), "Every checked outing branch must terminate.");
                }

                void VerifyFoodWeekend()
                {
                    var checkpointType = type.GetNestedType("Checkpoint", BindingFlags.NonPublic);
                    var calendarField = checkpointType.GetField("calendar");
                    var saved = JsonUtility.FromJson(File.ReadAllText(path), checkpointType);
                    var friday = calendarField.GetValue(saved);
                    var receiptField = friday.GetType().GetField("foodReceipts");
                    string qualified = (string)typeof(LegacyPlayerCareerInterviewValidation)
                        .GetMethod("WriteWonWeekend", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { directory });
                    var weekendSave = JsonUtility.FromJson(File.ReadAllText(qualified), checkpointType);
                    var weekend = calendarField.GetValue(weekendSave);
                    receiptField.SetValue(weekend, receiptField.GetValue(friday));
                    calendarField.SetValue(weekendSave, weekend);
                    File.WriteAllText(path, JsonUtility.ToJson(weekendSave));
                    career = Reload();
                    for (int step = 0; step < 20 && !Read<bool>(career, "IsNoonFreeTime"); step++)
                        Require(CurrentAction() == "CareerCalendarTransition" ? Pass("TryContinueCareerCalendarTransition") : Pass("Advance", 0),
                            "The witnessed qualifier win must reach Sunday free time.");
                    Require(Read<DateTime>(career, "Date") == new DateTime(2017, 4, 16) &&
                        (int)Invoke(career, "FoodStock", 2) == 3 && (int)Invoke(career, "FoodCount", 2) == 2 &&
                        Pass("CanOpenRestaurant", 10) && !Pass("CanOpenRestaurant", 11),
                        "Sunday must restock sold-out Friday inventory and retain the two carried items.");

                    int cash = Read<int>(career, "Money");
                    var original = type.GetProperty("Original", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
                    var startingCash = original.GetType().GetField("startingMoney");
                    int openingCash = (int)startingCash.GetValue(original);
                    try
                    {
                        startingCash.SetValue(original, openingCash - cash + 100);
                        Require(!Pass("TryBuyFood", 10, 1, 1), "The original store refuses a purchase whose exact price equals available cash.");
                    }
                    finally { startingCash.SetValue(original, openingCash); }
                    Require(Pass("TryBuyFood", 10, 1, 2), "Two in-stock gifts must be purchasable in the Sunday store.");
                    career = Reload();
                    Require((int)Invoke(career, "FoodCount", 1) == 2 && (int)Invoke(career, "FoodStock", 1) == 1 &&
                        Read<int>(career, "Money") == cash - 200 && !Pass("TryGiftFood", 1, -1),
                        "The purchase must survive reload and a recipient outside the team must be rejected.");
                    int teammate = ((IReadOnlyList<int>)Invoke(career, "TeamMembers")).First(member => member != 0);
                    float selfStress = Read<float>(career, "Stress");
                    Require(Pass("TryGiftFood", 1, teammate) && Pass("TryGiftFood", 1, 0), "The special food can be used on a teammate and on oneself.");
                    career = Reload();
                    Require(!Pass("TryGiftFood", 1, 0) && (int)Invoke(career, "FoodCount", 1) == 0 &&
                        Read<int>(career, "Money") == cash - 200 && Mathf.Approximately(Read<float>(career, "Stress"), Mathf.Max(0, selfStress - 60)),
                        "The actual bag applies the shared -60 pressure payload to oneself and consumes exactly one unit per gift.");
                    Require(Pass("Advance", 0) && Pass("TryContinueCareerCalendarTransition") && Pass("TryOpenEveningPracticeOpponents"),
                        "Using food at noon must leave the evening practice entry open.");
                    Play(101, spiritReduction: new[] { 0, teammate });
                    Debug.Log("Original restaurant shelves passed: Friday buy/sell, Sunday restock, exact-cash rejection, saved gifts and native spirit carry.");
                }

                void VerifyBarPromotion()
                {
                    File.WriteAllText(path, noonByWeekday[DayOfWeek.Wednesday]);
                    career = Reload();
                    Require(Pass("Advance", 0) && Pass("TryContinueCareerCalendarTransition") && Pass("TryStartOuting", 1, false),
                        "The bar promoter must be reachable on Wednesday evening.");
                    WalkOuting(new[] { 0 });
                    Require(Read<int>(career, "CareerFans") < 1000 && Read<DateTime>(career, "Date") == new DateTime(2017, 4, 12),
                        "Insufficient fans must follow the original refusal without consuming the evening.");

                    var final = LegacyPlayerCareerJuneValidation.WriteCityFinalSlots(directory);
                    File.WriteAllText(path, final.Noon);
                    career = Reload();
                    var wednesday = new DateTime(2017, 6, 14);
                    LegacyPlayerCareerJuneValidation.Reach(path, ref career, wednesday, "evening3:free");
                    string before = File.ReadAllText(path);
                    int fans = Read<int>(career, "CareerFans"), money = Read<int>(career, "Money");
                    int previousLevel = Read<int>(career, "CareerSocialLevel");
                    float stress = Read<float>(career, "Stress");
                    Require(fans >= 1000 && Pass("CanStartOuting", 1, false), "The June scenario must have enough fans for the actual promotion.");
                    Require(Pass("TryStartOuting", 1, false), "The original approach must open.");
                    WalkOuting(new[] { 1 });
                    Require(Read<int>(career, "CareerFans") == fans && Read<int>(career, "Money") == money && Read<DateTime>(career, "Date") == wednesday,
                        "Declining promotion must preserve cash, fans, and the date.");

                    foreach (bool success in new[] { true, false })
                    {
                        File.WriteAllText(path, before);
                        career = Reload();
                        Require(Pass("TryStartOuting", 1, false), "Each actual promotion trial must start from the same valid checkpoint.");
                        int seed = Enumerable.Range(1, 150).First(value =>
                        {
                            UnityEngine.Random.InitState(value);
                            return (UnityEngine.Random.Range(1, 101) <= 10) == success;
                        });
                        UnityEngine.Random.InitState(seed);
                        WalkOuting(new[] { 0 });
                        Require(Read<int>(career, "CareerFans") == fans - 1000 && Read<int>(career, "Money") == money + (success ? 800 : 0) &&
                            Mathf.Approximately(Read<float>(career, "Stress"), Mathf.Min(90, stress + (success ? 10 : 90))) &&
                            Read<DateTime>(career, "Date") == wednesday.AddDays(1),
                            "The original inclusive roll must durably post only the resolved cash, fan cost, and capped stress, then advance the day.");
                        if (Read<int>(career, "CareerSocialLevel") < previousLevel)
                        {
                            var last = Read<IEnumerable>(career, "CareerSocialHistory").Cast<object>().First();
                            Require(Read<int>(last, "change") == -1 && Read<int>(last, "level") == Read<int>(career, "CareerSocialLevel"),
                                "FansChange must post the original rank downgrade on the promotion date.");
                        }
                        LegacyPlayerCareerJuneValidation.Reach(path, ref career, wednesday.AddDays(1), "evening3:free");
                        Require(!Pass("CanStartOuting", 1, false), "The bar promoter must be absent on Thursday.");
                    }
                    Debug.Log("Original bar promotion passed: weekday gate, insufficient fans and refusal, and both saved real roll outcomes.");
                }

                IEnumerable VerifyTrainingShops()
                {
                    var final = LegacyPlayerCareerJuneValidation.WriteCityFinalSlots(directory);
                    var june = new DateTime(2017, 6, 14);
                    File.WriteAllText(path, final.Noon);
                    career = Reload();
                    LegacyPlayerCareerJuneValidation.Reach(path, ref career, june, "calendar:noon:free");
                    Require(Invoke(career, "TrainingShopAt", 1) == null && !Pass("TryBuyTraining", 14, 12018),
                        "The bar merchant is closed at noon and the bookstore requires June intelligence level three.");
                    Invoke(travel, "Show", career);
                    yield return null;
                    TravelTo("购物广场");
                    yield return null;
                    TravelTo("闲适书馆");
                    foreach (var frame in MerchantDialogue())
                        yield return frame;
                    Require(!Shown("Career Training Plan Stock"), "A visitor below the trait requirement must hear the refusal.");
                    Click("Close Career Training Shop");
                    Invoke(travel, "Hide");

                    // Seed only the visitor's trait and fan prerequisites. Purchases, training, and
                    // the interactions with the salary and calendar run through the actual game.
                    var start = new DateTime(2017, 4, 10);
                    int currentFans = Read<int>(career, "CareerFans");
                    int fanCount = Math.Max(0, (4100 - currentFans + 199) / 200);
                    var prerequisites = new List<(int Day, string Node, int Amount)>();
                    AddPrerequisite(new DateTime(2017, 6, 8), "calendar:outing:6:0:30", 10, 20);
                    AddPrerequisite(new DateTime(2017, 6, 8), "calendar:outing:6:2:22", 200, fanCount);
                    AddPrerequisite(new DateTime(2017, 6, 9), "calendar:outing:14:0:38", 10, 18);
                    var checkpointType = type.GetNestedType("Checkpoint", BindingFlags.NonPublic);
                    var calendarField = checkpointType.GetField("calendar");
                    var checkpoint = JsonUtility.FromJson(File.ReadAllText(path), checkpointType);
                    var calendar = calendarField.GetValue(checkpoint);
                    var receipts = calendar.GetType().GetField("outingReceipts");
                    var existing = (Array)receipts.GetValue(calendar);
                    Require(existing == null || existing.Length == 0, "Expected an outing-free June fixture.");
                    var receiptType = receipts.FieldType.GetElementType();
                    var seeded = Array.CreateInstance(receiptType, prerequisites.Count);
                    for (int index = 0; index < prerequisites.Count; index++)
                    {
                        var (day, node, amount) = prerequisites[index];
                        var receipt = Activator.CreateInstance(receiptType);
                        receiptType.GetField("day").SetValue(receipt, day);
                        receiptType.GetField("node").SetValue(receipt, node);
                        receiptType.GetField("amount").SetValue(receipt, (float)amount);
                        seeded.SetValue(receipt, index);
                    }
                    receipts.SetValue(calendar, seeded);
                    calendarField.SetValue(checkpoint, calendar);
                    File.WriteAllText(path, JsonUtility.ToJson(checkpoint));
                    career = Reload();
                    int money = Read<int>(career, "Money"), fans = Read<int>(career, "CareerFans");
                    Require(fans >= 4100 && (int)Invoke(career, "OutingTrait", 0) == 200 &&
                        (int)Invoke(career, "OutingTrait", 1) == 180, "The seeded purchase prerequisites must survive reload.");
                    Invoke(travel, "Show", career);
                    yield return null;
                    TravelTo("购物广场");
                    yield return null;
                    TravelTo("闲适书馆");
                    foreach (var frame in MerchantDialogue())
                        yield return frame;
                    Click("Advance Career Training Merchant");
                    yield return null;
                    Click("Select Career Training Offer 1");
                    Click("Buy Career Training Plan");
                    Require(Read<int>(career, "Money") == money, "Selecting purchase confirmation must not charge yet.");
                    Click("Buy Career Training Plan");
                    Click("Close Career Training Shop");
                    Invoke(travel, "Hide");
                    career = Reload();
                    Require(Read<int>(career, "Money") == money - 6000 && !Pass("TryBuyTraining", 14, 12018) &&
                        Invoke(career, "TrainingShopAt", 14) != null,
                        "The June support plan must be unlocked once for 6000G without using the noon outing.");

                    LegacyPlayerCareerJuneValidation.Reach(path, ref career, june, "evening3:free");
                    int noticesBeforePurchase = Read<IEnumerable>(career, "CareerSocialHistory").Cast<object>().Count();
                    Invoke(travel, "Show", career);
                    yield return null;
                    TravelTo("深夜酒吧");
                    foreach (var frame in MerchantDialogue())
                        yield return frame;
                    Click("Buy Career Training Plan");
                    Click("Buy Career Training Plan");
                    Click("Close Career Training Shop");
                    Invoke(travel, "Hide");
                    career = Reload();
                    Require(Read<int>(career, "CareerFans") == fans - 4000 && !Pass("TryBuyTraining", 1, 12113) &&
                        !Pass("TryBuyTraining", 1, 12101) && Read<int>(career, "Money") == money - 6000 &&
                        Read<IEnumerable>(career, "CareerSocialHistory").Cast<object>().Count() == noticesBeforePurchase,
                        "The June fan plan must charge only 4000 fans, and all prior-month offers must be closed.");

                    var nextDay = june.AddDays(1);
                    LegacyPlayerCareerJuneValidation.Reach(path, ref career, nextDay, "calendar:train:plan");
                    string morning = File.ReadAllText(path);
                    object training = Activator.CreateInstance(assembly.GetType("ESportsClub.Club.LegacyPlayerCareerTrainingView", true),
                        Members, null, new object[]
                        {
                            canvas.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                            (Action<Func<bool>>)(proceed => Require(proceed(), "Paid training UI must commit the selected action.")),
                            (Action)(() => { })
                        }, null);
                    foreach (int plan in new[] { 20609, 30201 })
                    {
                        File.WriteAllText(path, morning);
                        career = Reload();
                        int priorFans = Read<int>(career, "CareerFans");
                        int priorTrait = (int)Invoke(career, "OutingTrait", 0);
                        Invoke(training, "Show", career);
                        yield return null;
                        Click($"Select Player Career Training Plan {plan}");
                        Click("Confirm Player Career Training Plan");
                        career = Reload();
                        int allowed = Enumerable.Range(1, 60).First(id => Pass("CanTrainHero", id));
                        int excluded = Enumerable.Range(1, 60).First(id => !Pass("CanTrainHero", id));
                        Invoke(training, "Show", career);
                        yield return null;
                        Require(!Pass("ChooseTrainingHero", excluded) &&
                            !canvas.GetComponentsInChildren<Button>().Any(button => button.name == $"Select Player Career Training Hero {excluded}"),
                            "The hero chooser and model must both exclude other roles.");
                        Click($"Select Player Career Training Hero {allowed}");
                        yield return null;
                        Click("Confirm Player Career Training Hero");
                        Invoke(training, "Hide");
                        int priorUnderstanding = (int)Invoke(career, "HeroUnderstanding", allowed);
                        int understanding = Read<int>(Read<object>(career, "ActiveCareerTrainingPlan"), "understand");
                        float priorExperience = (float)Invoke(career, "AccumulatedExperience", 0);
                        LegacyPlayerCareerJuneValidation.Reach(path, ref career, nextDay, "calendar:train:result");
                        Require(Read<int>(career, "Stamina") == 0 &&
                            Read<int>(career, "CareerFans") == priorFans - (plan == 30201 ? 50 : 0) &&
                            (int)Invoke(career, "OutingTrait", 0) == priorTrait - (plan == 20609 ? 12 : 0) &&
                            (int)Invoke(career, "OutingTrait", 1) == 180,
                            "The result checkpoint must persist the original stamina and fan or virtue cost exactly once.");
                        float experience = (float)Invoke(career, "AprilTrainingReward", 0);
                        Require(Pass("SettleTraining"), "The paid training round must settle.");
                        career = Reload();
                        Require((int)Invoke(career, "HeroUnderstanding", allowed) == priorUnderstanding + understanding &&
                            Mathf.Approximately((float)Invoke(career, "AccumulatedExperience", 0), priorExperience + experience),
                            "Reloading the paid training result must preserve the earned experience and hero understanding.");
                        LegacyPlayerCareerJuneValidation.Reach(path, ref career, nextDay.AddDays(1), "calendar:day:transition");
                        Require((int)Invoke(career, "HeroUnderstanding", allowed) == priorUnderstanding + understanding,
                            "The spent plan and its hero must remain valid in historical training after midnight.");
                    }
                    Debug.Log("Original training plan merchants passed: named locations, June stock, dialogue refusal, cash and fan purchases, paid training, and prior-day save reload.");

                    IEnumerable MerchantDialogue()
                    {
                        foreach (string button in new[] { "Open Career Training Merchant", "Advance Career Training Merchant",
                                     "Advance Career Training Merchant", "Accept Career Training Merchant" })
                        {
                            yield return null;
                            Click(button);
                        }
                        yield return null;
                    }

                    void AddPrerequisite(DateTime date, string node, int amount, int count)
                    {
                        for (int index = 0; index < count; index++)
                            prerequisites.Add(((date - start).Days, node, amount));
                    }
                }

                IEnumerable VerifySocialNotices()
                {
                    string qualified = (string)typeof(LegacyPlayerCareerInterviewValidation)
                        .GetMethod("WriteWonWeekend", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { directory });
                    File.WriteAllText(path, File.ReadAllText(qualified));
                    career = Reload();
                    var april = new DateTime(2017, 4, 17);
                    LegacyPlayerCareerJuneValidation.Reach(path, ref career, april, "calendar:noon:free", previewInterview: 3);
                    career = Reload();
                    var latest = Read<IEnumerable>(career, "CareerSocialHistory").Cast<object>().Single();
                    int level = Read<int>(career, "CareerSocialLevel");
                    Require(Read<int>(career, "CareerFans") == 300 && level == 2 &&
                        Read<int>(latest, "level") == level && Read<int>(latest, "change") == 1 &&
                        Read<int>(latest, "second") is >= 8 * 3600 and < 15 * 3600,
                        "The original 300-fan interview must record just the rank upgrade in the morning posting window.");
                    object social = Activator.CreateInstance(assembly.GetType("ESportsClub.Club.LegacyPlayerCareerSocialView", true),
                        Members, null, new object[] { canvas.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") }, null);
                    Invoke(social, "Show", career);
                    yield return null;
                    string line = canvas.GetComponentsInChildren<Text>().Single(item => item.name == "Player Career Social Notice 0").text;
                    Require(line.StartsWith("04/17 ", StringComparison.Ordinal) && line.Contains("升级到 2　社交新人"),
                        "The social history must render the persisted interview upgrade at its original rank.");
                    Click("Close Player Career Social");
                    Require(Pass("Advance", 0), "Closing the feed must leave the current scene intact.");
                    career = Reload();
                    Require(Read<IEnumerable>(career, "CareerSocialHistory").Cast<object>().Count() == 1,
                        "Continuing from the loaded interview day must not post duplicates.");
                    Debug.Log("Original career social history passed: interview rank upgrade, reload, displayed title, and no duplicate on advance.");
                }

                object Reload()
                {
                    var store = Activator.CreateInstance(storeType, Members, null, new object[] { directory, name }, null);
                    return Activator.CreateInstance(type, Members, null, new[] { store, Invoke(store, "Load") }, null);
                }

                IEnumerable VerifyCoachRelationship()
                {
                    string qualified = (string)typeof(LegacyPlayerCareerInterviewValidation)
                        .GetMethod("WriteWonWeekend", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { directory });
                    File.WriteAllText(path, File.ReadAllText(qualified));
                    career = Reload();
                    var aprilWednesday = new DateTime(2017, 4, 19);
                    LegacyPlayerCareerJuneValidation.Reach(path, ref career, aprilWednesday, "calendar:noon:free");
                    Invoke(travel, "BindNpcVisits", (Action<int, int>)((scene, npc) =>
                    {
                        Require(Pass("TryStartNpc", scene, npc), "The authored NPC visit must be playable.");
                        Invoke(travel, "ShowNpc", career);
                    }));
                    Invoke(travel, "Show", career);
                    yield return null;
                    TravelTo("战队基地");
                    yield return null;
                    TravelTo("选手宿舍");
                    yield return null;
                    Click(canvas.GetComponentsInChildren<Button>().Single(button =>
                        button.name.StartsWith("Talk to Career NPC ", StringComparison.Ordinal) &&
                        button.GetComponentInChildren<Text>().text == "网络喷子").name);
                    career = Reload();
                    Require(Read<bool>(career, "InNpcDialogue") && Read<int>(career, "NpcDialogueScene") == 5,
                        "The original dormitory visitor must be reachable and reloadable at scene five.");
                    bool dormReward = false;
                    for (int lineIndex = 0; Read<bool>(career, "InNpcDialogue") && lineIndex < 72; lineIndex++)
                    {
                        var line = Read<object>(career, "ActiveNpcLine");
                        dormReward |= (Read<string>(line, "text") ?? "").Contains("关系等级升到 1");
                        Require(Pass("Advance", 0), "The authored dormitory visit must continue to its relationship result.");
                        career = Reload();
                    }
                    Require(dormReward && !Read<bool>(career, "InNpcDialogue"), "The dormitory visitor must post the original level-one talent.");
                    var checkpointType = type.GetNestedType("Checkpoint", BindingFlags.NonPublic);
                    var calendarField = checkpointType.GetField("calendar");
                    var previousCalendar = calendarField.GetValue(JsonUtility.FromJson(File.ReadAllText(path), checkpointType));
                    Invoke(travel, "Hide");

                    var final = LegacyPlayerCareerJuneValidation.WriteCityFinalSlots(directory);
                    var tuesday = new DateTime(2017, 6, 13);
                    var june = JsonUtility.FromJson(final.Noon, checkpointType);
                    var juneCalendar = calendarField.GetValue(june);
                    foreach (string field in new[] { "npcRelations", "npcRanks" })
                    {
                        var history = juneCalendar.GetType().GetField(field);
                        history.SetValue(juneCalendar, history.GetValue(previousCalendar));
                    }
                    calendarField.SetValue(june, juneCalendar);
                    File.WriteAllText(path, JsonUtility.ToJson(june));
                    career = Reload();
                    LegacyPlayerCareerJuneValidation.Reach(path, ref career, tuesday, "calendar:noon:free");
                    Require(Read<int>(career, "CoachRelationLevel") == 0 && !Pass("TryStartNpc", 6, 16),
                        "The original coach relationship must begin at level zero during the city arena visit.");
                    Invoke(travel, "Show", career);
                    yield return null;
                    TravelTo("城市赛场");
                    yield return null;
                    var coach = canvas.GetComponentsInChildren<Button>().Single(button =>
                        button.name.StartsWith("Talk to Career NPC ", StringComparison.Ordinal) &&
                        button.GetComponentInChildren<Text>().text == "赵峰");
                    Click(coach.name);
                    Require(Read<bool>(career, "InNpcDialogue"), "The city arena must open the original coach scene.");
                    int steps = 0, choices = 0;
                    bool sawBookstore = false, sawCoachReward = false;
                    while (Read<bool>(career, "InNpcDialogue") && steps++ < 65)
                    {
                        career = Reload();
                        sawBookstore |= Read<int>(career, "NpcDialogueScene") == 14;
                        var line = Read<object>(career, "ActiveNpcLine");
                        sawCoachReward |= (Read<string>(line, "text") ?? "").Contains("意志的声援");
                        bool decision = Read<string[]>(line, "choices") is { Length: > 0 };
                        choices += decision ? 1 : 0;
                        Invoke(travel, "ShowNpc", career);
                        yield return null;
                        Click(decision ? "Career Outing Choice 0" : "Advance Free Time Dialogue");
                    }
                    career = Reload();
                    Require(choices == 3 && sawBookstore && sawCoachReward && !Read<bool>(career, "InNpcDialogue") &&
                        Read<int>(career, "CoachRelationLevel") == 1 &&
                        Read<object>(career, "Node") is { } finished && Read<string>(finished, "id") == "calendar:evening:transition",
                        "The ordinary save must be able to visit the bookstore with the coach, advance the original choices and save level one.");
                    LegacyPlayerCareerJuneValidation.Reach(path, ref career, tuesday, "evening3:free");
                    Require(Pass("TryOpenEveningPracticeOpponents") && Pass("SelectPracticeOpponent", 101),
                        "The newly unlocked relationship must allow the normal practice entry.");
                    var members = ((IReadOnlyList<int>)Invoke(career, "TeamMembers")).ToList();
                    var talents = (IEnumerable)Invoke(career, "PracticeOwnedTalents", 0, members.IndexOf(0));
                    var owned = talents.Cast<object>().Select(talent => Read<int>(talent, "id")).ToArray();
                    Require(owned.Contains(10003) && owned.Contains(30003),
                        "Both organically earned relationship talents must remain owned in the normal practice entry.");
                    Require(Pass("ConfirmPracticeLineup") && Pass("EnterPracticeTutorial") && Pass("BeginPracticeDraft", 1729),
                        "The acquired talents must reach the original preparation path.");
                    for (int turn = 0; turn < 16; turn++)
                        Require(Pass("AdvancePracticeDraft"), "The original draft must finish normally.");
                    Require(Pass("AdvancePracticePreparation") && CurrentAction() == "PracticeTalents",
                        "Both acquired talents must reach the actual selection panel.");
                    career = Reload();
                    var preparationType = assembly.GetType("ESportsClub.Club.LegacyPlayerCareerPreparationView", true);
                    var preparation = Activator.CreateInstance(preparationType, Members, null, new object[]
                    {
                        canvas.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                        (Func<Func<bool>, bool>)(action => action()), (Action)(() => { }), (Action)(() => { })
                    }, null);
                    Invoke(preparation, "Show", career);
                    yield return null;
                    var options = canvas.GetComponentsInChildren<Button>().Where(button =>
                        button.name.StartsWith("Select Player Career Talent", StringComparison.Ordinal)).ToArray();
                    Require(options.Length >= 3 && options.Any(button => button.name == "Select Player Career Talent 10003") &&
                        options.Any(button => button.name == "Select Player Career Talent 30003"),
                        "The preparation interface must expose both earned talents alongside the starter.");
                    Invoke(preparation, "Hide");
                    Invoke(travel, "Hide");
                    Debug.Log("Original coach relationship passed: dated arena and dormitory visits, reloadable rewards, and original preparation with both NPC talents.");

                    VerifyOtherRelationships(final.Noon, checkpointType, calendarField);
                    VerifyHighRankRewards(final.Noon, checkpointType, calendarField);
                }

                void VerifyOtherRelationships(string juneNoon, Type checkpointType, FieldInfo calendarField)
                {
                    var visits = new (int Npc, int Day, int Scene, bool Evening)[]
                    {
                        (12, 19, 4, false), (13, 21, 6, true), (17, 13, 2, false), (18, 16, 6, false),
                        (19, 13, 2, false), (20, 14, 2, false), (21, 13, 2, false), (22, 14, 4, false), (26, 15, 14, false)
                    };
                    foreach (var visit in visits)
                    {
                        File.WriteAllText(path, juneNoon);
                        career = Reload();
                        var date = new DateTime(2017, 6, visit.Day);
                        LegacyPlayerCareerJuneValidation.Reach(path, ref career, date, visit.Evening ? "evening3:free" : "calendar:noon:free");
                        if (visit.Npc == 13)
                        {
                            string original = File.ReadAllText(path);
                            Require(Pass("TryStartNpc", visit.Scene, visit.Npc), "The original netbar visit must open below the trait gate.");
                            bool sawTraitHint = false;
                            for (int step = 0; Read<bool>(career, "InNpcDialogue") && step < 8; step++)
                            {
                                var line = Read<object>(career, "ActiveNpcLine");
                                sawTraitHint |= (Read<string>(line, "text") ?? "").Contains("等级3");
                                Require(Pass("Advance", 0), "The original below-threshold route must continue to the trait hint.");
                                career = Reload();
                            }
                            Require(sawTraitHint && !Read<bool>(career, "InNpcDialogue") && Read<DateTime>(career, "Date") == date,
                                "The netbar visitor must refuse the relationship without consuming the evening below trait level three.");

                            // Restore the same evening with eighteen earlier netbar receipts of ten trait points.
                            var checkpoint = JsonUtility.FromJson(original, checkpointType);
                            var calendar = calendarField.GetValue(checkpoint);
                            int today = Read<int>(career, "CareerDayOffset");
                            var receiptsField = calendar.GetType().GetField("outingReceipts");
                            var receiptType = receiptsField.FieldType.GetElementType();
                            var receipts = Array.CreateInstance(receiptType, 18);
                            int index = 0;
                            for (int daysAgo = 19; daysAgo > 0; daysAgo--)
                            {
                                if (date.AddDays(-daysAgo).Day == 10)
                                    continue;
                                var receipt = Activator.CreateInstance(receiptType);
                                receiptType.GetField("day").SetValue(receipt, today - daysAgo);
                                receiptType.GetField("node").SetValue(receipt, "calendar:outing:6:0:30");
                                receiptType.GetField("amount").SetValue(receipt, 10f);
                                receipts.SetValue(receipt, index++);
                            }
                            receiptsField.SetValue(calendar, receipts);
                            calendarField.SetValue(checkpoint, calendar);
                            File.WriteAllText(path, JsonUtility.ToJson(checkpoint));
                            career = Reload();
                            Require((int)Invoke(career, "OutingTrait", 0) == 180, "The qualified netbar fixture must reach trait level three.");
                            Debug.Log("Original NPC 13 trait gate passed: below-threshold refusal and qualified saved netbar history.");
                        }
                        Require(Pass("TryStartNpc", visit.Scene, visit.Npc) && !Pass("TryStartNpc", visit.Scene, visit.Npc),
                            $"Relationship visit {visit.Npc} must open in the authored slot and block a duplicate start.");
                        bool sawReceipt = false;
                        int lines = 0;
                        for (; Read<bool>(career, "InNpcDialogue") && lines < 100; lines++)
                        {
                            career = Reload();
                            var line = Read<object>(career, "ActiveNpcLine");
                            sawReceipt |= (Read<string>(line, "text") ?? "").Contains("关系等级升到 1");
                            Require(Pass("Advance", 0), $"Relationship visit {visit.Npc} must advance after reload.");
                        }
                        career = Reload();
                        Require(lines > 0 && !Read<bool>(career, "InNpcDialogue") && sawReceipt,
                            $"Relationship visit {visit.Npc} must reach its level-one reward.");
                        Debug.Log($"Original relationship visit passed: NPC {visit.Npc}, {date:MM/dd}, scene {visit.Scene}, {lines} reloadable dialogue lines and level-one receipt.");
                    }
                }

                void VerifyHighRankRewards(string juneNoon, Type checkpointType, FieldInfo calendarField)
                {
                    int[] effects = { 40401011, 40401012, 40401013, 40401014, 40401016, 40401017,
                        40402011, 40402012, 40402013, 40402015, 40402016, 40403011, 40403013, 40403014,
                        40403016, 40403017, 40404011, 40404012, 40404015, 40404016 };
                    File.WriteAllText(path, juneNoon);
                    career = Reload();
                    Require(effects.All(effect => !Pass("ResearchEffectUnlocked", effect)),
                        "The relationship effects start locked in the unmodified June fixture.");
                    int capacity = Read<int>(career, "ResearchCapacity");
                    float stress = Read<float>(career, "StressLimit"), spirit = Read<float>(career, "SpiritLimit");

                    // Set known original ranks in a separate test copy to exercise high-rank rewards on reload.
                    var checkpoint = JsonUtility.FromJson(juneNoon, checkpointType);
                    var calendar = calendarField.GetValue(checkpoint);
                    var coachField = calendar.GetType().GetField("coach");
                    var coach = coachField.GetValue(calendar);
                    coach.GetType().GetField("relationLevel").SetValue(coach, 7);
                    coachField.SetValue(calendar, coach);
                    var ranks = new (int Npc, int Rank)[] { (12, 10), (13, 7), (15, 10), (17, 10), (18, 7),
                        (19, 10), (20, 10), (21, 10), (22, 6), (26, 4) };
                    var relationsField = calendar.GetType().GetField("npcRelations");
                    var relationType = relationsField.FieldType.GetElementType();
                    var relations = Array.CreateInstance(relationType, ranks.Length);
                    for (int index = 0; index < ranks.Length; index++)
                    {
                        var relation = Activator.CreateInstance(relationType);
                        relationType.GetField("npc").SetValue(relation, ranks[index].Npc);
                        relationType.GetField("level").SetValue(relation, ranks[index].Rank);
                        relations.SetValue(relation, index);
                    }
                    relationsField.SetValue(calendar, relations);
                    calendarField.SetValue(checkpoint, calendar);
                    File.WriteAllText(path, JsonUtility.ToJson(checkpoint));
                    career = Reload();
                    Require(effects.All(effect => Pass("ResearchEffectUnlocked", effect)) &&
                        Read<int>(career, "ResearchCapacity") == capacity + 11 &&
                        Mathf.Approximately(Read<float>(career, "StressLimit"), stress + 32) &&
                        Mathf.Approximately(Read<float>(career, "SpiritLimit"), spirit + 34),
                        "Original high-rank relations must unlock their effects and sum all authored capacity, stress, and spirit awards.");
                    Debug.Log($"Original high-rank reward fixture passed: {effects.Length} research effects, 11 technique slots, 32 stress limit, and 34 spirit limit.");
                }
                string CurrentAction() => Read<string>(Read<object>(career, "Node"), "action");
                bool Pass(string method, params object[] args) => (bool)Invoke(career, method, args);
                bool Shown(string item) => canvas.GetComponentsInChildren<RectTransform>().Any(node => node.name == item);
                int Play(int opponent, IReadOnlyDictionary<int, float> expectedPressure = null, int[] spiritReduction = null)
                {
                    Require(Pass("SelectPracticeOpponent", opponent) && Pass("ConfirmPracticeLineup") &&
                        Pass("EnterPracticeTutorial") && Pass("BeginPracticeDraft", 1729),
                        "Today's real authored opponent and normal pregame must open.");
                    for (int turn = 0; turn < 16; turn++)
                        Require(Pass("AdvancePracticeDraft"), "Each automatic draft decision must reach the same committed state.");
                    for (int step = 0; step < 3; step++)
                        Require(Pass("AdvancePracticePreparation"), "The real pregame must accept its selected lineup and heroes.");
                    career = Reload();
                    int seed = (int)Invoke(career, "PreparePracticeSimulationSeed");
                    var match = Activator.CreateInstance(matchType, Members, null, new[] { career, (object)seed }, null);
                    if (expectedPressure != null)
                    {
                        var field = Read<LegacyMobaBattlefield>(match, "Battlefield");
                        Require(field.GetPlayers(0).OfType<LegacyMobaHeroActor>().All(actor =>
                            Mathf.Approximately(actor.Stress, expectedPressure[actor.MemberId])),
                            "The next native kickoff must use the saved player and teammate pressure values.");
                    }
                    if (spiritReduction != null)
                    {
                        var field = Read<LegacyMobaBattlefield>(match, "Battlefield");
                        Require(field.GetPlayers(0).OfType<LegacyMobaHeroActor>().Any(actor => actor.MemberId == 0) &&
                            field.GetPlayers(0).OfType<LegacyMobaHeroActor>().All(actor =>
                                Mathf.Approximately(actor.Spirit, actor.SpiritLimit - (spiritReduction.Contains(actor.MemberId) ? 20f : 0f))),
                            "The actual native match must apply the saved spirit reduction to the dressed team members.");
                    }
                    var (events, _, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(match);
                    var finish = Read<LegacyMobaMatchClock.Finish>(match, "Result");
                    var input = Read<LegacyOpeningMobaMatchInput>(match, "Input");
                    Require(input.Opponent.TeamId == opponent && events.Count > 0 && Pass("RecordPracticeResult", match),
                        "Actual native combat must reach a terminal result for today's chosen opponent.");
                    career = Reload();
                    Require(Pass("ConfirmPracticeResult") && !Pass("ConfirmPracticeResult"),
                        "Today's receipt must settle exactly once after a pending reload.");
                    return finish.WinnerSide;
                }
                void Click(string name)
                {
                    Canvas.ForceUpdateCanvases();
                    var button = canvas.GetComponentsInChildren<Button>().Single(item => item.name == name);
                    Require(button.IsInteractable(), name + " must be available.");
                    var rectangle = button.targetGraphic.rectTransform;
                    var pointer = new PointerEventData(EventSystem.current)
                    {
                        button = PointerEventData.InputButton.Left,
                        position = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, rectangle.TransformPoint(rectangle.rect.center))
                    };
                    var hits = new List<RaycastResult>();
                    EventSystem.current.RaycastAll(pointer, hits);
                    Require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button,
                        "A real raycast must reach " + name + "; hit " + (hits.Count == 0 ? "nothing" : hits[0].gameObject.name) +
                        $" at {pointer.position} of {Screen.width}x{Screen.height}.");
                    ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                }
            }
            finally
            {
                Object.Destroy(testCanvas);
                UnityEngine.Random.state = random;
                foreach (string file in Directory.GetFiles(directory))
                    File.Delete(file);
                Directory.Delete(directory);
            }
        }

        private static object Invoke(object target, string method, params object[] args) =>
            target.GetType().GetMethods(Members).Single(item => item.Name == method && item.GetParameters().Length == args.Length).Invoke(target, args);

        private static T Read<T>(object target, string name) => (T)(target.GetType().GetProperty(name, Members) is { } property
            ? property.GetValue(target) : target.GetType().GetField(name, Members).GetValue(target));

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
