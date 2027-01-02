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

        // Optional fixture export for the isolated Win64 pointer checks. Never copy a player's saves.
        private static void ExportScene(string file, string name)
        {
            string path = Environment.GetEnvironmentVariable("ES2027_EXPLORATION_SAMPLES");
            if (string.IsNullOrWhiteSpace(path))
                return;
            Directory.CreateDirectory(path);
            File.Copy(file, Path.Combine(path, name + ".json"), overwrite: false);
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
            const string languageKey = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(languageKey);
            int priorLanguage = PlayerPrefs.GetInt(languageKey);
            var random = UnityEngine.Random.state;
            var noonByWeekday = new Dictionary<DayOfWeek, string>();
            UnityEngine.Random.InitState(1729);
            var testCanvas = new GameObject("Career Calendar Play Mode Test Surface",
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            try
            {
                PlayerPrefs.SetInt(languageKey, 0);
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
                Require(ShopText("Player Career Coach Dialogue Line") == "大伙过来一下，咱们准备打训练赛了。",
                    "Show the coach's scrim invitation before reserving the practice.");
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
                ExportScene(path, "AprilTraining");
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
                ExportScene(path, "AprilTrainingEarly");
                string april12 = File.ReadAllText(path);
                VerifyTraining(1, playerBonus: true, teammateBonus: false);
                File.WriteAllText(path, april12);
                career = Reload();
                VerifyTraining(0, playerBonus: false, teammateBonus: true);
                FinishMorning();

                OpenMorning(13, "");
                ExportScene(path, "AprilTrainingCommon");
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
                ExportScene(path, "FreeNoon");
                int orders = 0;
                object travel = null;
                travel = Activator.CreateInstance(freeTimeType, Members, null, new object[]
                {
                    canvas.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                    Path.GetDirectoryName(path), (Action)(() => { }), (Action<int>)(kind =>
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
                foreach (var frame in CityMap())
                    yield return frame;
                Require(Shown("Career Map Site 6") && !Shown("Career Map Site 1"), "The original afternoon map must use actual time conditions.");
                foreach (var frame in TravelTo(6))
                    yield return frame;
                yield return null;
                foreach (var frame in VerifyNextOpponent(false))
                    yield return frame;
                foreach (var arrival in WaitForVisitors()) yield return arrival;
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

                foreach (var frame in VerifyOutings())
                    yield return frame;
                VerifyEveningOuting();
                File.WriteAllText(path, noon);
                career = Reload();
                Require(!Pass("CanOpenRestaurant", 10) && Pass("CanOpenRestaurant", 11) && Pass("CanOpenRestaurant", 12),
                    "The original Wednesday and weekend rules must not be substituted for Friday openings.");
                Invoke(travel, "Show", career);
                yield return null;
                foreach (var frame in TravelTo(9))
                    yield return frame;
                yield return null;
                foreach (var frame in TravelTo(11))
                    yield return frame;
                yield return null;
                string beforeMap = File.ReadAllText(path);
                string restaurant = ShopText("Free Time Location");
                var mapButton = Read<Button>(travel, "up");
                string Artwork() => Read<RawImage>(travel, "background").texture.name;
                Click("Open Free Time Social");
                Require(Shown("Close Player Career Social") && !(bool)Invoke(travel, "NavigateMap") &&
                    (bool)Invoke(travel, "TryBack") && !Shown("Close Player Career Social") &&
                    ShopText("Free Time Location") == restaurant && Artwork() == "fastfood",
                    "Q must stay blocked until Escape closes just the phone at the restaurant.");
                Click("Back to Free Time Map");
                Require(Artwork() == "map_meishijie" && mapButton.image.sprite?.name == "buttom_12" &&
                    mapButton.transform.Find("Image").GetComponent<Image>().sprite?.name == "Q" &&
                    mapButton.GetComponentInChildren<Text>().text == "城市地图" &&
                    !Read<Button>(travel, "visit").gameObject.activeInHierarchy,
                    "Leaving the restaurant must open its district without a stale restaurant action.");
                foreach (var pinFrame in CheckMapSite(11, "菜多多快餐店", "icon_kuaican", current: true)) yield return pinFrame;
                foreach (var pinFrame in CheckMapSite(12, "康帅傅牛肉面馆", "icon_mianguan")) yield return pinFrame;
                Require((bool)Invoke(travel, "NavigateMap") && Artwork() == "map_zhu" && Shown("Career Map Site 8"),
                    "The next Q must open the city map.");
                Require(!Shown("Career Map Site 11") && !Shown("Career Map Site 1") && Shown("Career Map Site 6"),
                    "Hide restaurant and evening pins on the noon city map.");
                foreach (var pinFrame in CheckMapSite(4, "城市赛场", "icon_chenshisaichang2", background: "bg_yuan4")) yield return pinFrame;
                foreach (var pinFrame in CheckMapSite(8, "购物广场", "icon_shangchen2", district: true)) yield return pinFrame;
                yield return null;
                Click("Career Map Site 8");
                Require(Artwork() == "map_shangcheng", "Browsing the mall must not enter the bookstore.");
                foreach (var pinFrame in CheckMapSite(14, "闲适书馆", "icon_book")) yield return pinFrame;
                Click("Open Free Time Social");
                Require(!(bool)Invoke(travel, "NavigateMap"), "Do not exit the district behind the phone.");
                Require(!Shown("Open Free Time Social") && !Shown("Career Map Site 14"),
                    "The standalone phone must hide the district controls while keeping its artwork.");
                double openedMap = EditorApplication.timeSinceStartup;
                while (EditorApplication.timeSinceStartup - openedMap < 1.1) yield return null;
                Click("Close Player Career Social");
                Require(Artwork() == "map_shangcheng" && File.ReadAllText(path) == beforeMap,
                    "Reading social history on the district map must preserve the route and save.");
                yield return null;
                Click("Back to Free Time Map");
                yield return null;
                foreach (var frame in TravelTo(13))
                    yield return frame;
                Require(Artwork() == "map_jidi", "The base must have its own district map.");
                PlayerPrefs.SetInt(languageKey, 1);
                Click("Back to Free Time Map");
                Require(ShopText("Free Time Location") == "City map" &&
                    mapButton.GetComponentInChildren<Text>().text == "Return to location" &&
                    mapButton.transform.Find("Image").GetComponent<Image>().sprite?.name == "Q",
                    "The city map must offer a return to the visited location.");
                foreach (var pinFrame in CheckMapSite(13, "Team base", "icon_jidi2", district: true, background: "bg_yuan5")) yield return pinFrame;
                PlayerPrefs.SetInt(languageKey, 0);
                Click("Back to Free Time Map");
                yield return null;
                Require(ShopText("Free Time Location") == restaurant && Artwork() == "fastfood" &&
                    !Shown("Career Map Site 11") && File.ReadAllText(path) == beforeMap,
                    "Return to the visited restaurant without spending a turn or changing the save.");
                foreach (var arrival in WaitForVisitors()) yield return arrival;
                Click("Enter Free Time Activity");
                yield return null;
                for (int line = 0; line < 5; line++)
                {
                    Click("Advance Free Time Dialogue");
                    yield return null;
                }
                PlayerPrefs.SetInt(languageKey, 1);
                yield return null;
                Click("Open Career Restaurant Shop");
                yield return null;
                string ShopText(string label) => testCanvas.GetComponentsInChildren<Text>().Single(t => t.name == label).text;
                void CheckEmptyShelf(string message, string otherTab)
                {
                    var panel = testCanvas.GetComponentsInChildren<Transform>().Single(t => t.name == "UICareerStorePanel");
                    var title = panel.Find("Title/Text").GetComponent<Text>();
                    Require(title.isActiveAndEnabled && title.text == message &&
                        !panel.Find("detail").gameObject.activeSelf &&
                        !testCanvas.GetComponentsInChildren<Button>().Any(b => b.name == "Confirm Career Goods") &&
                        testCanvas.GetComponentsInChildren<Button>().Any(b => b.name == otherTab && b.IsInteractable()),
                        "Show the empty state in the store title. Keep the other tab, hide details and disable trading.");
                }
                Require(!(bool)Invoke(travel, "NavigateMap"), "Q must not leave the restaurant behind the shop.");
                Require(ShopText("Career Food Name") == "Deluxe lunch box" &&
                    ShopText("Career Food Details").Contains("Stress -45") && ShopText("Career Goods Quantity") == "1/3" &&
                    ShopText("Career Goods Title") == "Plenty Diner" &&
                    ShopText("Career Goods Funds") == beforeMoney.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) &&
                    ShopText("Career Goods Date").EndsWith("Free time", StringComparison.Ordinal),
                    "Reopening a restaurant in English must preserve the current funds and original item.");
                yield return null;
                Click("Increase Career Goods Quantity");
                Click("Increase Career Goods Quantity");
                Click("Confirm Career Goods");
                Require((int)Invoke(career, "FoodCount", 2) == 0 && ShopText("Career Food Details").Contains("Total 300G"),
                    "An unconfirmed purchase must show the full price and leave the bag unchanged.");
                Require(ShopText("Career Store Question") == "Buy Deluxe lunch box ×3 for 300G?" &&
                    !Shown("Career Goods Bag Tab"), "The purchase dialogue must show the quantity and full price and block the bag.");
                yield return null;
                Click("Cancel Career Goods Confirmation");
                Require(!Shown("Career Store Confirmation") && ShopText("Career Goods Quantity") == "3/3" &&
                    Read<int>(career, "Money") == beforeMoney && (int)Invoke(career, "FoodStock", 2) == 3,
                    "Cancel must preserve the order without spending money or reducing stock.");
                yield return null;
                Click("Confirm Career Goods");
                yield return null;
                Click("Confirm Career Goods");
                yield return null;
                Require((int)Invoke(career, "FoodCount", 2) == 3 && (int)Invoke(career, "FoodStock", 2) == 0,
                    "The actual store UI must consume all three stock units on confirmation.");
                Require(ShopText("Career Goods Feedback") == "Added to your bag.", "Purchase feedback must use English.");
                CheckEmptyShelf("Sold out.", "Career Goods Sell Tab");
                Click("Career Goods Bag Tab");
                yield return null;
                Click("Career Bag Tools Tab");
                Require(ShopText("Text_NoGood") == "No tools." && !canvas.GetComponentsInChildren<Button>().Any(b => b.name == "Use Career Food"),
                    "The tools tab must not reuse a food selection.");
                yield return null;
                Click("Career Bag Food Tab");
                string beforeChoosing = File.ReadAllText(path);
                SubmitFoodButton("Use Career Food");
                var diners = canvas.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Career Food Recipient ", StringComparison.Ordinal)).ToArray();
                Require(!(bool)Invoke(travel, "NavigateMap"), "Q must not change location while choosing a recipient.");
                Require(diners.Length == 6 && diners.All(b => b.transform.Find("Role").GetComponent<Image>().sprite != null &&
                    b.transform.Find("Position/Text").GetComponent<Text>().text.Length > 0 &&
                    b.transform.Find("Selected").gameObject.activeSelf == (b.name == "Career Food Recipient 0")),
                    "Focus the first of six original cards with portraits and positions.");
                var foodTeam = (IReadOnlyList<int>)Invoke(career, "TeamMembers");
                for (int i = 0; i < foodTeam.Count; i++)
                {
                    if (i != 0)
                        ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject,
                            new AxisEventData(EventSystem.current) { moveDir = MoveDirection.Down }, ExecuteEvents.moveHandler);
                    var stats = ((float Stress, float Spirit))Invoke(career, "FoodRecipientStats", foodTeam[i]);
                    string preview = ShopText("Career Food Forecast");
                    Require(EventSystem.current.currentSelectedGameObject?.name == "Career Food Recipient " + i &&
                        diners.Single(b => b.transform.Find("Selected").gameObject.activeSelf).name == "Career Food Recipient " + i &&
                        preview.Contains($"Stress {stats.Stress:0.#} → {Mathf.Max(0f, stats.Stress - 45f):0.#}") &&
                        preview.Contains($"Spirit {stats.Spirit:0.#} → {stats.Spirit:0.#}") &&
                        (stats.Stress != 0 || preview.Contains("No change. Uses 1 serving.")),
                        "Keyboard focus must preview the selected diner's actual lunch relief without reducing spirit.");
                }
                Require(File.ReadAllText(path) == beforeChoosing && !Shown("Use Career Food") &&
                    !canvas.GetComponentsInChildren<Button>().Single(b => b.name == "Career Bag Tools Tab").IsInteractable(),
                    "Browsing recipients must neither save nor allow switching the underlying bag.");
                Require((bool)Invoke(travel, "TryBack") && (int)Invoke(career, "FoodCount", 2) == 3,
                    "Backing out of the picker must keep the bag open without using the food.");
                yield return null;
                Click("Use Career Food");
                ExecuteEvents.Execute(diners.Single(b => b.name == "Career Food Recipient 2").gameObject,
                    new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
                Require(EventSystem.current.currentSelectedGameObject?.name == "Career Food Recipient 2",
                    "Pointer hover must move keyboard focus to the same recipient.");
                string foodPreview = ShopText("Career Food Forecast").Split('\n').Last();
                SubmitFoodButton("Career Food Recipient 2");
                Require(Shown("Career Store Confirmation") && ShopText("Career Store Question").Contains(foodPreview) &&
                    ShopText("Career Store Question").Contains("Deluxe lunch box") &&
                    EventSystem.current.currentSelectedGameObject?.GetComponent<Button>().navigation.selectOnDown?.name ==
                        "Cancel Career Goods Confirmation", "Submit must keep the preview and offer a keyboard route to cancel.");
                yield return null;
                Click("Cancel Career Goods Confirmation");
                yield return null;
                Click("Use Career Food");
                yield return null;
                Click("Career Food Recipient 0");
                string firstTarget = ((IReadOnlyList<int>)Invoke(career, "TeamMembers"))[0] == 0 ? "Use on yourself" : "Give to ";
                Require(ShopText("Career Food Details").Contains(firstTarget) && ShopText("Career Food Details").Contains("Current spirit"),
                    "The gift preview must name its recipient and current condition.");
                yield return null;
                Click("Cancel Career Goods Confirmation");
                yield return null;
                Require((int)Invoke(career, "FoodCount", 2) == 3 && File.ReadAllText(path) == beforeChoosing &&
                    EventSystem.current.currentSelectedGameObject?.name == "Use Career Food",
                    "Cancelling a gift must return focus to the bag without spending an item or saving.");
                yield return null;
                Click("Close Career Goods");
                CheckEmptyShelf("Sold out.", "Career Goods Sell Tab");
                PlayerPrefs.SetInt(languageKey, 0);
                yield return null;
                Click("Career Goods Sell Tab");
                yield return null;
                Click("Increase Career Goods Quantity");
                Click("Career Goods Bag Tab");
                yield return null;
                Click("Close Career Goods");
                Require(ShopText("Career Goods Quantity") == "2/3", "Returning from the bag must preserve the sale quantity.");
                yield return null;
                Click("Decrease Career Goods Quantity");
                Require(ShopText("Career Food Name") == "销魂盒饭精英版" &&
                    ShopText("Career Food Details").Contains("回收价 50G"), "The sale must restore Chinese and half price.");
                Click("Confirm Career Goods");
                yield return null;
                Click("Confirm Career Goods");
                yield return null;
                Click("Close Career Goods");
                career = Reload();
                Require(Read<int>(career, "Money") == beforeMoney - 250 && (int)Invoke(career, "FoodCount", 2) == 2 &&
                    (int)Invoke(career, "FoodStock", 2) == 0 && !Pass("TryBuyFood", 11, 2, 1),
                    "The original half-price sale changes the bag and cash without replenishing the sold-out store.");
                foreach (var frame in VerifyFoodWeekend())
                    yield return frame;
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
                foreach (var frame in CityMap())
                    yield return frame;
                Click("Career Map Site 9");
                yield return null;
                foreach (var pinFrame in CheckMapSite(10, "辣出火火锅店", "icon_huoguo")) yield return pinFrame;
                yield return null;
                Click("Career Map Site 10");
                yield return null;
                Require(Artwork() == "hotpot" && !Shown("Career Map Site 10") && File.ReadAllText(path) == noon,
                    "Visiting the hot pot restaurant must clear all pins and leave lunch unpaid.");
                yield return null;
                foreach (var arrival in WaitForVisitors()) yield return arrival;
                Click("Enter Free Time Activity");
                yield return null;
                for (int line = 0; line < 5; line++)
                {
                    Click("Advance Free Time Dialogue");
                    yield return null;
                }
                yield return null;
                Click("Order Career Lunch");
                Require(orders == 1 && !Pass("TryDine", hotPot), "An original order from the scene can consume the free slot only once.");
                career = Reload();
                Require(Read<int>(career, "Money") == beforeMoney - 50 && Read<int>(career, "Stamina") == Math.Min(90, beforeStamina + 40) &&
                    Mathf.Approximately(Read<float>(career, "Stress"), Mathf.Max(0, beforeStress - 30)),
                    "The original hot pot purchase, recovery and time slot must survive immediate reload.");
                FinishMeal();
                Require(Pass("TryContinueCareerCalendarTransition") && Read<bool>(career, "CanVisitFreeTime") &&
                    !Read<bool>(career, "IsNoonFreeTime") && !Pass("TryDine", hotPot),
                    "The meal must reach evening free time without reopening noon dining.");
                Invoke(travel, "Show", career);
                ExportScene(path, "FreeEvening");
                foreach (var frame in CityMap())
                    yield return frame;
                Require(Shown("Career Map Site 1") && !Shown("Career Map Site 6") && !Shown("Career Map Site 9"),
                    "Night free time must close day-only destinations and open the bar.");
                Invoke(travel, "Hide");
                foreach (var frame in VerifyMapCoach())
                    yield return frame;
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
                    FinishMeal();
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

                // Walk back through the original district and city maps, then click the visible pin.
                IEnumerable WaitForVisitors()
                {
                    var entrance = canvas.GetComponentsInChildren<MonoBehaviour>()
                        .FirstOrDefault(m => m != null && m.GetType().Name == "LegacyPlayerCareerSceneEntrance");
                    if (entrance == null)
                        yield break;
                    float deadline = Time.realtimeSinceStartup + 3f;
                    while (Read<bool>(entrance, "Playing") && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    Require(!Read<bool>(entrance, "Playing"), "Scene visitors did not finish entering.");
                }

                IEnumerable TravelTo(int site)
                {
                    string pin = "Career Map Site " + site;
                    for (int count = 0; count < 2 && !Shown(pin); count++)
                    {
                        Click("Back to Free Time Map");
                        yield return null;
                    }
                    Click(pin);
                    foreach (var arrival in WaitForVisitors()) yield return arrival;
                }

                IEnumerable CityMap()
                {
                    yield return null;
                    Click("Back to Free Time Map");
                    yield return null;
                    foreach (var pinFrame in CheckMapSite(2, PlayerPrefs.GetInt(languageKey) == 1 ? "Training room" : "训练室", "icon_xunlianshi2", current: true)) yield return pinFrame;
                    Click("Back to Free Time Map");
                    yield return null;
                }

                IEnumerable CheckMapSite(int id, string label, string icon, bool current = false, bool district = false,
                    string background = "bg_yuan6")
                {
                    var pin = canvas.GetComponentsInChildren<Button>().Single(b => b.name == "Career Map Site " + id);
                    Transform At(string child) => pin.transform.Find(child);
                    float deadline = Time.realtimeSinceStartup + 3f;
                    var labelGroup = At("rect/Name").GetComponent<CanvasGroup>();
                    while (labelGroup.alpha < 1f && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    Require(labelGroup.alpha == 1f, "Map site failed to finish entering.");
                    var pointer = new PointerEventData(EventSystem.current);
                    ExecuteEvents.Execute(pin.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                    Require(At("rect/Name/Name").GetComponent<Text>().text == label &&
                        At("rect/Icon").GetComponent<Image>().sprite?.name == icon &&
                        At("Bg/Image").GetComponent<Image>().sprite?.name == background &&
                        At("rect/Into").gameObject.activeInHierarchy == district &&
                        At("rect/Player").gameObject.activeInHierarchy == current &&
                        At("Selected").gameObject.activeInHierarchy == current, "Wrong pin or visit state for " + label);
                    ExecuteEvents.Execute(pin.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                    Require(At("Selected").gameObject.activeInHierarchy, "Hover must highlight " + label);
                    ExecuteEvents.Execute(pin.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                    Require(At("Selected").gameObject.activeInHierarchy == current, "Only the visited location stays selected.");
                }

                IEnumerable VerifyMapCoach()
                {
                    string eveningSave = File.ReadAllText(path);
                    var view = Activator.CreateInstance(assembly.GetType("ESportsClub.Club.LegacyPlayerCareerView", true),
                        Members, null, new object[] { canvas.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                            directory, (Func<bool>)(() => true), (Action)(() => { }) }, null);
                    PlayerPrefs.SetInt(languageKey, 1);
                    Invoke(view, "Show");
                    var slot = Read<IEnumerable>(view, "entries").Cast<object>().Single(entry =>
                        Read<string>(Read<object>(entry, "Store"), "FileName") == name);
                    Invoke(view, "OpenSlot", slot);
                    yield return null;
                    Require(Shown("Career Free Time"), "Loading an evening opens the original training room.");
                    yield return null;
                    foreach (var frame in CityMap())
                        yield return frame;
                    Require(!Shown("Career Map Site 6") && !Shown("Career Map Site 9"), "Hide noon pins after lunch.");
                    foreach (var pinFrame in CheckMapSite(1, "Late-night bar", "icon_jiuba2")) yield return pinFrame;
                    yield return null;
                    Click("Career Map Site 13");
                    foreach (var pinFrame in CheckMapSite(2, "Training room", "icon_xunlianshi2", current: true)) yield return pinFrame;
                    yield return null;
                    Click("Career Map Site 2");
                    string room = ShopText("Free Time Location");
                    Require(room.Contains("Training room") && !Shown("Career Map Site 2"), "Enter the actual training room.");
                    yield return null;
                    foreach (var arrival in WaitForVisitors()) yield return arrival;
                    Click("Enter Free Time Activity");
                    Require(Shown("Advance Player Career Coach Dialogue") && !Shown("Player Career Coach Choice 0") &&
                        ShopText("Player Career Coach Dialogue Line") == "What's on your mind?",
                        "Start an in-person conversation before showing the choices.");
                    yield return null;
                    Click("Advance Player Career Coach Dialogue");
                    Require(!Shown("Player Career Coach Choice 0"), "Finishing the text may not also advance the greeting.");
                    yield return null;
                    Click("Advance Player Career Coach Dialogue");
                    Require(!Shown("Player Career Coach Choice 1") && Shown("Player Career Coach Choice 5"),
                        "Training-room visitors see the five release options.");
                    yield return null;
                    Click("Player Career Coach Choice 5");
                    yield return null;
                    Click("Exit Career Free Time");
                    yield return null;
                    Click("Open Player Career Evening Coach");
                    yield return null;
                    Click("Player Career Coach Choice 1");
                    Require(ShopText("Player Career Coach Dialogue Line") == "Let's study CrazyPink today.",
                        "Name the coach's roster independently of the calendar qualifier.");
                    yield return null;
                    Click("Advance Player Career Coach Dialogue");
                    Require(ShopText("Player Career Coach Dialogue Line") == "They're tough. We need to be ready.",
                        "The coach must not promise a qualification reward for every fixture.");
                    yield return null;
                    Click("Advance Player Career Coach Dialogue");
                    yield return null;
                    Click("Advance Player Career Coach Dialogue");
                    yield return null;
                    Require(ShopText("Player Career Coach Scout Club") == "CrazyPink", "The preview must match the coach's dialogue.");
                    yield return null;
                    Click("Close Player Career Coach Scout");
                    yield return null;
                    Click("Advance Player Career Coach Dialogue");
                    Require(ShopText("Free Time Location") == room, "Finish the coach's last line back in the training room.");
                    yield return null;
                    Click("Back to Free Time Map");
                    foreach (var pinFrame in CheckMapSite(2, "Training room", "icon_xunlianshi2", current: true)) yield return pinFrame;
                    Require(!Shown("Exit Career Free Time") && !Shown("Finish Career Free Time"),
                        "The map must not end free time by accident.");
                    Click("Career Map Site 2");
                    yield return null;
                    Click("Exit Career Free Time");
                    yield return null;
                    Click("Open Player Career Evening Coach");
                    yield return null;
                    Click("Player Career Coach Choice 5");
                    Require(!Shown("Career Free Time") && Shown("Open Player Career Free Time") &&
                        File.ReadAllText(path) == eveningSave, "Direct coach visits must return to the schedule without spending a turn.");
                    Invoke(view, "Hide");
                    PlayerPrefs.SetInt(languageKey, 0);
                }

                IEnumerable VerifyNextOpponent(bool finalMatch)
                {
                    string before = File.ReadAllText(path);
                    string team = finalMatch ? "LG" : "FFG";
                    string first = finalMatch ? "Ninboon" : "JokerA";
                    var card = Read<Transform>(travel, "matchCard");
                    string LabelAt(string child) => card.Find(child).GetComponent<Text>().text;
                    string location = ShopText("Free Time Location");
                    int visitedSite = Read<int>(Read<object>(travel, "selected"), "id");
                    if (!finalMatch)
                    {
                        yield return null;
                        Click("Open Career Menu");
                        yield return null;
                        Click("Open Career Hero Catalog");
                        yield return null;
                        var catalog = Read<object>(travel, "catalog");
                        var pool = Read<Transform>(catalog, "list");
                        var sheet = Read<Transform>(catalog, "detail");
                        string Detail(string node) => sheet.Find(node).GetComponent<Text>().text;
                        Require(pool.Find("Detail/Text").GetComponent<Text>().text == "全部英雄  ·  30" &&
                            !(bool)Invoke(travel, "NavigateMap"), "Open the whole career catalog and block map navigation.");
                        yield return null;
                        Click("Career Hero Filter 2");
                        yield return null;
                        Require(Read<List<int>>(catalog, "filtered").SequenceEqual(new[] { 1, 2, 11, 12, 13, 14, 15, 16, 17, 18, 30 }) &&
                            pool.Find("Detail/Text").GetComponent<Text>().text == "法师  ·  11",
                            "Include either authored mage role, in ascending champion order.");
                        var hero = canvas.GetComponentsInChildren<Button>().Single(item => item.name == "Career Catalog Hero 1");
                        ExecuteEvents.Execute(hero.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
                        var previewWindow = Read<RectTransform>(catalog, "frame").Find("UICareerChampionWindow");
                        Require(previewWindow != null && previewWindow.gameObject.activeInHierarchy &&
                            previewWindow.Find("Name").GetComponent<Text>().text == "克里夫" &&
                            previewWindow.Find("Major/Double/Item (1)/Image/Value").GetComponent<Text>().text == "6" &&
                            previewWindow.GetComponentsInChildren<Graphic>(true).All(graphic => !graphic.raycastTarget),
                            "The original hover window must show both roles and pass through pointer input.");
                        yield return null;
                        ClickButton(hero, PointerEventData.InputButton.Right);
                        yield return null;
                        Require(!previewWindow.gameObject.activeSelf &&
                            previewWindow.Find("bg/Move/Move").GetComponent<Text>().text == Detail("Bg/Move/MoveAbility") &&
                            previewWindow.Find("bg/OutPut/OffenseAbility").GetComponent<Text>().text == Detail("Bg/OutPut/OffenseAbility"),
                            "Right-click must dismiss the hint and preserve both ranges in the full sheet.");
                        Require(sheet.gameObject.activeInHierarchy && Detail("Name") == "克里夫" &&
                            Detail("Major/Double/Item (1)/Image/Value") == "6" &&
                            Detail("BasePanel/Attribute/Hp").StartsWith("430 + ") &&
                            Read<List<Transform>>(catalog, "levels")[0].GetComponent<Text>().text.Contains("生命 +168") &&
                            Read<List<Transform>>(catalog, "economy")[0].GetComponent<Text>().text.Contains("1000 金币"),
                            "Right-click opens the raw growth, role score and both bonus schedules.");
                        var ally = Read<List<Transform>>(catalog, "links")[0].Find("Icon").GetComponent<Button>();
                        yield return null;
                        ClickButton(ally, PointerEventData.InputButton.Left);
                        Require(Detail("Name") != "克里夫" && !sheet.Find("BtnChangeHero").gameObject.activeSelf &&
                            (bool)Invoke(travel, "TryBack") && Detail("Name") == "克里夫",
                            "Inspect a linked hero outside the filter and return to the original detail.");
                            yield return null;
                        Invoke(catalog, "Shortcut", KeyCode.LeftArrow);
                        Require(!Read<Button>(catalog, "previous").interactable && Read<int>(catalog, "selected") == 1,
                            "Stop at the first matching hero.");
                        Click("Next Career Catalog Hero");
                        yield return null;
                        Invoke(catalog, "Shortcut", KeyCode.RightArrow);
                        Require(Read<int>(catalog, "selected") == 11 && Detail("BtnChangeHero/Text (1)") == "3 / 11",
                            "Both paging methods must skip heroes outside the current filter.");
                        yield return null;
                        Click("Back from Career Hero Catalog");
                        Require(pool.gameObject.activeInHierarchy && !Read<Button[]>(catalog, "filters")[2].interactable &&
                            (bool)Invoke(travel, "TryBack") && ShopText("Free Time Location") == location &&
                            File.ReadAllText(path) == before, "The catalog must preserve the filter, visit and checkpoint.");
                    }
                    Require(card.gameObject.activeInHierarchy && card.Find("Team/Icon").GetComponent<Image>().sprite != null &&
                        LabelAt("Team/Name") == team && LabelAt("Date/Days") == (finalMatch ? "10" : "1") &&
                        LabelAt("Date/Date") == (finalMatch ? "6月24日" : "4月15日"), "Show the next official match after reload.");
                    yield return null;
                    Click("Open Career Next Match");
                    yield return null;
                    Require(ShopText("Player Career Coach Scout Nickname") == first &&
                        ShopText("Player Career Coach Scout Club") == team, "Start with the scheduled team's first player.");
                    yield return null;
                    Click("Open Player Career Coach Scout Talents");
                    yield return null;
                    if (!finalMatch)
                        Require(canvas.GetComponentsInChildren<Text>().Any(label => label.text.Contains("消耗 50 精神")),
                            "JokerA's 30001 talent must show its combat cost.");
                    yield return null;
                    Click("Next Player Career Coach Scout Member");
                    yield return null;
                    Require(ShopText("Player Career Coach Scout Nickname") != first, "Changing player must keep the roster open.");
                    yield return null;
                    Click("Open Player Career Coach Scout Heroes");
                    yield return null;
                    var rosterView = Read<object>(travel, "scout");
                    Invoke(rosterView, "Shortcut", KeyCode.LeftArrow);
                    Invoke(rosterView, "Shortcut", KeyCode.Space);
                    Require(ShopText("Player Career Coach Scout Nickname") == first &&
                        Read<Transform>(rosterView, "talentPanel").gameObject.activeInHierarchy,
                        "Left and Space must restore the first player's talent list.");
                    yield return null;
                    if (finalMatch)
                        Click("Close Player Career Coach Scout");
                    else
                        Require((bool)Invoke(travel, "TryBack"), "Escape must close only the scout.");
                    yield return null;
                    Require(ShopText("Free Time Location") == location && !Read<bool>(rosterView, "IsOpen"),
                        "Keep the selected map location.");
                    PlayerPrefs.SetInt(languageKey, 1);
                    Invoke(travel, "ReturnToLocation", career);
                    var translatedSite = Read<object>(travel, "selected");
                    string translatedLocation = ShopText("Free Time Location");
                    Require(Read<int>(translatedSite, "id") == visitedSite &&
                        translatedLocation.Contains(Read<string>(translatedSite, "DisplayName")) && translatedLocation != location,
                        "Switching language must translate the current location without travelling.");
                    Require(LabelAt("Date/Text") == (finalMatch ? "days left" : "day left") &&
                        LabelAt("Date/Date") == (finalMatch ? "Jun 24" : "Apr 15") && LabelAt("Team/Text") == "Scout",
                        "Use English month names and countdown agreement.");
                    if (!finalMatch)
                    {
                        yield return null;
                        Click("Open Career Menu");
                        yield return null;
                        Click("Open Career Hero Catalog");
                        yield return null;
                        var catalog = Read<object>(travel, "catalog");
                        Invoke(catalog, "Shortcut", KeyCode.H);
                        var help = Read<Transform>(catalog, "help");
                        Require(help.gameObject.activeInHierarchy && help.Find("Bg/Title").GetComponent<Text>().text == "Skill matchups" &&
                            help.Find("Panel (1)/Text (6)").GetComponent<Text>().text.Contains("10% less") &&
                            (bool)Invoke(travel, "TryBack"), "H must open the English skill diagram above the catalog.");
                        yield return null;
                        Click("Career Catalog Hero 1");
                        var sheet = Read<Transform>(catalog, "detail");
                        Require(sheet.Find("Name").GetComponent<Text>().text == "Kliffe" &&
                            sheet.Find("BtnChangeHero/Text (1)").GetComponent<Text>().text == "1 / 30" &&
                            (bool)Invoke(travel, "TryBack") && (bool)Invoke(travel, "TryBack") &&
                            File.ReadAllText(path) == before, "Reopen unfiltered in English without altering the save.");
                    }
                    yield return null;
                    Click("Open Career Menu");
                    yield return null;
                    var statusRoot = Read<GameObject>(rosterView, "statusPanel").transform.Find("StatusPanel");
                    string StatusText(string child) => statusRoot.Find(child).GetComponent<Text>().text;
                    Require(statusRoot.gameObject.activeInHierarchy &&
                        StatusText("NextMatchDetail/Club2/name2") == team &&
                        StatusText("NextMatchDetail/NextMatchDate") == LabelAt("Date/Date") &&
                        StatusText("NextMatchDetail/NextMatchTime") == (finalMatch ? "10 days left" : "1 day left") &&
                        StatusText("Bg/Zhi/Text") == "Intelligence" &&
                        StatusText("SNS/CurrentFans") == Read<int>(career, "CareerFans").ToString(),
                        "Status must show the same fixture, player traits and current fans.");
                    string[] traitKeys = { "De", "Zhi", "Ti", "Mei", "Lao" };
                    for (int i = 0; i < traitKeys.Length; i++)
                    {
                        int points = (int)Invoke(career, "OutingTrait", i);
                        int[] bounds = { 0, 30, 90, 180, 300 };
                        int tier = bounds.Take(4).Count(bound => bound <= points) - 1;
                        string row = "Ability" + traitKeys[i];
                        Require(StatusText(row + "/ProgressText") == $"{points - bounds[tier]}/{bounds[tier + 1] - bounds[tier]}" &&
                            statusRoot.Find(row + "/Front").Cast<Transform>().Count(marker => marker.gameObject.activeSelf) == tier,
                            "Show spendable progress within each tier, including the last 120 points.");
                    }
                    Invoke(rosterView, "Shortcut", KeyCode.Space);
                    Require(Read<int>(rosterView, "CurrentMemberId") == 0 && !statusRoot.gameObject.activeInHierarchy,
                        "Status opens the player even when another member leads the lineup.");
                    Invoke(rosterView, "Shortcut", KeyCode.RightArrow);
                    Require((bool)Invoke(travel, "TryBack") && statusRoot.gameObject.activeInHierarchy &&
                        !Read<bool>(rosterView, "Listing"), "Return directly to status after cycling members.");
                    yield return null;
                    Click("Close Career Status");
                    Require(!Read<bool>(rosterView, "IsOpen") && ShopText("Free Time Location") == translatedLocation &&
                        Read<int>(Read<object>(travel, "selected"), "id") == visitedSite,
                        "Status preserves the visited scene.");
                    yield return null;
                    Click("Open Career Menu");
                    yield return null;
                    Click("Open Career Home Team");
                    yield return null;
                    var lineup = (IReadOnlyList<int>)Invoke(career, "TeamMembers");
                    var cards = Read<List<Button>>(rosterView, "cards");
                    Require(cards.Count(button => button.gameObject.activeInHierarchy) == lineup.Count &&
                        cards[0].transform.Find("Select").gameObject.activeInHierarchy &&
                        Read<Button>(rosterView, "detail").GetComponentInChildren<Text>().text == "View details",
                        "Show the saved lineup with the first card selected and the English detail action.");
                    Invoke(rosterView, "Shortcut", KeyCode.LeftArrow);
                    yield return null;
                    Require(Read<int>(rosterView, "CurrentMemberId") == lineup[lineup.Count - 1],
                        "Wrap from the first card to the last reserve.");
                    yield return null;
                    Click("Career Team Card " + lineup[lineup.Count - 1]);
                    Require(!Read<bool>(rosterView, "Listing") && (bool)Invoke(travel, "TryBack") &&
                        cards[lineup.Count - 1].transform.Find("Select").gameObject.activeInHierarchy,
                        "Click the selected reserve to open details and return to the same card.");
                    Invoke(rosterView, "Shortcut", KeyCode.RightArrow);
                    for (int i = 0; i < lineup.Count && Read<int>(rosterView, "CurrentMemberId") != 0; i++)
                        Invoke(rosterView, "Shortcut", KeyCode.RightArrow);
                    Invoke(rosterView, "Shortcut", KeyCode.Space);
                    yield return null;
                    Require(ShopText("Player Career Coach Scout Nickname") == Read<string>(career, "PlayerNickname") &&
                        Read<Button>(rosterView, "food").GetComponentInChildren<Text>().text == "Use food",
                        "Show the player's own profile and English action after scouting.");
                    var visited = new HashSet<int>();
                    foreach (int member in lineup)
                    {
                        int id = Read<int>(rosterView, "CurrentMemberId");
                        visited.Add(id);
                        var portrait = Resources.Load<Sprite>(id == 0 ? "PlayerCareer/Qualifier/Artwork/UI_0000_主角" :
                            $"PlayerCareer/Qualifier/actor_{id}");
                        if (id == 17)
                            Require(Read<Text>(rosterView, "name").text == "Wang Haocheng", "Use the story's English teammate name.");
                        Require(portrait != null && Read<Image>(rosterView, "portrait").sprite == portrait &&
                            Read<Text>(rosterView, "nextLevel").text == "Next level", "Use each member's original half portrait.");
                        Invoke(rosterView, "Shortcut", KeyCode.RightArrow);
                    }
                    Require(visited.SetEquals(lineup) && Read<int>(rosterView, "CurrentMemberId") == 0,
                        "Cycle through the saved roster including reserves.");
                    yield return null;
                    Click("Close Player Career Coach Scout");
                    yield return null;
                    Click("Close Career Team List");
                    Require(!Read<bool>(rosterView, "IsOpen"), "Back from the team list must restore the map.");
                    PlayerPrefs.SetInt(languageKey, 0);
                    Invoke(travel, "ReturnToLocation", career);
                    yield return null;
                    Require(ShopText("Free Time Location") == location && File.ReadAllText(path) == before,
                        "Scouting must restore the Chinese location and leave the saved career intact.");
                }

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

                IEnumerable VerifyOutings()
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
                    Invoke(travel, "ShowOuting", career, Read<object>(career, "Node"));
                    Canvas.ForceUpdateCanvases();
                    var phone = SocialFeed();
                    int count = Read<IEnumerable>(career, "CareerSocialHistory").Cast<object>().Count();
                    Require(phone.vertical && !phone.horizontal && phone.verticalScrollbar != null &&
                        phone.viewport.GetComponent<Mask>() != null && !Shown("Close Player Career Social") &&
                        !Shown("Open Free Time Social") &&
                        phone.content.Cast<Transform>().Count(item => item.gameObject.activeSelf) == count &&
                        phone.content.Cast<Transform>().Where(item => item.gameObject.activeSelf).Any(item =>
                            item.Find("Notice").gameObject.activeSelf &&
                            item.Find("Notice/Text").GetComponent<Text>().text == Read<string>(career, "OutingPost") &&
                            item.Find("Notice/Fans").GetComponent<Text>().text == $"+{added} 粉丝"),
                        "Reloaded bookstore dialogue must show the saved post and rolled fans in the story phone.");
                    // A single editor frame can exceed the whole slide while a player is building.
                    // Check the blocked click during entry and the next click once the phone is ready.
                    var dialoguePhone = Read<object>(travel, "phone");
                    Require(!Read<bool>(dialoguePhone, "CanAdvance"), "The phone must start off screen.");
                    yield return null; // The original dialogue needs a frame to lay out its raycast target.
                    if (Read<bool>(dialoguePhone, "CanAdvance"))
                    {
                        // Repeated lines in an open phone retain their scroll position and do not replay entry.
                        Invoke(dialoguePhone, "Hide");
                        Invoke(dialoguePhone, "ShowInDialogue", career);
                    }
                    Require(!Read<bool>(dialoguePhone, "CanAdvance"), "The test click must occur during entry.");
                    string beforeSlide = File.ReadAllText(path);
                    Click(HasOutingChoice() ? "Career Outing Choice 0" : "Advance Free Time Dialogue");
                    Require(File.ReadAllText(path) == beforeSlide, "Do not consume an answer before the phone slides in.");
                    double started = EditorApplication.timeSinceStartup;
                    while (!Read<bool>(dialoguePhone, "CanAdvance") && EditorApplication.timeSinceStartup - started < 8)
                        yield return null;
                    Require(Read<bool>(dialoguePhone, "CanAdvance"), "The dialogue phone did not finish opening.");
                    Click(HasOutingChoice() ? "Career Outing Choice 0" : "Advance Free Time Dialogue");
                    career = Reload();
                    Require(Read<IEnumerable>(career, "CareerSocialHistory").Cast<object>().Count() == count,
                        "Continuing the phone dialogue must not duplicate the reward notice.");
                    Invoke(travel, "Hide");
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

                void SubmitFoodButton(string expected)
                {
                    var button = EventSystem.current.currentSelectedGameObject;
                    Require(button != null && button.name == expected && button.GetComponent<Button>().IsInteractable(),
                        "Expected food focus on " + expected);
                    ExecuteEvents.Execute(button, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
                }

                IEnumerable VerifyFoodWeekend()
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
                    Require(Invoke(career, "PreviewFoodUse", 1, -1) == null, "A non-member cannot receive a food forecast.");
                    foreach (int target in new[] { teammate, 0 })
                    {
                        Invoke(travel, "Show", career);
                        yield return null;
                        var roster = ((IReadOnlyList<int>)Invoke(career, "TeamMembers")).ToList();
                        if (target == 0)
                        {
                            yield return null;
                            Click("Open Career Menu");
                            yield return null;
                            Click("Open Career Food Bag");
                            yield return null;
                            Click("Use Career Food");
                            yield return null;
                            Click("Career Food Recipient " + roster.IndexOf(target));
                            Require(ShopText("Career Food Details").Contains("自己食用") &&
                                (bool)Invoke(travel, "TryBack") && (bool)Invoke(travel, "TryBack") &&
                                (int)Invoke(career, "FoodCount", 1) == 1,
                                "Cancel self-use from the general bag before entering status.");
                            yield return null;
                            Click("Open Career Menu");
                            yield return null;
                            Click("Open Career Status Details");
                            yield return null;
                            Click("Open Career Member Bag");
                        }
                        else
                        {
                            yield return null;
                            Click("Open Career Menu");
                            yield return null;
                            Click("Open Career Home Team");
                            yield return null;
                            var home = Read<object>(travel, "scout");
                            int other = roster.First(id => id != target);
                            if (Read<int>(home, "CurrentMemberId") == target)
                                Click("Career Team Card " + other);
                            yield return null;
                            Click("Career Team Card " + target);
                            Require(Read<bool>(home, "Listing") && Read<int>(home, "CurrentMemberId") == target &&
                                Read<Button>(home, "detail").GetComponentInChildren<Text>().text == "查看详情",
                                "Selecting a different teammate must highlight the card without opening it.");
                            yield return null;
                            Click("Open Career Team Details");
                            yield return null;
                            Click("Open Player Career Coach Scout Talents");
                            yield return null;
                            Click("Open Career Member Bag");
                        }
                        yield return null;
                        Require(ShopText("Career Food Name") == "特制静心滋补牛肉面" &&
                            ShopText("Career Food Details").Contains("精神 -20"), "The bag must show the actual noodle effects.");
                        yield return null;
                        Click("Use Career Food");
                        yield return null;
                        if (target != 0)
                        {
                            Require((bool)Invoke(travel, "TryBack") && (int)Invoke(career, "FoodCount", 1) == 2,
                                "Back cancels targeted use without spending food.");
                            yield return null;
                            Click("Use Career Food");
                        }
                        yield return null;
                        string person = target == 0 ? "自己" : Read<string>(Invoke(career, "PracticeMember", target), "nickname");
                        var before = ((float Stress, float Spirit))Invoke(career, "FoodRecipientStats", target);
                        var predicted = ((float Stress, float Spirit))Invoke(career, "PreviewFoodUse", 1, target);
                        string change = $"压力 {before.Stress:0.#} → {predicted.Stress:0.#}    精神 {before.Spirit:0.#} → {predicted.Spirit:0.#}";
                        string question = ShopText("Career Store Question");
                        Require(ShopText("Career Food Details").Contains(target == 0 ? "自己食用" : "赠送给 " + person) &&
                            question.Contains(person) && question.Contains("特制静心滋补牛肉面") && question.Contains(change) &&
                            Mathf.Approximately(predicted.Stress, Mathf.Max(0, before.Stress - 60)) &&
                            Mathf.Approximately(predicted.Spirit, Mathf.Max(0, before.Spirit - 20)),
                            "The targeted preview must show the selected diner's capped noodle effects.");
                        if (target == teammate)
                        {
                            string savedBefore = File.ReadAllText(path);
                            yield return null;
                            using (File.Open(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
                                Click("Confirm Career Goods");
                            Require(ShopText("Career Store Question") == question + "\n保存失败，请重试。" &&
                                File.ReadAllText(path) == savedBefore && (int)Invoke(career, "FoodCount", 1) == 2 &&
                                ((float, float))Invoke(career, "FoodRecipientStats", target) == before,
                                "A write failure must retain the choice without committing any effects.");
                        }
                        SubmitFoodButton("Confirm Career Goods");
                        yield return null;
                        Require(ShopText("Career Store Question").StartsWith(target == 0 ? "你已食用" : person + " 已食用", StringComparison.Ordinal) &&
                            ShopText("Career Store Question").Contains(change) &&
                            !Shown("Confirm Career Goods") && !Shown("Use Career Food") && Shown("Continue Career Food Result"),
                            "The result subtitle must report actual changes without a second confirm action.");
                        string committed = File.ReadAllText(path);
                        yield return null;
                        if (target == 0)
                            Require((bool)Invoke(travel, "TryBack"), "Back must acknowledge self-use.");
                        else
                            Click("Continue Career Food Result");
                        Require(File.ReadAllText(path) == committed && !Shown("Career Store Confirmation") &&
                            ShopText("Career Food Name") == (target == 0 ? "销魂盒饭精英版" : "特制静心滋补牛肉面"),
                            "Return to the same stack or the next food after the last serving, without another save.");
                        yield return null;
                        Click("Close Career Goods");
                        career = Reload();
                        Require(((float, float))Invoke(career, "FoodRecipientStats", target) == predicted,
                            "Reload must preserve exactly the condition confirmed before eating.");
                        if (target != 0)
                        {
                            var home = Read<object>(travel, "scout");
                            var stats = ((float Stress, float Spirit))Invoke(career, "FoodRecipientStats", target);
                            Require(Read<int>(home, "CurrentMemberId") == target &&
                                Read<Transform>(home, "talentPanel").gameObject.activeInHierarchy &&
                                Read<Text>(home, "spirit").text == $"{stats.Spirit:0.#}/" &&
                                Read<Text>(home, "stress").text == $"{stats.Stress:0.#}/",
                                "Return to the same teammate and tab with the reloaded condition.");
                            yield return null;
                            Click("Close Player Career Coach Scout");
                            Require(Read<bool>(home, "Listing") && Read<int>(home, "CurrentMemberId") == target &&
                                (bool)Invoke(travel, "TryBack") && !Read<bool>(home, "IsOpen"),
                                "Return from the gift recipient to the same card, then back to the map.");
                        }
                        else
                        {
                            yield return null;
                            Click("Close Player Career Coach Scout");
                            var selfPanel = Read<GameObject>(Read<object>(travel, "scout"), "statusPanel").transform.Find("StatusPanel");
                            var selfStats = ((float Stress, float Spirit))Invoke(career, "FoodRecipientStats", 0);
                            Require(selfPanel.gameObject.activeInHierarchy &&
                                selfPanel.Find("SpiritLimit/SpiritLimit").GetComponent<Text>().text == $"{selfStats.Spirit:0.#}/" &&
                                selfPanel.Find("StressLimit/StressLimit").GetComponent<Text>().text == $"{selfStats.Stress:0.#}/",
                                "After eating, status must agree with the reloaded player's condition.");
                            yield return null;
                            Click("Close Career Status");
                        }
                        Require((int)Invoke(career, "FoodCount", 1) == (target == 0 ? 0 : 1), "Each confirmed use must survive reload exactly once.");
                    }
                    Invoke(travel, "Hide");
                    career = Reload();
                    Require(!Pass("TryGiftFood", 1, 0) && (int)Invoke(career, "FoodCount", 1) == 0 &&
                        Read<int>(career, "Money") == cash - 200 && Mathf.Approximately(Read<float>(career, "Stress"), Mathf.Max(0, selfStress - 60)),
                        "The actual bag applies the shared -60 pressure payload to oneself and consumes exactly one unit per gift.");
                    Require(Pass("Advance", 0) && Pass("TryContinueCareerCalendarTransition") && Pass("TryOpenEveningPracticeOpponents"),
                        "Using food at noon must leave the evening practice entry open.");
                    var kickoffStress = ((IReadOnlyList<int>)Invoke(career, "TeamMembers")).ToDictionary(id => id,
                        id => (float)Invoke(career, "MatchOpeningStress", id));
                    Play(101, kickoffStress, new[] { 0, teammate });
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
                        if (success)
                            VerifySavedFeed();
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
                    foreach (var frame in VerifyNextOpponent(true))
                        yield return frame;
                    foreach (var frame in TravelTo(8))
                        yield return frame;
                    yield return null;
                    foreach (var frame in TravelTo(14))
                        yield return frame;
                    foreach (var frame in MerchantDialogue())
                        yield return frame;
                    Require(!Shown("Career Training Plan Stock"), "A visitor below the trait requirement must hear the refusal.");
                    yield return null;
                    Click("Advance Career Training Merchant");
                    Require(ShopText("Career Training Merchant Copy").Contains("智力提升到3级再来找我吧"),
                        "The refusal must resolve the trait placeholder and June level before leaving.");
                    yield return null;
                    Click("Advance Career Training Merchant");
                    Require(Shown("Open Career Training Merchant") && Shown("Back to Free Time Map"),
                        "The last refusal must restore the same location and map control.");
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
                    Require(Pass("TryBuyFood", 11, 2, 3) && !Pass("TrySellFood", 1, 2, 1) &&
                        !Pass("TrySellFood", 15, 2, 1) && !Pass("TryBuyFood", 14, 2, 1),
                        "The Wednesday lunch boxes cannot be sold at a closed or locked merchant or bought at the bookstore.");
                    money -= 300;
                    var counter = Read<object>(travel, "foodView");
                    Invoke(travel, "Show", career);
                    yield return null;
                    foreach (var frame in TravelTo(8))
                        yield return frame;
                    yield return null;
                    foreach (var frame in TravelTo(14))
                        yield return frame;
                    foreach (var frame in MerchantDialogue(false))
                        yield return frame;
                    Click("Advance Career Training Merchant");
                    Require(!Shown("Career Training Plan Merchant") && !Shown("Career Training Plan Stock") &&
                        Shown("Open Career Training Merchant"), "Declining must return to the same shop location.");
                    foreach (var frame in MerchantDialogue())
                        yield return frame;
                    PlayerPrefs.SetInt(languageKey, 1);
                    yield return null;
                    Click("Advance Career Training Merchant");
                    yield return null;
                    Click("Select Career Training Offer 1");
                    string support = ShopText("Career Food Name");
                    Require(support == "Support XP training 9" && ShopText("Career Food Details").Contains("12 Integrity points") &&
                        ShopText("Career Food Details").Contains("20 available at this level") &&
                        EventSystem.current.currentSelectedGameObject?.name == "Buy Career Training Plan",
                        "The support plan must show spendable progress rather than total Integrity and focus the payment action.");
                    ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject, new BaseEventData(EventSystem.current),
                        ExecuteEvents.submitHandler);
                    Invoke(counter, "StoreShortcut", KeyCode.S);
                    string RemainingBalance() => $"{money - 6000}G left after unlock · Training costs 12 Integrity per session";
                    Require(ShopText("Career Store Question") == $"Spend 6000G to unlock {support}?\n{RemainingBalance()}" &&
                            EventSystem.current.currentSelectedGameObject?.name == "Buy Career Training Plan" &&
                            EventSystem.current.currentSelectedGameObject?.GetComponent<Button>().navigation.selectOnDown?.name ==
                        "Cancel Career Goods Confirmation", "Keyboard submission must focus the plan payment and allow moving to Cancel.");
                    Require(Shown("Career Training Plan Stock") && Read<int>(career, "Money") == money,
                        "Confirmation must block tab shortcuts and must not charge.");
                    yield return null;
                    Click("Cancel Career Goods Confirmation");
                    Invoke(counter, "StoreShortcut", KeyCode.S);
                    yield return null;
                    Click("Increase Career Goods Quantity");
                    Require(ShopText("Career Food Details").Contains("Sell for 100G"), "Two lunch boxes must sell for 100G.");
                    Click("Confirm Career Goods");
                    Require(ShopText("Career Store Question") == "Sell Deluxe lunch box ×2 for 100G?",
                        "The sale must quote the proceeds, not the retail price.");
                    yield return null;
                    Click("Cancel Career Goods Confirmation");
                    Invoke(counter, "StoreShortcut", KeyCode.U);
                    yield return null;
                    Click("Use Career Food");
                    yield return null;
                    Click("Career Food Recipient 0");
                    yield return null;
                    Click("Confirm Career Goods");
                    Require(ShopText("Career Store Question").Contains("ate a deluxe lunch box.") &&
                        ShopText("Career Store Question").Contains("Stress") && ShopText("Career Store Question").Contains("Spirit"),
                        "The English result must name the meal and both condition values.");
                    SubmitFoodButton("Continue Career Food Result");
                    yield return null;
                    Click("Close Career Goods");
                    Require(ShopText("Career Goods Quantity") == "2/2" && Read<int>(career, "Money") == money,
                        "One gift must reduce inventory without collecting the cancelled sale.");
                    yield return null;
                    Click("Decrease Career Goods Quantity");
                    yield return null;
                    Click("Confirm Career Goods");
                    yield return null;
                    Click("Confirm Career Goods");
                    money += 50;
                    Require(ShopText("Career Goods Feedback") == "Sold." && Read<int>(career, "Money") == money &&
                        (int)Invoke(career, "FoodCount", 2) == 1 && (int)Invoke(career, "FoodStock", 2) == 0,
                        "The merchant pays half in gold without refilling the restaurant.");
                    Invoke(counter, "StoreShortcut", KeyCode.B);
                    Require(ShopText("Career Food Name") == support, "Returning to plans must keep the selected offer.");
                    yield return null;
                    Click("Buy Career Training Plan");
                    yield return null;
                    using (File.Open(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
                        Click("Buy Career Training Plan");
                    Require(ShopText("Career Store Question").Contains("Save failed") &&
                        ShopText("Career Goods Feedback").Contains("Save failed") && Read<int>(career, "Money") == money &&
                        !Pass("IsTrainingOfferSold", 12018), "A blocked write must leave the purchase pending and retryable.");
                    yield return null;
                    Click("Buy Career Training Plan");
                    Require(ShopText("Career Store Question") == $"Unlocked <color=#ffc600>{support}</color>.\n{RemainingBalance()}" &&
                        !Shown("Select Career Training Offer 1") && ShopText("Career Goods Quantity") == "1/1" &&
                        ShopText("Career Food Name") == "Tank XP training 9",
                        "One retry must unlock the support plan and select only the remaining tank plan.");
                    yield return null;
                    Invoke(counter, "StoreShortcut", KeyCode.S);
                    Require(Shown("Continue Career Plan Result") && Shown("Career Training Plan Stock"),
                        "The unlock receipt must block store shortcuts.");
                    SubmitFoodButton("Continue Career Plan Result");
                    yield return null;
                    Click("Close Career Training Shop");
                    PlayerPrefs.SetInt(languageKey, 0);
                    Invoke(travel, "Hide");
                    career = Reload();
                    Require(Read<int>(career, "Money") == money - 6000 && !Pass("TryBuyTraining", 14, 12018) &&
                        (int)Invoke(career, "FoodCount", 2) == 1 && Invoke(career, "TrainingShopAt", 14) != null,
                        "The June sale and support unlock must persist without using the noon outing.");
                    RejectSaleAt(1);
                    RejectSaleAt(15);

                    LegacyPlayerCareerJuneValidation.Reach(path, ref career, june, "evening3:free");
                    int noticesBeforePurchase = Read<IEnumerable>(career, "CareerSocialHistory").Cast<object>().Count();
                    Invoke(travel, "Show", career);
                    yield return null;
                    foreach (var frame in TravelTo(1))
                        yield return frame;
                    foreach (var frame in MerchantDialogue())
                        yield return frame;
                    Require(ShopText("Career Goods Title").Contains($"粉丝 {fans}") &&
                        ShopText("Career Food Details").Contains("50 粉丝") && !Pass("TrySellFood", 14, 2, 1),
                        "The night counter must distinguish fan costs from cash and close the noon bookstore.");
                    yield return null;
                    Click("Select Career Training Offer 5");
                    yield return null;
                    Click("Career Goods Sell Tab");
                    yield return null;
                    Click("Confirm Career Goods");
                    yield return null;
                    Click("Confirm Career Goods");
                    money += 50;
                    Require(Read<int>(career, "Money") == money - 6000 && Read<int>(career, "CareerFans") == fans,
                        "Even at the bar a sale pays gold, never fans.");
                    CheckEmptyShelf("没有可出售的食品。", "Career Goods Buy Tab");
                    yield return null;
                    Click("Career Goods Buy Tab");
                    Require(ShopText("Career Food Name") == "粉丝驱动辅助训练3" &&
                        ShopText("Career Goods Quantity") == "1/1" && Shown("Select Career Training Offer 5"),
                        "The bar must restore the sixth plan after selling, with one unlock per offer.");
                    yield return null;
                    Click("Select Career Training Offer 0");
                    yield return null;
                    Click("Buy Career Training Plan");
                    Require(ShopText("Career Store Question").StartsWith("支付 4000 粉丝", StringComparison.Ordinal) &&
                        Read<int>(career, "CareerFans") == fans, "The bar must quote fans before charging them.");
                    yield return null;
                    Click("Buy Career Training Plan");
                    yield return null;
                    Require(Shown("Continue Career Plan Result") && Read<int>(career, "CareerFans") == fans - 4000,
                        "A fan plan must have its own receipt, charged in fans.");
                    SubmitFoodButton("Continue Career Plan Result");
                    yield return null;
                    Click("Close Career Training Shop");
                    Invoke(travel, "Hide");
                    career = Reload();
                    Require((int)Invoke(career, "FoodCount", 2) == 0 && !Pass("TrySellFood", 1, 2, 1) &&
                        Read<int>(career, "CareerFans") == fans - 4000 && !Pass("TryBuyTraining", 1, 12113) &&
                        !Pass("TryBuyTraining", 1, 12101) && Read<int>(career, "Money") == money - 6000 &&
                        Read<IEnumerable>(career, "CareerSocialHistory").Cast<object>().Count() == noticesBeforePurchase,
                        "The June fan plan must charge only 4000 fans, and all prior-month offers must be closed.");

                    var nextDay = june.AddDays(1);
                    LegacyPlayerCareerJuneValidation.Reach(path, ref career, nextDay, "calendar:train:plan");
                    ExportScene(path, "PlanJune");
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
                        bool supportPlan = plan == 20609;
                        PlayerPrefs.SetInt(languageKey, supportPlan ? 1 : 0);
                        int priorFans = Read<int>(career, "CareerFans");
                        int priorTrait = (int)Invoke(career, "OutingTrait", 0);
                        Invoke(training, "Show", career);
                        yield return null;
                        var planOrder = Read<Dropdown>(training, "planSort");
                        var planScroll = Read<ScrollRect>(training, "planScroll");
                        int Highlighted() => Read<int>(Read<object>(training, "selectedPlan"), "id");
                        Require(planOrder.IsInteractable() && planOrder.captionText.text ==
                            (supportPlan ? "Level (high to low)" : "等级降序") && Highlighted() == 30201,
                            "The highest level must open first, breaking ties by descending plan ID.");
                        planOrder.Show();
                        yield return null;
                        var choices = planOrder.transform.Find("Dropdown List").GetComponentsInChildren<Toggle>();
                        Require(choices.Length == 2 && (bool)Invoke(training, "TryConfirm") && CurrentAction() == "TrainingPlan",
                            "Return in the original level menu must not accept a plan.");
                        ExecuteEvents.Execute(choices[1].gameObject, new PointerEventData(EventSystem.current)
                            { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
                        double menuDeadline = Time.realtimeSinceStartupAsDouble + 2;
                        while (planOrder.transform.Find("Dropdown List") != null && Time.realtimeSinceStartupAsDouble < menuDeadline)
                            yield return null;
                        Require(planOrder.captionText.text == (supportPlan ? "Level (low to high)" : "等级升序") &&
                            Highlighted() == 10001 && planScroll.content.GetChild(0).Find("Selected").gameObject.activeSelf &&
                            planScroll.content.GetChild(planScroll.content.childCount - 1).name == "Select Player Career Training Plan 30201" &&
                            File.ReadAllText(path) == morning, "Sorting must update cards, highlight and preview without committing a choice.");
                        planScroll.verticalNormalizedPosition = 0;
                        yield return null;
                        Click($"Select Player Career Training Plan {plan}");
                        var cost = Read<RectTransform>(training, "plan").Find("Right/Detail/" + (supportPlan ? "Character" : "Fans"));
                        Require(Highlighted() == plan && cost.gameObject.activeInHierarchy &&
                            cost.Find("Info").GetComponent<Text>().text == (supportPlan ? "Integrity (20 available at this level)" : $"粉丝（现有 {priorFans}）") &&
                            cost.parent.Find("Understand/Info").GetComponent<Text>().text ==
                                (supportPlan ? "Hero knowledge (Support)" : "战士英雄理解") &&
                            cost.Find("Value").GetComponent<Text>().text == (supportPlan ? "- 12" : "- 50"),
                            "The ascending card must quote the selected plan's repeat cost and available balance.");
                        yield return null;
                        Click("Confirm Player Career Training Plan");
                        Invoke(training, "Show", career);
                        yield return null;
                        Click("Return to Player Career Training Plan");
                        Invoke(training, "Show", career);
                        Require(planOrder.value == 1 && Highlighted() == plan && Read<int>(career, "CareerFans") == priorFans &&
                            (int)Invoke(career, "OutingTrait", 0) == priorTrait && Read<int>(career, "Stamina") == 90,
                            "Backing out before training must restore the highlighted plan and sort without a charge.");
                        yield return null;
                        Click("Confirm Player Career Training Plan");
                        career = Reload();
                        Require(Read<int>(Read<object>(career, "ActiveCareerTrainingPlan"), "id") == plan,
                            "The hero checkpoint must remember the ID selected in ascending order.");
                        int allowed = Enumerable.Range(1, 60).First(id => Pass("CanTrainHero", id));
                        int excluded = Enumerable.Range(1, 60).First(id => !Pass("CanTrainHero", id));
                        Invoke(training, "Show", career);
                        yield return null;
                        Require(!Pass("ChooseTrainingHero", excluded) &&
                            !canvas.GetComponentsInChildren<Button>().Any(button => button.name == $"Select Player Career Training Hero {excluded}"),
                            "The hero chooser and model must both exclude other roles.");
                        yield return null;
                        Click($"Select Player Career Training Hero {allowed}");
                        yield return null;
                        var chooser = Read<object>(training, "heroes");
                        var slotButton = Read<Button>(chooser, "remove");
                        var visibleIds = Read<List<int>>(chooser, "visibleHeroes");
                        string pendingHero = File.ReadAllText(path);
                        Require(slotButton.gameObject.activeInHierarchy && slotButton.IsInteractable() &&
                            Read<Button>(chooser, "confirm").GetComponentInChildren<Text>().text ==
                                (supportPlan ? "Start training" : "开始训练") &&
                            slotButton.transform.Find("Item/Delete").GetComponent<Image>().sprite.name == "delete2" &&
                            slotButton.transform.Find("Item/Icon").GetComponent<Image>().sprite != null &&
                            visibleIds.SequenceEqual(Enumerable.Range(1, 60).Where(id => Pass("CanTrainHero", id))),
                            "The selected hero and delete mark must occupy the original active slot beside the eligible roster.");
                        yield return null;
                        ClickButton(canvas.GetComponentsInChildren<Button>().Single(button =>
                            button.name == $"Select Player Career Training Hero {allowed}"), PointerEventData.InputButton.Right);
                        var sheet = Read<object>(chooser, "details");
                        Require(Read<bool>(sheet, "IsOpen") && !Read<Button>(sheet, "previous").interactable &&
                            (bool)Invoke(training, "TryConfirm") && CurrentAction() == "TrainingHero",
                            "Opening a sheet must keep the first eligible hero selected without starting the drill.");
                        Invoke(sheet, "Shortcut", KeyCode.RightArrow);
                        Require(Read<int>(sheet, "selected") == visibleIds[1] &&
                            Read<Transform>(sheet, "detail").Find("BasePanel/Bg/Image (2)/Eco").GetComponent<Text>().text ==
                                (supportPlan ? "Gold bonuses" : "金币加成") && (bool)Invoke(training, "TryBack") &&
                            Read<int>(chooser, "chosen") == allowed && File.ReadAllText(path) == pendingHero,
                            "Paging follows the paid role filter. Escape must restore the previous pick without writing.");
                        yield return null;
                        Click("Remove Player Career Training Hero");
                        Require(!Shown("Confirm Player Career Training Hero") && !slotButton.IsInteractable() &&
                            slotButton.transform.Find("Lock").GetComponent<Image>().sprite.name == "icon_hero" &&
                            File.ReadAllText(path) == pendingHero, "Clearing the slot must restore the empty icon without charging.");
                        yield return null;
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
                        string beforeClaim = File.ReadAllText(path);
                        career = Reload();
                        Invoke(training, "Show", career);
                        yield return null;
                        Require(ShopText("Career Training Costs Paid") == (supportPlan
                            ? "Support XP training 9\nStamina -90 (0 left)  ·  Integrity -12 (8 left at this level)"
                            : $"粉丝驱动战士训练3\n行动力 -90（剩余 0）  ·  粉丝 -50（剩余 {priorFans - 50}）") &&
                            File.ReadAllText(path) == beforeClaim, "Reopening must show only the paid charge and remaining balance.");
                        yield return null;
                        Click("Confirm Player Career Training Result");
                        Invoke(training, "Hide");
                        Require(!Pass("SettleTraining"), "Claiming a paid training reward twice must be rejected.");
                        career = Reload();
                        Require((int)Invoke(career, "HeroUnderstanding", allowed) == priorUnderstanding + understanding &&
                            Mathf.Approximately((float)Invoke(career, "AccumulatedExperience", 0), priorExperience + experience),
                            "Reloading the paid training result must preserve the earned experience and hero understanding.");
                        LegacyPlayerCareerJuneValidation.Reach(path, ref career, nextDay.AddDays(1), "calendar:day:transition");
                        Require((int)Invoke(career, "HeroUnderstanding", allowed) == priorUnderstanding + understanding,
                            "The spent plan and its hero must remain valid in historical training after midnight.");
                    }
                    Debug.Log("Original training plan merchants passed: named locations, June stock, dialogue refusal, cash and fan purchases, paid training, and prior-day save reload.");

                    void RejectSaleAt(int scene)
                    {
                        var copy = JsonUtility.FromJson(File.ReadAllText(path), checkpointType);
                        var foods = Read<Array>(calendarField.GetValue(copy), "foodReceipts");
                        object sale = foods.GetValue(foods.Length - 1);
                        sale.GetType().GetField("scene").SetValue(sale, scene);
                        foods.SetValue(sale, foods.Length - 1);
                        Require(!(bool)type.GetMethod("CanResume", BindingFlags.Static | BindingFlags.NonPublic)
                            .Invoke(null, new[] { copy }), "A sale at a closed or inaccessible counter must invalidate the copy.");
                    }

                    IEnumerable MerchantDialogue(bool accept = true)
                    {
                        foreach (string button in new[] { "Open Career Training Merchant", "Advance Career Training Merchant",
                                     "Advance Career Training Merchant", accept ? "Accept Career Training Merchant" : "Decline Career Training Merchant" })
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

                ScrollRect SocialFeed() => canvas.GetComponentsInChildren<ScrollRect>().Single(item =>
                    item.content != null && item.content.Find("Player Career Social Notice 0") != null);

                object CreatePhone() => Activator.CreateInstance(assembly.GetType("ESportsClub.Club.LegacyPlayerCareerSocialView", true),
                    Members, null, new object[] { canvas.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") }, null);

                void VerifySavedFeed()
                {
                    var phone = CreatePhone();
                    var history = Read<IEnumerable>(career, "CareerSocialHistory").Cast<object>().ToArray();
                    Invoke(phone, "Show", career, null);
                    Canvas.ForceUpdateCanvases();
                    var feed = SocialFeed();
                    var items = feed.content.Cast<Transform>().Where(item => item.gameObject.activeSelf).ToArray();
                    Require(items.Length == history.Length && items.Length <= 10, "Render every saved notice once.");
                    for (int i = 0; i < items.Length; i++)
                    {
                        int level = Read<int>(history[i], "level");
                        Require(items[i].Find("Notice").gameObject.activeSelf == (level == 0) &&
                            (level == 0 || items[i].Find("LevelChange/LevelBg/Level").GetComponent<Text>().text == level.ToString()),
                            "Older notices must retain their own rank in reverse posting order.");
                    }
                    if (items.Length >= 4)
                    {
                        Require(feed.content.rect.height > feed.viewport.rect.height, "Long history must overflow the viewport.");
                        feed.OnScroll(new PointerEventData(EventSystem.current) { scrollDelta = Vector2.down });
                        Require(feed.verticalNormalizedPosition < 1, "Scrolling must reveal older posts.");
                        Invoke(phone, "TryClose");
                        Invoke(phone, "Show", career, null);
                        Require(feed.verticalNormalizedPosition > .999f, "Reopening must start at the latest post.");
                    }
                    Invoke(phone, "TryClose");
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
                    object social = CreatePhone();
                    var story = (RectTransform)new GameObject("Social return target", typeof(RectTransform)).transform;
                    story.SetParent(canvas.transform, false);
                    Invoke(social, "BindStory", story);
                    Invoke(social, "Show", career, null);
                    yield return null;
                    Require(!story.gameObject.activeSelf, "Opening the standalone phone must hide the story controls.");
                    var feed = SocialFeed();
                    var row = feed.content.GetChild(0);
                    string SocialText(string label) => row.Find(label).GetComponent<Text>().text;
                    string line = SocialText("Time");
                    string stamp = april.AddSeconds(Read<int>(latest, "second")).ToString(
                        PlayerPrefs.GetInt("timeformat", 0) is 1 or 2 ? "MM/dd HH:mm" : "dd/MM HH:mm",
                        System.Globalization.CultureInfo.InvariantCulture);
                    Require(line == stamp && row.Find("LevelChange").gameObject.activeInHierarchy &&
                        !row.Find("Notice").gameObject.activeSelf && SocialText("LevelChange/Text") == "升级到" &&
                        SocialText("LevelChange/LevelBg/Level") == "2" && SocialText("LevelChange/Title") == "社交新人",
                        "The social history must render the persisted interview upgrade at its original rank.");
                    double opened = EditorApplication.timeSinceStartup;
                    while (EditorApplication.timeSinceStartup - opened < 1.1) yield return null;
                    Click("Close Player Career Social");
                    Require(!feed.gameObject.activeInHierarchy && story.gameObject.activeSelf, "Back must return to the story.");
                    PlayerPrefs.SetInt(languageKey, 1);
                    Invoke(social, "Show", career, null);
                    yield return null;
                    var info = feed.transform.parent.Find("Info");
                    Require(SocialText("Time") == line && SocialText("LevelChange/Text") == "Promoted to" &&
                        SocialText("LevelChange/Title") == "Newcomer" && info.Find("Fans").GetComponent<Text>().text == "300" &&
                        info.Find("Player Career Social Pay").GetComponent<Text>().text == "Salary bonus\n+100G" &&
                        info.Find("Title").GetComponent<Text>().text == "Newcomer",
                        "A language switch must preserve the rank, fan bonus and timestamp.");
                    Require((bool)Invoke(social, "TryClose") && story.gameObject.activeSelf && !(bool)Invoke(social, "TryClose"),
                        "Escape must close only an open standalone phone.");
                    string beforePhone = File.ReadAllText(path);
                    Invoke(travel, "Show", career);
                    var badge = Read<Button>(travel, "social");
                    Require(badge.transform.Find("Image").GetComponent<Image>().sprite?.name == "bg_19" &&
                        Read<Text>(travel, "socialTitle").text == "Newcomer" &&
                        Read<Text>(travel, "socialLevel").text == "2", "Show the reloaded interview rank on the outing HUD.");
                    yield return null;
                    Click("Open Free Time Social");
                    yield return null;
                    var savedRow = SocialFeed().content.GetChild(0);
                    Require(savedRow.Find("Time").GetComponent<Text>().text == line &&
                        savedRow.Find("LevelChange/Title").GetComponent<Text>().text == "Newcomer",
                        "The outing phone must show the same saved promotion as the schedule.");
                    double reopened = EditorApplication.timeSinceStartup;
                    while (EditorApplication.timeSinceStartup - reopened < 1.1) yield return null;
                    Click("Close Player Career Social");
                    Require(Shown("Open Free Time Social") && File.ReadAllText(path) == beforePhone,
                        "Returning to free time must not repeat the interview reward.");
                    Invoke(travel, "Hide");
                    PlayerPrefs.SetInt(languageKey, 0);
                    Require(Pass("Advance", 0), "Closing the feed must leave the current scene intact.");
                    career = Reload();
                    Require(Read<IEnumerable>(career, "CareerSocialHistory").Cast<object>().Count() == 1,
                        "Continuing from the loaded interview day must not post duplicates.");
                    Debug.Log("Original career social history passed: interview rank upgrade, reload, displayed title, and no duplicate on advance.");
                }

                void FinishMeal()
                {
                    int money = Read<int>(career, "Money"), stamina = Read<int>(career, "Stamina");
                    float stress = Read<float>(career, "Stress");
                    void Step(string action)
                    {
                        Require(CurrentAction() == action && Pass("Advance", 0), "Unexpected meal step " + action);
                        career = Reload();
                        Require(Read<int>(career, "Money") == money && Read<int>(career, "Stamina") == stamina &&
                            Mathf.Approximately(Read<float>(career, "Stress"), stress), "Reopening a meal must not repeat its effects.");
                    }
                    var lines = Read<string[]>(Read<object>(career, "ActiveMeal"), "story");
                    Step("MealPayment");
                    for (int i = 0; i < lines.Length - 2; i++)
                        Step("MealDining");
                    Step("MealRecovery");
                    Step("MealBenefit");
                    Step("MealLeaving");
                    Step("MealLeaving");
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
                    Click("Open Career Menu");
                    yield return null;
                    Click("Open Career Relationships");
                    Require(Shown("Career Relationships Empty") && !Shown("Career Contact 15") &&
                        !Shown("Travel to Career Contact") && (bool)Invoke(travel, "TryBack"),
                        "Do not show a visitor or a reward before establishing a relationship.");
                    yield return null;
                    foreach (var frame in TravelTo(13))
                        yield return frame;
                    yield return null;
                    foreach (var frame in TravelTo(5))
                        yield return frame;
                    yield return null;
                    Require(!Shown("Talk to Career NPC 0"), "The forum is a PC activity, not a visitor card.");
                    foreach (var visitFrame in WaitForVisitors()) yield return visitFrame;
                    Click("Use Original Player Career Computer");
                    yield return null;
                    Click("Career Outing Choice 0");
                    career = Reload();
                    Require(Read<bool>(career, "InNpcDialogue") && Read<int>(career, "NpcDialogueScene") == 5,
                        "The original dormitory visitor must be reachable and reloadable at scene five.");
                    bool dormReward = false;
                    PlayerPrefs.SetInt(languageKey, 1);
                    Require((string)Invoke(career, "NpcName", 15) == "Forum troll" &&
                        (string)Invoke(career, "NpcLineCopy", "{npc:21:nicknmae} / {npc:21:nickanme}") == "Anword / Anword",
                        "The authored nickname spelling variants must resolve at display time.");
                    for (int lineIndex = 0; Read<bool>(career, "InNpcDialogue") && lineIndex < 72; lineIndex++)
                    {
                        var line = Read<object>(career, "ActiveNpcLine");
                        string displayed = (string)Invoke(career, "NpcLineCopy", Read<string>(line, "text"));
                        Require(!displayed.Contains("{npc:") && !displayed.Contains("{player:"),
                            "A reloaded first visit must resolve names and nicknames.");
                        dormReward |= displayed.Contains("Relationship reached level 1\nGained Shock Thrust");
                        if (Read<int>(career, "PendingRelationshipLevel") == 1)
                        {
                            string pendingRank = File.ReadAllText(path);
                            Invoke(travel, "ShowNpc", career);
                            yield return null;
                            var receipt = Read<Transform>(Read<object>(travel, "relationshipResult"), "panel");
                            string At(string child) => receipt.Find(child).GetComponent<Text>().text;
                            Require(At("Content/LevelUp/Tag/Text (5)") == "Mounting Pressure" &&
                                At("Content/LevelUp/Heart/Text (4)") == "Lv. 1" &&
                                At("Content/GetTalent/Text (1)") == "Shock Thrust" &&
                                At("Content/GetTalent/Text (3)").Contains("Spirit cost 50") &&
                                File.ReadAllText(path) == pendingRank, "The reloaded reward must be presented without a second grant.");
                            yield return null;
                            Click("Advance Free Time Dialogue");
                            Require(Read<int>(career, "PendingRelationshipLevel") == 0,
                                "Confirming the original reward must resume the visit.");
                        }
                        else
                            Require(Pass("Advance", 0), "The authored dormitory visit must continue to its relationship result.");
                        career = Reload();
                    }
                    Require(dormReward && !Read<bool>(career, "InNpcDialogue"), "The dormitory visitor must post the original level-one talent.");
                    PlayerPrefs.SetInt(languageKey, 0);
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
                    foreach (var frame in VerifyRelationshipCatalog())
                        yield return frame;
                    File.WriteAllText(path, JsonUtility.ToJson(june));
                    career = Reload();
                    LegacyPlayerCareerJuneValidation.Reach(path, ref career, tuesday, "calendar:noon:free");
                    Require(Read<int>(career, "CoachRelationLevel") == 0 && !Pass("TryStartNpc", 6, 16),
                        "The original coach relationship must begin at level zero during the city arena visit.");
                    Invoke(travel, "Show", career);
                    yield return null;
                    foreach (var frame in TravelTo(4))
                        yield return frame;
                    yield return null;
                    var coach = canvas.GetComponentsInChildren<Button>().Single(button =>
                        button.name.StartsWith("Talk to Career NPC ", StringComparison.Ordinal) &&
                        button.GetComponentInChildren<Text>().text == "赵峰");
                    yield return null;
                    foreach (var visitFrame in WaitForVisitors()) yield return visitFrame;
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
                    Invoke(travel, "Show", career);
                    yield return null;
                    Click("Open Career Menu");
                    yield return null;
                    Click("Open Career Relationships");
                    yield return null;
                    Click("Career Contact 16");
                    Require(Shown("Career Contact 15") && ShopText("Career Contact Name") == "赵峰" &&
                        !Read<Button>(Read<object>(Read<object>(travel, "catalog"), "relationships"), "travel").interactable &&
                        (bool)Invoke(travel, "TryBack"), "The separate coach rank must be visible without enabling a noon visit at night.");
                    Invoke(travel, "Hide");
                    Require(Pass("TryOpenEveningPracticeOpponents") && Pass("SelectPracticeOpponent", 101),
                        "The newly unlocked relationship must allow the normal practice entry.");
                    var members = ((IReadOnlyList<int>)Invoke(career, "TeamMembers")).ToList();
                    var talents = (IEnumerable)Invoke(career, "PracticeOwnedTalents", 0, members.IndexOf(0));
                    var owned = talents.Cast<object>().Select(talent => Read<int>(talent, "id")).ToArray();
                    Require(owned.Contains(10003) && owned.Contains(30003),
                        "Both organically earned relationship talents must remain owned in the normal practice entry.");
                    var shock = talents.Cast<object>().Single(talent => Read<int>(talent, "id") == 10003);
                    var hand = Enum.Parse(Read<object>(career, "PreferredDraftMode").GetType(), "Hand");
                    Require(Pass("ConfirmPracticeLineup") && Pass("SetPracticeDraftMode", hand) &&
                        Pass("EnterPracticeTutorial") && Pass("BeginPracticeDraft", 1729),
                        "The acquired talents must reach the original preparation path.");
                    int player = members.IndexOf(0);
                    var opponent = Read<object>(career, "ActivePracticeOpponent");
                    int bans = Read<int[]>(opponent, "banSides").Length;
                    var order = Read<int[]>(opponent, "pickOrder");
                    // Keep the player's pick incompatible and give two teammates eligible picks via normal manual BP.
                    int partners = 0;
                    for (int turn = 0; turn < 16; turn++)
                    {
                        if (!Read<bool>(career, "PracticeDraftNeedsInput"))
                        {
                            Require(Pass("AdvancePracticeDraft"), "The rival must finish its draft turn.");
                            continue;
                        }
                        bool partner = turn >= bans && order[turn - bans] != player && partners < 2;
                        int hero = Enumerable.Range(1, 30).First(id => Pass("CanLockPracticeHero", id) &&
                            Pass("PracticeTalentEligible", shock, id) == partner);
                        Require(Pass("TryLockPracticeHero", hero), "The player must lock a legal pick or ban.");
                        if (partner) partners++;
                    }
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
                    foreach (var frame in VerifyTalentPairing(preparation, player, options.Single(button => button.name == "Select Player Career Talent 10003")))
                        yield return frame;
                    Invoke(preparation, "Hide");
                    Invoke(travel, "Hide");
                    Debug.Log("Original coach relationship passed: dated arena and dormitory visits, reloadable rewards, and original preparation with both NPC talents.");

                    VerifyOtherRelationships(final.Noon, checkpointType, calendarField);
                    foreach (var frame in VerifyHighRankRewards(final.Noon, checkpointType, calendarField))
                        yield return frame;
                }

                IEnumerable VerifyTalentPairing(object preparation, int player, Button option)
                {
                    int Pick(int slot) => Read<int>(Invoke(career, "PracticePick", 0, slot), "HeroId");
                    string before = File.ReadAllText(path);
                    Require(!option.IsInteractable() && !Pass("SetPracticeTalent", player, 10003),
                        "The wrong class must still block direct equipping.");
                    ExecuteEvents.Execute(option.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
                    int first = Read<int>(preparation, "previewOwner");
                    yield return null;
                    Click("Cycle Career Talent Hero");
                    int owner = Read<int>(preparation, "previewOwner");
                    int outgoing = Pick(player), incoming = Pick(owner);
                    int SkillIndex(object skill) => skill == null ? 0 : Read<int>(skill, "index");
                    int playerSkill = SkillIndex(Invoke(career, "AutomaticPracticeSkill", player, incoming));
                    int partnerSkill = SkillIndex(Invoke(career, "AutomaticPracticeSkill", owner, outgoing));
                    var partnerTalent = Invoke(career, "DefaultPracticeTalent", 0, owner, outgoing);
                    Click("Cycle Career Match Talent Level");
                    var window = Read<object>(preparation, "talentWindow");
                    var tabs = Read<Button[]>(preparation, "tabs");
                    var equipped = Read<Transform>(preparation, "selectedTalent");
                    var row = Read<Transform[]>(preparation, "talentRows")[owner];
                    var confirm = Read<Button>(preparation, "equipPair");
                    var partner = Read<Image>(preparation, "partnerPortrait");
                    var border = equipped.parent.Find("Bg/Image (1)").GetComponent<Image>().sprite;
                    Require(border != null && confirm.image.sprite == border &&
                        Read<Button>(preparation, "cycleHero").image.sprite == border &&
                        Read<Button>(preparation, "cycleTalent").image.sprite == tabs[0].image.sprite &&
                        Read<Button>(preparation, "cycleLevel").image.sprite == tabs[1].image.sprite &&
                        confirm.transform.Find("Icon").GetComponent<Image>().sprite == option.transform.Find("Skill/Icon").GetComponent<Image>().sprite &&
                        confirm.transform.Find("Cost").GetComponent<Text>().text == option.transform.Find("Skill/Cost").GetComponent<Text>().text &&
                        partner.gameObject.activeInHierarchy && partner.sprite != null && partner.sprite == row.Find("Role/Icon").GetComponent<Image>().sprite &&
                        Read<Image>(preparation, "previewPortrait").sprite == row.Find("HeroIcon/Icon").GetComponent<Image>().sprite,
                        "The original tabs and skill slots must preview the chosen hero, trade partner, reward and spirit cost.");
                    Require(first != owner && first != player && owner != player &&
                        Read<Text>(window, "title").text == "震荡突刺" &&
                        Read<Text>(window, "description").text.Contains("英雄 6 级") &&
                        ShopText("Career Talent Pair Summary").Contains("双方自动重选技巧") &&
                        ShopText("Career Talent Pair Summary").Contains(partnerTalent == null ? "无天赋" : Read<string>(partnerTalent, "DisplayName")) &&
                        Read<Image>(preparation, "previewPortrait").sprite != null &&
                        !Pass("TryEquipPracticePair", player, owner, outgoing, Pick(first), 10003) &&
                        !Pass("TryEquipPracticePair", owner, player, incoming, outgoing, 10003) &&
                        !Pass("TryEquipPracticePair", player, owner, outgoing, incoming, int.MaxValue) &&
                        File.ReadAllText(path) == before, "Hover, paging and rejected swaps must leave the checkpoint untouched.");
                    yield return null;
                    Click("Equip Career Talent Pair");
                    career = Reload();
                    Invoke(preparation, "Show", career);
                    Require(Pick(player) == incoming && Pick(owner) == outgoing &&
                        (int)Invoke(career, "PracticeSelectedTalent", 0, player) == 10003 &&
                        (int)Invoke(career, "PracticeSelectedTalent", 0, owner) ==
                            (partnerTalent == null ? 0 : Read<int>(partnerTalent, "id")) &&
                        SkillIndex(Invoke(career, "PracticeMatchSkill", 0, player)) == playerSkill &&
                        SkillIndex(Invoke(career, "PracticeMatchSkill", 0, owner)) == partnerSkill &&
                        option.IsInteractable() && option.transform.Find("Selected").gameObject.activeSelf &&
                        !Read<Button>(preparation, "equipPair").interactable &&
                        !Pass("TryEquipPracticePair", player, owner, outgoing, incoming, 10003),
                        "A single confirmation must restore both heroes, the equipped reward and its highlight after reload.");
                    yield return null;
                    string paired = File.ReadAllText(path);
                    int selected = Read<int>(preparation, "previewIndex");
                    Click("Cycle Career Match Talent");
                    Require(Read<int>(preparation, "previewIndex") != selected && Read<Text>(window, "title").text != "震荡突刺",
                        "Paging must preview another talent without leaving preparation.");
                    Canvas.ForceUpdateCanvases();
                    var slot = (RectTransform)equipped;
                    var pointer = new PointerEventData(EventSystem.current)
                    {
                        position = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, slot.TransformPoint(slot.rect.center))
                    };
                    var hits = new List<RaycastResult>();
                    EventSystem.current.RaycastAll(pointer, hits);
                    Require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == equipped.GetComponent<Button>(),
                        "The equipped talent must remain reachable above its preview.");
                    ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                    Require(Read<int>(preparation, "previewIndex") == selected && Read<Text>(window, "title").text == "震荡突刺" &&
                        !partner.gameObject.activeSelf && !confirm.interactable &&
                        (int)Invoke(career, "PracticeSelectedTalent", 0, player) == 10003 && File.ReadAllText(path) == paired,
                        "Hovering the equipped slot must recover its description without swapping or removing the talent.");
                    Click("Remove Player Career Talent");
                    Invoke(preparation, "Show", career);
                    Require(!equipped.gameObject.activeSelf && Read<Transform>(preparation, "emptyTalent").gameObject.activeSelf,
                        "Only a click may remove the talent and restore the empty slot.");
                    ExecuteEvents.Execute(option.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
                    yield return null;
                    Click("Equip Career Talent Pair");
                    career = Reload();
                    Require((int)Invoke(career, "PracticeSelectedTalent", 0, player) == 10003 &&
                        Pick(player) == incoming && Pick(owner) == outgoing &&
                        Pass("AdvancePracticePreparation") && Pass("AdvancePracticePreparation"),
                        "The exchanged lineup must enter the match.");
                    career = Reload();
                    var seed = Invoke(career, "PreparePracticeSimulationSeed");
                    var match = Activator.CreateInstance(matchType, Members, null, new[] { career, seed }, null);
                    bool seen = false;
                    LegacyCareerPracticeMatchValidation.ResolveMatch(match, board =>
                    {
                        foreach (var piece in board.Capture().Pieces.Where(piece => piece.Side == 0 && piece.Participant.MemberId == 0))
                        {
                            seen = true;
                            Require(piece.Participant.HeroId == incoming && piece.Participant.TalentId == 10003,
                                "Native combat must keep the swapped hero and relationship talent together.");
                        }
                    });
                    Require(seen && Pass("RecordPracticeResult", match), "The player must fight and receive a practice result.");
                    career = Reload();
                    Require(Pass("ConfirmPracticeResult") && !Pass("ConfirmPracticeResult"), "The saved result must settle once.");
                }

                IEnumerable VerifyRelationshipCatalog()
                {
                    string before = File.ReadAllText(path);
                    PlayerPrefs.SetInt(languageKey, 1);
                    Invoke(travel, "Show", career);
                    yield return null;
                    Click("Open Career Menu");
                    yield return null;
                    Click("Open Career Hero Catalog");
                    yield return null;
                    Click("Career Hero Filter 2");
                    yield return null;
                    Click("BtnRelation");
                    yield return null;
                    var catalog = Read<object>(travel, "catalog");
                    var contacts = Read<object>(catalog, "relationships");
                    var relationPanel = Read<Transform>(contacts, "panel");
                    var earned = Read<List<Transform>>(contacts, "awards")[0];
                    Require(ShopText("Career Contact Name") == "Forum troll" && !Shown("Career Contact 16") &&
                        earned.Find("Name").GetComponent<Text>().text == "Talent · Shock Thrust" &&
                        earned.Find("Desc").GetComponent<Text>().text.Contains("Range 2.5 tiles") &&
                        !Shown("Career Relationship Reward 2") &&
                        relationPanel.Find("NPCImage/Portrait").GetComponent<RawImage>().texture != null,
                        "Show only earned ranks after reload, with the actual manual talent range and original portrait.");
                    yield return null;
                    Click("Career Relationship Reward 1");
                    yield return null;
                    var pages = Read<List<int>>(catalog, "compatible");
                    var champions = Read<IDictionary>(catalog, "champions");
                    Require(pages.Count > 1 && pages.SequenceEqual(champions.Keys.Cast<int>()
                        .Where(id => Read<int[]>(champions[id], "characters").Contains(3)).OrderBy(id => id)),
                        "Shock Thrust must list exactly the heroes with the required assassin role.");
                    var talentWindow = Read<object>(catalog, "talentWindow");
                    string Effects() => Read<Text>(talentWindow, "description").text;
                    string initial = Effects();
                    Require(initial.Contains("Hero Lv. 1") && initial.Contains("damage") && initial.Contains("Action -60") &&
                        initial.Contains("Try to move next to the target"), "Show all three effects in English before selecting a hero.");
                    yield return null;
                    Click("Cycle Career Catalog Talent Level");
                    Require(Effects().Contains("Hero Lv. 6") && Effects().Split('\n')[3] != initial.Split('\n')[3],
                        "Changing the preview level must recalculate the damage.");
                    yield return null;
                    Click("Toggle Career Catalog Talent");
                    Require(!Shown("Career Catalog Talent Effects") && Shown("Career Catalog Eco 0"),
                        "Keep the original economy page accessible.");
                    Click("Toggle Career Catalog Talent");
                    yield return null;
                    Click("Next Career Catalog Hero");
                    Require(Read<int>(catalog, "compatibleHero") == pages[1] && Effects().Contains("Hero Lv. 6") &&
                        Shown("Career Catalog Talent Effects") && (bool)Invoke(travel, "TryBack") &&
                        relationPanel.gameObject.activeInHierarchy && Read<int>(contacts, "selected") == 15,
                        "Return from compatible hero paging to the selected relationship.");
                    Invoke(catalog, "Shortcut", KeyCode.LeftArrow);
                    Require(!Read<Button[]>(catalog, "filters")[2].interactable && Read<int>(catalog, "selected") == 1,
                        "Compatible heroes must not replace the original mage selection.");
                    Invoke(catalog, "Shortcut", KeyCode.RightArrow);
                    yield return null;
                    Click("Travel to Career Contact");
                    yield return null;
                    Require(ShopText("Free Time Location").Contains("Player dorm") && !Read<bool>(career, "InNpcDialogue") &&
                        File.ReadAllText(path) == before, "Travel to Monday's meeting point without starting or charging for a visit.");
                    yield return null;
                    foreach (var visitFrame in WaitForVisitors()) yield return visitFrame;
                    Click("Use Original Player Career Computer");
                    yield return null;
                    Click("Career Outing Choice 0");
                    career = Reload();
                    Require(Read<bool>(career, "InNpcDialogue") && Read<int>(career, "NpcDialogueScene") == 5 &&
                        !Pass("TryStartNpc", 5, 15), "The return visit must survive reload without a second start.");
                    Invoke(travel, "Hide");
                    PlayerPrefs.SetInt(languageKey, 0);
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

                IEnumerable VerifyHighRankRewards(string juneNoon, Type checkpointType, FieldInfo calendarField)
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
                    var persisted = File.ReadAllText(path);
                    Invoke(travel, "Show", career);
                    yield return null;
                    Click("Open Career Menu");
                    yield return null;
                    Click("Open Career Relationships");
                    var directoryView = Read<object>(Read<object>(travel, "catalog"), "relationships");
                    var rows = Read<List<Transform>>(directoryView, "awards");
                    Require(Read<List<Transform>>(directoryView, "people").Count(row => row.gameObject.activeSelf) == 11 &&
                        Shown("Career Relationship Reward 10") && rows[1].Find("Desc").GetComponent<Text>().text == "精神上限 +2" &&
                        !rows[1].GetComponent<Button>().interactable && !rows[2].GetComponent<Button>().interactable &&
                        rows[2].Find("Desc").GetComponent<Text>().text.Length > 0,
                        "High ranks must show attribute and skill effect awards without exposing a talent action on them.");
                    yield return null;
                    Click("Career Contact 13");
                    Require(Shown("Career Relationship Reward 7") && !Shown("Career Relationship Reward 8") &&
                        File.ReadAllText(path) == persisted, "Changing contacts must drop surplus reward rows without writing to the save.");
                    Invoke(travel, "Hide");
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
                    var button = canvas.GetComponentsInChildren<Button>().Single(item => item.name == name);
                    ClickButton(button, PointerEventData.InputButton.Left);
                }

                void ClickButton(Button button, PointerEventData.InputButton input)
                {
                    Canvas.ForceUpdateCanvases();
                    string name = button.name;
                    Require(button.IsInteractable(), name + " must be available.");
                    var rectangle = button.targetGraphic.rectTransform;
                    var pointer = new PointerEventData(EventSystem.current)
                    {
                        button = input,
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
                if (hadLanguage) PlayerPrefs.SetInt(languageKey, priorLanguage);
                else PlayerPrefs.DeleteKey(languageKey);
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
