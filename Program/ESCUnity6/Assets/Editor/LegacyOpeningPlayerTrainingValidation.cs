using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidatePlayerTraining()
        {
            const string languageKey = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(languageKey);
            int previousLanguage = PlayerPrefs.GetInt(languageKey);
            LegacyOpeningRecruitmentValidation.VerifyEditedRoster(LegacyOpeningConfig.Game.MOBA);
            LegacyOpeningRecruitmentValidation.VerifyEditedRoster(LegacyOpeningConfig.Game.FPS);
            var league = CreateLeague();
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                PlayerPrefs.SetInt(languageKey, 0);
                void Show(LegacyOpeningLeague state, DateTime date) => InvokeRegionalCup(home, "Show", state, date);
                void Click(string name)
                {
                    var button = CareerButton(home, name);
                    Require(button != null && button.IsInteractable(), $"The training button {name} must be available.");
                    button.onClick.Invoke();
                }
                string TrainingText(string name) => home.GetComponentsInChildren<Text>().Single(label => label.name == name).text;
                var opening = league.OpeningDate;
                void CheckAnnualChanges(Member original, Member now, DateTime date)
                {
                    Click("Training Period 2");
                    Require(TrainingText("Training Period Dates").EndsWith($"{opening:yyyy-MM-dd} → {date:yyyy-MM-dd}"),
                        "The opening-year baseline must survive daily processing and reload.");
                    for (int i = 0; i < 5; i++)
                    {
                        var row = home.GetComponentsInChildren<RectTransform>().Single(item => item.name == $"Training Ability Row {i}");
                        float before = original.Draft.Abilities[i], current = now.Draft.Abilities[i];
                        Require(row.Find("Slider/num").GetComponent<Text>().text == before.ToString("0.00") &&
                            row.Find("Slider/add").GetComponent<Text>().text == (current - before).ToString("+0.00;-0.00;0.00") &&
                            TrainingText($"Training Current {i}") == current.ToString("0.00"),
                            "Each ability must show the selected player's starting value, signed net change and live value.");
                    }
                }
                Show(league, opening);
                var training = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(nav => nav.name == "training");
                var trainingNav = (Button)ReadRegionalCup(training, "button");
                Require(trainingNav.IsInteractable(), "The original homepage training entry must be enabled.");
                trainingNav.onClick.Invoke();
                Click("Compare Training Plans");

                var initial = PlayerMembers(league).Take(2).ToArray();
                Click("Training Ability Changes");
                CheckAnnualChanges(initial[0], initial[0], opening);
                Click("Return From Training Changes");
                var planOptions = RegionalCupItems(ReadRegionalCup(ReadRegionalCup(league, "Training"), "Plans"))
                    .Cast<LegacyOpeningCoachOptions.TrainingPlan>().ToArray();
                int planIndex = Array.FindIndex(planOptions, plan => plan.Id == 10101);
                Require(planIndex >= 0 && planOptions[planIndex] is { Days: 7, EnduranceCost: 4, ExperienceCost: 2 },
                    "The original initial seven-day plan must be available with its actual costs.");
                var plan = planOptions[planIndex];
                for (int page = 0; page < planIndex / 7; page++)
                    Click("Next Training Plans");
                var startButton = CareerButton(home, "Start Player Training");
                Require(!startButton.IsInteractable(), "Browsing must not automatically select the first plan.");
                startButton.onClick.Invoke();
                Require(Active(league, initial[0].Id) == null, "An empty selection must never start training.");
                Click($"Training Plan {planIndex % 7}");
                if (planOptions.Length > 7)
                {
                    Click(planIndex < 7 ? "Next Training Plans" : "Previous Training Plans");
                    Click("Locate Training Plan");
                    Require(CareerButton(home, "Locate Training Plan") == null,
                        "The selected course must be visible again before confirming.");
                }
                Require(TrainingText("Active Training Progress").Contains("预计训练房") &&
                    TrainingText("Training Restriction").Contains("开始后剩余") &&
                    TrainingText("Selected Training Costs").Contains("重点"),
                    "The training quote must show the projected room, focus and resources before purchase.");
                Click("Toggle Training Coach");
                Require(CareerButton(home, "Toggle Training Coach").GetComponentInChildren<Text>().text.Contains("预计加成"),
                    "Coach selection must preview the current share of instruction.");
                Click("Start Player Training");
                startButton.onClick.Invoke();
                Require(Current(league, initial[0].Id).Experience == initial[0].Experience - plan.ExperienceCost &&
                    Current(league, initial[0].Id).Draft.Endurance == initial[0].Draft.Endurance - plan.EnduranceCost &&
                    (int)ReadRegionalCup(Active(league, initial[0].Id), "PlanId") == plan.Id,
                    "A repeated start after paging must charge the selected plan exactly once.");
                Require(CareerButton(home, "Stop Player Training") != null,
                    "The active player must expose the stop action and finish date.");
                Click("Stop Player Training");
                Require(TrainingText("Training Restriction").Contains("不退还") && Active(league, initial[0].Id) != null,
                    "Previewing a stop must warn about lost costs and leave the plan active.");
                Click("Keep Training");
                Require(CareerButton(home, "Confirm Stop Training") == null && Active(league, initial[0].Id) != null,
                    "Keeping a course must dismiss the confirmation without restarting it.");
                int instructorId = (int)ReadRegionalCup(Active(league, initial[0].Id), "CoachId");
                Require(instructorId > 0 && !CareerButton(home, "Compare Training Coaches").IsInteractable(),
                    "An active course must retain its instructor.");
                Click("Compare Training Players");
                Require(TrainingText("Training Profile Quote").Contains("训练中 · 预计结业") &&
                    !CareerButton(home, "Stop Player Training").IsInteractable(),
                    "Active training must show its end date and block stop while comparing players.");
                var frame = home.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Training Player Profile");
                var detail = frame.GetComponentInChildren<LegacyOpeningPlayerDetail>(true);
                ((Button)ReadRegionalCup(detail, "abilityTab")).onClick.Invoke();
                Click("Next Training Player");
                Require((int)ReadRegionalCup(detail, "displayedMemberId") == initial[1].Id &&
                    TrainingText("Training Profile Quote").Contains("开始后剩余") &&
                    !((Button)ReadRegionalCup(detail, "abilityTab")).interactable,
                    "Comparing the next trainee must retain the ability tab and quote the pending course.");
                var more = detail.GetComponentInChildren<LegacyOpeningHeroPool>().transform.Find("DetailBtn").GetComponent<Button>();
                more.onClick.Invoke();
                var pool = home.GetComponentsInChildren<LegacyOpeningMobaPickSelector>().Single(item => item.name == "Training Hero Pool");
                Require((int)ReadRegionalCup(pool, "memberId") == initial[1].Id &&
                    !pool.transform.Find("Select").gameObject.activeSelf && !CareerButton(home, "Select Training Player").IsInteractable(),
                    "The read-only hero pool must follow the preview, without editing BP or changing trainees.");
                ((Button)ReadRegionalCup(pool, "close")).onClick.Invoke();
                Click("Cancel Training Player");
                Require(CareerButton(home, "Stop Player Training").IsInteractable() && Active(league, initial[1].Id) == null,
                    "Cancel must retain the original active trainee.");
                Click("Compare Training Players");
                Click("Next Training Player");
                Click("Select Training Player");
                Click("Compare Training Coaches");
                Click("Preview Solo Training");
                Require(TrainingText("Training Coach Impact") == "不影响其他选手" &&
                    !CareerButton(home, "Start Player Training").IsInteractable(),
                    "Solo preview must leave the original course alone and block the underlying start button.");
                Click("Cancel Training Coach");
                Require(CareerButton(home, "Toggle Training Coach").GetComponentInChildren<Text>().text.Contains("预计加成"),
                    "Cancelling must keep the previously selected coach.");
                Click("Compare Training Coaches");
                Click("Training Coach 0");
                Require(TrainingText("Training Coach Projection").Contains("自主训练"),
                    "Clicking the selected original coach card again must deselect the instructor.");
                Click("Training Coach 0");
                var trainingModel = ReadRegionalCup(league, "Training");
                float Bonus() => (float)InvokeRegionalCup(trainingModel, "CoachBonus", Current(league, initial[0].Id), instructorId);
                float prior = Bonus();
                string projection = TrainingText("Training Coach Impact");
                Require(projection.Contains($"{prior:P1} →") &&
                    TrainingText("Training Coach Costs").Contains("4 体力、2 经验") &&
                    CareerButton(home, "Training Coach 0").transform.Find("Select").gameObject.activeSelf,
                    "The original card must show selection and disclose shared instruction and costs.");
                Click("Apply Training Coach");
                Require(Active(league, initial[1].Id) == null && Bonus() == prior &&
                    Current(league, initial[1].Id).Experience == initial[1].Experience &&
                    Current(league, initial[1].Id).Draft.Endurance == initial[1].Draft.Endurance,
                    "Choosing a coach must not enroll, spend resources or change a teammate's bonus.");
                Click("Start Player Training");
                Require(projection.Contains($"{prior:P1} → {Bonus():P1}") &&
                    (int)ReadRegionalCup(Active(league, initial[1].Id), "CoachId") == instructorId,
                    "The actual shared bonus must match the preview.");
                Require(initial.All(member => Current(league, member.Id).Experience == member.Experience - plan.ExperienceCost &&
                    Current(league, member.Id).Draft.Endurance == member.Draft.Endurance - plan.EnduranceCost &&
                    Active(league, member.Id) != null), "Each trainee must pay the original costs exactly once.");
                Click("Close Club Training");

                var firstMatch = league.FriendlyFixtures[0].Date.Date;
                var completion = opening.AddDays(plan.Days);
                var advance = (Button)ReadRegionalCup(home, "continueButton");
                var calendar = ContinueSummer2019Calendar(home, advance, firstMatch);
                while (calendar.MoveNext())
                    yield return calendar.Current;
                Require(initial.Any(member => Current(league, member.Id).Draft.Abilities
                    .Zip(member.Draft.Abilities, (now, before) => now > before).Any(grew => grew)),
                    "Advancing normal calendar days must apply signed training to the actual players.");

                float beforeMatch = PlayerMembers(league).Sum(member => member.Experience);
                var fixture = league.GetDuePlayerFixture(firstMatch, _ => false);
                PlayRegionalGame(league, firstMatch, native: true, win: true);
                Require(league.GetMobaResult(fixture)?.Statistics != null &&
                    PlayerMembers(league).Sum(member => member.Experience) > beforeMatch,
                    "A real completed game must award experience through the career result path.");

                var development = league.GetMobaResult(fixture).Development;
                Require(development.Count == 5 && development.All(entry =>
                    Current(league, entry.MemberId).Experience == entry.ExperienceAfter &&
                    Current(league, entry.MemberId).Draft.Endurance == entry.EnduranceAfter),
                    "A MOBA match must record the actual experience and endurance applied to each starter.");
                var middle = initial.Select(member => Current(league, member.Id)).ToArray();
                (league, _) = Reload(league, firstMatch);
                Require(middle.All(member => Active(league, member.Id) != null &&
                    (int)ReadRegionalCup(Active(league, member.Id), "CoachId") == instructorId &&
                    Current(league, member.Id).Experience == member.Experience &&
                    Current(league, member.Id).Draft.Endurance == member.Draft.Endurance &&
                    Current(league, member.Id).Draft.Abilities.SequenceEqual(member.Draft.Abilities)),
                    "Reload must preserve each active plan, paid resource cost, native match experience, and earned ability.");
                var restoredFixture = (LegacyOpeningLeague.PlayerFixture)InvokeRegionalCup(league, "GetScheduledPlayerFixture", firstMatch);
                Require(league.GetMobaResult(restoredFixture).Development.SequenceEqual(development),
                    "MOBA must restore the per-game settlement without reapplying it.");
                Show(league, firstMatch);
                calendar = ContinueSummer2019Calendar(home, advance, completion);
                while (calendar.MoveNext())
                    yield return calendar.Current;
                Require(initial.All(member => Active(league, member.Id) == null) &&
                    CareerButton(home, "Acknowledge Training Report") is { } confirmation && confirmation.IsInteractable(),
                    "Normal date advancement must finish both plans and open the original mandatory team report.");
                var mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
                ((Dropdown)ReadRegionalCup(mailbox, "category")).value = 2;
                void OpenTrainingLetter()
                {
                    var row = mailbox.GetComponentsInChildren<Button>().First(button =>
                        button.name == "emailItem" && button.transform.Find("title").GetComponent<Text>().text == "选手训练报告");
                    row.onClick.Invoke();
                }
                OpenTrainingLetter();
                PlayerPrefs.SetInt(languageKey, 1);
                Click("Next Training Report Member");
                Require(home.GetComponentsInChildren<Text>().Any(label => label.name == "Training Report Heading" &&
                    label.text == "Player training report") && home.GetComponentsInChildren<Text>().Any(label =>
                    label.name == "Training Report Growth" && label.text.Contains("Solo kills")) &&
                    CareerButton(home, "Acknowledge Training Report").GetComponentInChildren<Text>().text == "Confirm",
                    "Paging the pending report must refresh labels and ability names without acknowledging it.");
                PlayerPrefs.SetInt(languageKey, 0);
                Click("Previous Training Report Member");
                advance.onClick.Invoke();
                Require((DateTime)ReadRegionalCup(home, "CurrentDate") == completion &&
                    (bool)ReadRegionalCup(league, "MandatoryClubMailPending"),
                    "Continue must keep the date at a pending training report.");
                OpenTrainingLetter();
                Require(CareerButton(home, "Acknowledge Training Report") != null,
                    "The report still needs a response when reopened after Continue.");

                var completed = initial.Select(member => Current(league, member.Id)).ToArray();
                PlayerPrefs.SetInt(languageKey, 1);
                Click("Next Training Report Member");
                string selectedReport = TrainingText("Training Report Member");
                Click("View Training From Report");
                Require(TrainingText("Training History Title") == selectedReport &&
                    home.GetComponentsInChildren<RectTransform>().Count(row => row.name.StartsWith("Completed Training Ability ")) == 5 &&
                    home.GetComponentsInChildren<RectTransform>().Any(row => row.name.StartsWith("Completed Training Ability ") &&
                        row.Find("name").GetComponent<Text>().text == "Solo kills") &&
                    TrainingText("Training History Room").Contains("Training room Lv.") &&
                    (bool)ReadRegionalCup(league, "MandatoryClubMailPending"),
                    "The exact selected trainee must open without acknowledging or reapplying the pending report.");
                Require(CareerButton(home, "Open Training Reports").GetComponentInChildren<Text>().text == "Pending report",
                    "The pending report link must be distinct from the general team mailbox.");
                Click("Open Training Reports");
                Require(TrainingText("Training Report Member") == selectedReport &&
                    ((Dropdown)ReadRegionalCup(mailbox, "category")).value == 2 &&
                    CareerButton(home, "Acknowledge Training Report") != null,
                    "Return to the same report page without opening a different inbox item.");
                Click("View Training From Report");
                Click("Training Member 2");
                Require(TrainingText("Training History Growth") == "No recent training results." &&
                    !home.GetComponentsInChildren<RectTransform>().Any(row => row.name.StartsWith("Completed Training Ability ")) &&
                    !CareerButton(home, "Select Previous Training Plan").IsInteractable(),
                    "Changing to an untrained player must clear all previous results and disable reuse.");
                Click("Training Ability Changes");
                Click("Training Member 0");
                var friday = completion;
                while (friday > opening && friday.DayOfWeek != DayOfWeek.Friday)
                    friday = friday.AddDays(-1);
                Require(TrainingText("Training Period Dates").Contains($"{friday:yyyy-MM-dd} →") &&
                    TrainingText("Training Period Columns").Contains("all sources"),
                    "Weekly changes must start on Friday or the opening date.");
                Click("Training Period 1");
                var month = completion.AddDays(1 - completion.Day);
                Require(TrainingText("Training Period Dates").Contains($"{(month < opening ? opening : month):yyyy-MM-dd} →"),
                    "Monthly changes must reset on the first day.");
                CheckAnnualChanges(initial[0], completed[0], completion);
                Click("Training Member 1");
                CheckAnnualChanges(initial[1], completed[1], completion);
                Require((bool)ReadRegionalCup(league, "MandatoryClubMailPending"),
                    "Inspecting ability changes must not acknowledge the completion letter.");
                Click("Close Club Training");
                PlayerPrefs.SetInt(languageKey, 0);
                (league, _) = Reload(league, completion);
                Show(league, completion);
                Click("Acknowledge Training Report");
                Require(CareerButton(home, "Acknowledge Training Report") == null,
                    "Acknowledging the training report must clear its action.");
                (league, _) = Reload(league, completion);
                Show(league, completion);
                Require(CareerButton(home, "Acknowledge Training Report") == null &&
                    !(bool)ReadRegionalCup(league, "MandatoryClubMailPending") &&
                    completed.All(member => Current(league, member.Id).Draft.Abilities.SequenceEqual(member.Draft.Abilities)),
                    "The acknowledged report and exact final growth must survive reload without a second settlement.");

                trainingNav.onClick.Invoke();
                Click("Compare Training Plans");
                Click("Training Ability Changes");
                CheckAnnualChanges(initial[0], completed[0], completion);
                Click("Return From Training Changes");
                Click("Recent Training Results");
                Click("Training Member 0");
                Click("Select Previous Training Plan");
                var target = completed[0];
                Require(Active(league, target.Id) == null && Current(league, target.Id).Experience == target.Experience &&
                    Current(league, target.Id).Draft.Endurance == target.Draft.Endurance &&
                    CareerButton(home, "Toggle Training Coach").GetComponentInChildren<Text>().text.Contains("自主训练"),
                    "Selecting the past plan must neither spend resources nor rehire the earlier coach.");
                Click("Start Player Training");
                Require((int)ReadRegionalCup(Active(league, target.Id), "PlanId") == plan.Id &&
                    Current(league, target.Id).Experience == target.Experience - plan.ExperienceCost &&
                    Current(league, target.Id).Draft.Endurance == target.Draft.Endurance - plan.EnduranceCost,
                    "Only the explicit start action charges for a new course.");
                Click("Recent Training Results");
                Require(!CareerButton(home, "Select Previous Training Plan").IsInteractable(),
                    "History cannot replace a running course.");
                Click("Return To Training Plans");
                Click("Stop Player Training");
                Click("Confirm Stop Training");
                Click("Close Club Training");
                (league, _) = Reload(league, completion);
                Require(Active(league, target.Id) == null &&
                    Current(league, target.Id).Experience == target.Experience - plan.ExperienceCost &&
                    Current(league, target.Id).Draft.Endurance == target.Draft.Endurance - plan.EnduranceCost &&
                    Current(league, target.Id).Draft.Abilities.SequenceEqual(target.Draft.Abilities) &&
                    RegionalCupItems(InvokeRegionalCup(ReadRegionalCup(league, "Training"), "RecentResults", target.Id, completion)).Length == 1,
                    "Stopping the repeat course persists without refunds, premature growth or a second result.");
                var oldCheckpoint = InvokeRegionalCup(league, "CaptureCheckpoint", completion);
                var entries = (Array)ReadRegionalCup(ReadRegionalCup(oldCheckpoint, "training"), "players");
                for (int i = 0; i < entries.Length; i++)
                {
                    var entry = entries.GetValue(i);
                    entry.GetType().GetField("benchmarks").SetValue(entry, null);
                    entries.SetValue(entry, i);
                }
                var priorSlot = JsonUtility.FromJson(JsonUtility.ToJson(oldCheckpoint), oldCheckpoint.GetType());
                var (priorLeague, priorDay) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(priorSlot, "Restore");
                var priorMember = Current(priorLeague, target.Id);
                var priorBaseline = InvokeRegionalCup(ReadRegionalCup(priorLeague, "Training"), "BenchmarkFor", priorMember, 2);
                Require((long)ReadRegionalCup(priorBaseline, "ticks") == priorDay.Ticks &&
                    ((float[])ReadRegionalCup(priorBaseline, "values")).SequenceEqual(priorMember.Draft.Abilities),
                    "A slot with training but no period history must start at restored values.");
                oldCheckpoint.GetType().GetField("training").SetValue(oldCheckpoint, null);
                var decoded = JsonUtility.FromJson(JsonUtility.ToJson(oldCheckpoint), oldCheckpoint.GetType());
                var (legacy, legacyDay) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(decoded, "Restore");
                Require(legacyDay == completion && initial.All(member => Active(legacy, member.Id) == null &&
                    Current(legacy, member.Id).Experience == member.Experience &&
                    Current(legacy, member.Id).Draft.Abilities.SequenceEqual(member.Draft.Abilities)),
                    "A checkpoint written before training must retain its original players without replaying their old match experience.");
                Debug.Log("Player training Play Mode passed: original entry, guided plans, actual match experience, continued growth, and mandatory report acknowledgement.");

                var (injuredLeague, injuryDay, _) = LegacyOpeningInjuryValidation.CreateHealthMailFixture();
                (injuredLeague, _) = Reload(injuredLeague, injuryDay);
                PlayerPrefs.SetInt(languageKey, 1);
                Show(injuredLeague, injuryDay);
                mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
                var category = (Dropdown)ReadRegionalCup(mailbox, "category");
                category.value = 3;
                Require(CareerButton(home, "Acknowledge Player Health Mail") is { } injuryConfirmation &&
                    injuryConfirmation.IsInteractable() && CareerButton(home, "View Health From Mail")
                        .GetComponentInChildren<Text>().text == "View condition",
                    "A player's match injury must open an actionable notice in the Player category after reload.");
                Click("View Health From Mail");
                Require(CareerButton(home, "Close Club Health") != null &&
                    home.GetComponentsInChildren<Text>().Any(label => label.name == "Health Recovery Days" && label.text.EndsWith("d", StringComparison.Ordinal)) &&
                    home.GetComponentsInChildren<Text>().Any(label => label.name == "Health Injury Name" &&
                        label.text.Length > 0 && label.text.All(c => c < '\u4e00')) &&
                    CareerButton(home, "Acknowledge Player Health Mail") == null,
                    "The injury notice must open the health table and show the player's estimated rest days.");
                Click("Close Club Health");
                PlayerPrefs.SetInt(languageKey, 0);
                advance.onClick.Invoke();
                Require((DateTime)ReadRegionalCup(home, "CurrentDate") == injuryDay &&
                    (bool)ReadRegionalCup(injuredLeague, "MandatoryClubMailPending"),
                    "Viewing a diagnosis must keep its required reply and hold the date.");
                category.value = 3;
                Require(CareerButton(home, "Acknowledge Player Health Mail") != null,
                    "The health notice must still be available after viewing the diagnosis.");
                Click("View Health From Mail");
                Require(home.GetComponentsInChildren<Text>().Any(label => label.name == "Health Recovery Days" &&
                    label.text.EndsWith("天", StringComparison.Ordinal)), "Reopening health must restore Chinese recovery days.");
                Click("Close Club Health");
                advance.onClick.Invoke();
                category.value = 3;
                for (int notice = 0; notice < 3 && (bool)ReadRegionalCup(injuredLeague, "MandatoryClubMailPending"); notice++)
                {
                    Click("Acknowledge Player Health Mail");
                    if ((bool)ReadRegionalCup(injuredLeague, "MandatoryClubMailPending"))
                    {
                        advance.onClick.Invoke();
                        category.value = 3;
                    }
                }
                (injuredLeague, _) = Reload(injuredLeague, injuryDay);
                Show(injuredLeague, injuryDay);
                Require(!(bool)ReadRegionalCup(injuredLeague, "MandatoryClubMailPending") &&
                    CareerButton(home, "Acknowledge Player Health Mail") == null,
                    "Acknowledged health mail must remain settled after reload.");
                Debug.Log("Player health Play Mode passed: Player category, injury status and recovery estimate, calendar hold, acknowledgement and reload.");
                ValidateFpsMapResearch(home);
            }
            finally
            {
                if (hadLanguage) PlayerPrefs.SetInt(languageKey, previousLanguage);
                else PlayerPrefs.DeleteKey(languageKey);
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static void ValidateFpsMapResearch(LegacyOpeningHomeView home)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var league = new LegacyOpeningLeague(config,
                new LegacyOpeningLeague.ClubIdentity("FPS Map Research Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang"), 1729, 1729);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            DateTime opening = league.OpeningDate;
            int member = PlayerMembers(league)[0].Id;
            int teammate = PlayerMembers(league)[1].Id;
            var settings = (LegacyOpeningSettings)ReadRegionalCup(league, "Settings");
            settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.PlayerFpsMapResearch, true);
            settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.PlayerFpsMapResearch, false);
            InvokeRegionalCup(home, "Show", league, opening);
            const string language = "ESC2027.Language";
            bool savedLanguage = PlayerPrefs.HasKey(language);
            int priorLanguage = PlayerPrefs.GetInt(language);
            try
            {
                PlayerPrefs.SetInt(language, 1);
                var trainingNav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(button => button.name == "training");
                ((Button)ReadRegionalCup(trainingNav, "button")).onClick.Invoke();
                Click("Compare Training Plans");
                Click("Training Ability Changes");
                var firstRow = home.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Training Ability Row 0");
                Require(firstRow.Find("name").GetComponent<Text>().text == "Aim" &&
                    firstRow.Find("Slider/add").GetComponent<Text>().text == 0f.ToString("0.00"),
                    "FPS must use its own ability names and start with no invented changes.");
                Click("Return From Training Changes");
                Click("Open FPS Map Research");
                Require(CareerButton(home, "Open FPS Map Application").GetComponentInChildren<Text>().text == "Map knowledge",
                    "The FPS overview must localize its map research entry.");
                Click("Compare FPS Projects");
                string Materials() => home.GetComponentsInChildren<Text>().Single(label => label.name == "FPS Research Materials").text;
                var center = CareerButton(home, "Close FPS Map Research").transform.parent;
                Require(center.name == "UICenter" && center.Find("Title/Text").GetComponent<Text>().text == "FPS research" &&
                    center.Find("Bg/Map Research Panel") != null &&
                    Materials().Contains("tier 1 × 15") && Materials().Contains("7 days") &&
                    CareerButton(home, "Start FPS Map Research").GetComponentInChildren<Text>().text == "Research",
                    "Opening the same panel in English must show the full map recipe and action.");
                Click("FPS Skill Research Tab");
                Require(Materials().Contains("M4 knowledge 0/2") && Materials().Contains("Peeking 0/4") &&
                    !CareerButton(home, "Start FPS Skill Research").interactable,
                    "The translated recipe must show both missing materials without enabling research.");
                Click("Close FPS Map Research");
                PlayerPrefs.SetInt(language, 0);
                OpenResearch();
                Require(Materials().Contains("消耗 15 份") &&
                    CareerButton(home, "Start FPS Map Research").GetComponentInChildren<Text>().text == "开始研发",
                    "Reopening the same research panel must restore Chinese captions and prices.");
                Click("Close FPS Map Research");
            }
            finally
            {
                if (savedLanguage)
                    PlayerPrefs.SetInt(language, priorLanguage);
                else
                    PlayerPrefs.DeleteKey(language);
            }
            OpenResearch();
            Require(!CareerButton(home, "Start FPS Map Research").interactable,
                "An old or fresh save must display the FPS research entry with no starting materials.");
            Click("Close FPS Map Research");

            var checkpoint = InvokeRegionalCup(league, "CaptureCheckpoint", opening);
            var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date, _ => false);
            Require(league.TryRecordFpsMatch(fixture, 1729, 16, 10, 4) &&
                Count(league, member, 4, 1) == 0 && Count(league, teammate, 4, 1) == 0,
                "The shipped game's disabled match knowledge output must never grant the debug materials.");

            var saveField = checkpoint.GetType().GetField("fpsResearch");
            var savedResearch = Activator.CreateInstance(saveField.FieldType, nonPublic: true);
            var stockField = saveField.FieldType.GetField("knowledge");
            var rowType = stockField.FieldType.GetElementType();
            var stock = Array.CreateInstance(rowType, 3);
            stock.SetValue(Material(member, 4, 30), 0);
            stock.SetValue(Material(member, 3, 1), 1);
            stock.SetValue(Material(teammate, 4, 14), 2);
            stockField.SetValue(savedResearch, stock);
            var techniqueField = saveField.FieldType.GetField("techniqueKnowledge");
            var techniqueType = techniqueField.FieldType.GetElementType();
            var techniques = Array.CreateInstance(techniqueType, 2);
            techniques.SetValue(Technique(4, 2), 0);
            techniques.SetValue(Technique(8, 4), 1);
            techniqueField.SetValue(savedResearch, techniques);
            saveField.SetValue(checkpoint, savedResearch);
            var decoded = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
            (league, _) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(decoded, "Restore");
            InvokeRegionalCup(home, "Show", league, opening);
            OpenResearch();
            Click("FPS Research Map 4");
            Click("Start FPS Map Research");
            Require(Count(league, member, 4, 1) == 15 && Count(league, member, 3, 1) == 1 &&
                !CareerButton(home, "Start FPS Map Research").interactable,
                "Starting research must spend fifteen materials on the selected map and block another active project for that member.");
            Click("FPS Research Member 1");
            Require(!CareerButton(home, "Start FPS Map Research").interactable && Count(league, teammate, 4, 1) == 14,
                "Selecting another member must use only their own materials.");
            Click("Close FPS Map Research");

            DateTime beforeDue = opening.AddDays(6);
            for (var day = opening.AddDays(1); day <= beforeDue; day = day.AddDays(1))
                InvokeRegionalCup(league, "AdvanceManagementDay", day);
            (league, _) = Reload(league, beforeDue);
            Require(Count(league, member, 4, 1) == 15 && Count(league, member, 4, 2) == 0 &&
                InvokeRegionalCup(ReadRegionalCup(league, "FpsResearch"), "Active", member) != null,
                "An in-progress project and its paid materials must survive loading before the seventh day.");
            DateTime due = opening.AddDays(7);
            InvokeRegionalCup(league, "AdvanceManagementDay", due);
            (league, _) = Reload(league, due);
            Require((bool)ReadRegionalCup(ReadRegionalCup(league, "FpsResearch"), "HasPending"),
                "The completed result must be pending after loading on the seventh day.");
            var packed = InvokeRegionalCup(league, "CaptureCheckpoint", due);
            var packedStock = Array.CreateInstance(rowType, 3);
            packedStock.SetValue(Material(member, 4, 44), 0);
            packedStock.SetValue(Material(member, 3, 1), 1);
            packedStock.SetValue(Material(teammate, 4, 14), 2);
            stockField.SetValue(saveField.GetValue(packed), packedStock);
            var (packedLeague, _) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(
                JsonUtility.FromJson(JsonUtility.ToJson(packed), packed.GetType()), "Restore");
            InvokeRegionalCup(home, "Show", packedLeague, due);
            InvokeRegionalCup(home, "OpenEmail");
            var packedMail = home.GetComponentInChildren<LegacyOpeningMailbox>();
            ((Dropdown)ReadRegionalCup(packedMail, "category")).value = 3;
            packedMail.GetComponentsInChildren<Button>().Single(button => button.name == "emailItem" &&
                button.transform.Find("title").GetComponent<Text>().text == "地图理解研发完成").onClick.Invoke();
            Click("View FPS Research From Mail");
            Click("Inspect FPS Project 1");
            Require(CareerButton(home, "Claim FPS Map Research").GetComponentInChildren<Text>().text == "腾出容量",
                "A full map inventory must lead to an actionable replacement.");
            Click("Discard FPS Map Research");
            Click("Cancel FPS Research Action");
            Click("Claim FPS Map Research");
            Click("FPS Replacement Row 0");
            Click("Apply FPS Replacement");
            Click("Cancel FPS Research Action");
            Click("Close FPS Replacement");
            Require(Count(packedLeague, member, 3, 1) == 1 && Count(packedLeague, member, 4, 1) == 44 &&
                Count(packedLeague, member, 4, 2) == 0, "Cancelling either dialog must preserve the materials and reward.");
            Click("Claim FPS Map Research");
            var single = home.GetComponentsInChildren<Button>().Single(button => button.name.StartsWith("FPS Replacement Row ") &&
                button.GetComponentInChildren<Text>().text.EndsWith("× 1"));
            Click(single.name);
            Click("Apply FPS Replacement");
            Click("Confirm FPS Research Action");
            (packedLeague, _) = Reload(packedLeague, due);
            Require(Count(packedLeague, member, 3, 1) == 0 && Count(packedLeague, member, 4, 1) == 44 &&
                Count(packedLeague, member, 4, 2) == 1 && Count(packedLeague, teammate, 4, 1) == 14 &&
                !(bool)InvokeRegionalCup(ReadRegionalCup(packedLeague, "FpsResearch"), "TryClaim", 1),
                "A replacement must only spend the chosen map and credit the correct player once after reload.");
            Click("Close FPS Map Research");
            Click("Close Mailbox");
            var (discardLeague, _) = Reload(league, due);
            InvokeRegionalCup(home, "Show", discardLeague, due);
            OpenResearch();
            Click("Discard FPS Map Research");
            Click("Confirm FPS Research Action");
            Click("Close FPS Map Research");
            (discardLeague, _) = Reload(discardLeague, due);
            var discardedModel = ReadRegionalCup(discardLeague, "FpsResearch");
            Require(Count(discardLeague, member, 4, 2) == 0 && Count(discardLeague, member, 4, 1) == 15 &&
                !(bool)ReadRegionalCup(discardedModel, "HasPending") && !(bool)InvokeRegionalCup(discardedModel, "TryClaim", 1),
                "Confirmed discard must clear the pending result without granting it or refunding materials.");
            InvokeRegionalCup(home, "Show", league, due);
            InvokeRegionalCup(home, "OpenEmail");
            var mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
            ((Dropdown)ReadRegionalCup(mailbox, "category")).value = 3;
            var mail = mailbox.GetComponentsInChildren<Button>().Single(button =>
                button.name == "emailItem" && button.transform.Find("title").GetComponent<Text>().text == "地图理解研发完成");
            mail.onClick.Invoke();
            Click("Acknowledge Social Mail");
            (league, _) = Reload(league, due);
            var model = ReadRegionalCup(league, "FpsResearch");
            Require(Count(league, member, 4, 2) == 1 && Count(league, member, 4, 1) == 15 &&
                !(bool)InvokeRegionalCup(model, "TryClaim", 1) && !(bool)ReadRegionalCup(model, "HasPending"),
                "The mail must credit the upgraded material once, including across a second reload.");
            Debug.Log("FPS map research Play Mode passed: original costs, normal training entry, seventh-day completion, mail claim and reload.");

            InvokeRegionalCup(home, "Show", league, due);
            OpenResearch();
            Click("FPS Skill Research Tab");
            Click("FPS Research Map 4");
            Click("Next FPS Skill");
            Click("Next FPS Skill");
            Require(home.GetComponentsInChildren<Text>().Single(text => text.name == "FPS Selected Skill").text.Contains("AWP"),
                "The released AWP-named technique must be selectable.");
            Click("Start FPS Skill Research");
            Require(Count(league, member, 4, 2) == 0 &&
                (int)InvokeRegionalCup(model, "TechniqueCount", member, 4) == 0 &&
                (int)InvokeRegionalCup(model, "TechniqueCount", member, 8) == 0 &&
                !CareerButton(home, "Start FPS Skill Research").interactable,
                "The two-star release workflow must spend one same-map item, two M4 materials and four Peek materials once.");
            var project = InvokeRegionalCup(model, "Active", member);
            var skillDue = (DateTime)ReadRegionalCup(project, "DueOn");
            Require((skillDue - due).Days is 4 or 6, "Two-star research must use the original coach-adjusted time.");
            (league, _) = Reload(league, due);
            for (var day = due.AddDays(1); day <= skillDue; day = day.AddDays(1))
                InvokeRegionalCup(league, "AdvanceManagementDay", day);
            (league, _) = Reload(league, skillDue);
            var fullCheckpoint = InvokeRegionalCup(league, "CaptureCheckpoint", skillDue);
            var fullResearch = saveField.GetValue(fullCheckpoint);
            var learnedField = saveField.FieldType.GetField("learnedSkills");
            var learnedType = learnedField.FieldType.GetElementType();
            int capacity = (int)InvokeRegionalCup(ReadRegionalCup(league, "FpsResearch"), "SkillCapacity", member);
            var fullSkills = Array.CreateInstance(learnedType, capacity / 2);
            for (int index = 0; index < fullSkills.Length; index++)
            {
                var skill = Activator.CreateInstance(learnedType);
                learnedType.GetField("memberId").SetValue(skill, member);
                learnedType.GetField("skillId").SetValue(skill, index == 0 && capacity % 2 != 0 ? 2 : 1);
                learnedType.GetField("mapId").SetValue(skill, 4);
                fullSkills.SetValue(skill, index);
            }
            learnedField.SetValue(fullResearch, fullSkills);
            var fullDecoded = JsonUtility.FromJson(JsonUtility.ToJson(fullCheckpoint), fullCheckpoint.GetType());
            var (fullLeague, _) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(fullDecoded, "Restore");
            var fullModel = ReadRegionalCup(fullLeague, "FpsResearch");
            Require(!(bool)InvokeRegionalCup(fullModel, "TryClaim", 2), "A result must stay ready if it exceeds technique capacity.");
            var (replacementLeague, _) = Reload(fullLeague, skillDue);
            try
            {
                PlayerPrefs.SetInt(language, 1);
                InvokeRegionalCup(home, "Show", replacementLeague, skillDue);
                OpenResearch();
                Click("FPS Skill Research Tab");
                Require(CareerButton(home, "Claim FPS Skill Research").GetComponentInChildren<Text>().text == "Free up space",
                    "Full skill inventory must offer replacement in English.");
                Click("Claim FPS Skill Research");
                Click("FPS Replacement Row 1");
                Require(!CareerButton(home, "Apply FPS Replacement").interactable,
                    "Freeing two points cannot pay for a three-point reward.");
                Click("Next Replacement Page");
                Click("FPS Replacement Row 0");
                Click("Previous Replacement Page");
                Require(CareerButton(home, "FPS Replacement Row 1").GetComponentInChildren<Text>().text.StartsWith("Forget × 1") &&
                    home.GetComponentsInChildren<Text>().Single(t => t.name == "Capacity Preview").text.Contains(
                        $"{capacity} + 3 − 4 = {capacity - 1} / {capacity}"), "The selection must persist between pages.");
                Click("Apply FPS Replacement");
                Click("Cancel FPS Research Action");
                Require((int)InvokeRegionalCup(ReadRegionalCup(replacementLeague, "FpsResearch"), "UsedSkillCapacity", member) == capacity,
                    "Cancelling the confirmation must retain all learned skills.");
                Click("Apply FPS Replacement");
                Click("Confirm FPS Research Action");
                Require(home.GetComponentsInChildren<Text>().Single(t => t.name == "FPS Research Progress").text.EndsWith("Claimed"),
                    "The player must see the claim receipt.");
                Click("Close FPS Map Research");
                (replacementLeague, _) = Reload(replacementLeague, skillDue);
                var after = ReadRegionalCup(replacementLeague, "FpsResearch");
                var starter = (ESportsClub.Simulation.LegacyFpsStarter)InvokeRegionalCup(replacementLeague,
                    "CreateFpsStarter", Current(replacementLeague, member), 0);
                Require((int)InvokeRegionalCup(after, "UsedSkillCapacity", member) == capacity - 1 &&
                    !(bool)InvokeRegionalCup(after, "TryClaim", 2) && !(bool)ReadRegionalCup(after, "HasPending") &&
                    starter.SkillIds.Count == fullSkills.Length - 1 && starter.SkillIds.Last() == 12 &&
                    Mathf.Abs(starter.Ak47CriticalBonus - ((fullSkills.Length - 2) * .1f + (capacity % 2) * .05f + .15f)) < .0001f,
                    "The next lineup must use the replacement skills and their exact AK47 bonus after reload.");
            }
            finally
            {
                if (savedLanguage)
                    PlayerPrefs.SetInt(language, priorLanguage);
                else
                    PlayerPrefs.DeleteKey(language);
            }
            while ((int)InvokeRegionalCup(fullModel, "UsedSkillCapacity", member) + 3 > capacity)
                Require((bool)InvokeRegionalCup(fullModel, "TryForgetSkill", member, 0), "Forgetting must release used technique capacity.");
            Require((bool)InvokeRegionalCup(fullModel, "TryClaim", 2), "The saved result must be claimable after sufficient capacity is freed.");
            InvokeRegionalCup(home, "Show", league, skillDue);
            InvokeRegionalCup(home, "OpenEmail");
            mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
            ((Dropdown)ReadRegionalCup(mailbox, "category")).value = 3;
            mailbox.GetComponentsInChildren<Button>().Single(button =>
                button.name == "emailItem" && button.transform.Find("title").GetComponent<Text>().text == "FPS 技巧研发完成").onClick.Invoke();
            Click("Acknowledge Social Mail");
            (league, _) = Reload(league, skillDue);
            model = ReadRegionalCup(league, "FpsResearch");
            Require((int)InvokeRegionalCup(model, "UsedSkillCapacity", member) == 3 &&
                !(bool)InvokeRegionalCup(model, "TryClaim", 2) &&
                ((ESportsClub.Simulation.LegacyFpsStarter)InvokeRegionalCup(league, "CreateFpsStarter", Current(league, member), 0))
                    .Ak47CriticalBonus == .15f,
                "The claimed technique must retain three capacity points and supply the released AK47 bonus to future lineups.");
            InvokeRegionalCup(home, "Show", league, skillDue);
            OpenResearch();
            Click("FPS Skill Research Tab");
            Click("Forget FPS Map Knowledge");
            Click("Forget FPS Map Knowledge");
            (league, _) = Reload(league, skillDue);
            Require((int)InvokeRegionalCup(ReadRegionalCup(league, "FpsResearch"), "UsedSkillCapacity", member) == 0,
                "Forgetting the learned technique must free the capacity after saving and loading.");
            Debug.Log("FPS skill research Play Mode passed: released material counts, coach duration, mail claim, AK47 lineup bonus, capacity and forgetting.");

            object Technique(int id, int count)
            {
                var row = Activator.CreateInstance(techniqueType);
                techniqueType.GetField("memberId").SetValue(row, member);
                techniqueType.GetField("knowledgeId").SetValue(row, id);
                techniqueType.GetField("count").SetValue(row, count);
                return row;
            }

            object Material(int id, int map, int count)
            {
                var row = Activator.CreateInstance(rowType);
                rowType.GetField("memberId").SetValue(row, id);
                rowType.GetField("mapId").SetValue(row, map);
                rowType.GetField("level").SetValue(row, 1);
                rowType.GetField("count").SetValue(row, count);
                return row;
            }

            void OpenResearch()
            {
                var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(button => button.name == "training");
                ((Button)ReadRegionalCup(nav, "button")).onClick.Invoke();
                Click("Open FPS Map Research");
                Click("Compare FPS Projects");
            }

            void Click(string name)
            {
                var button = CareerButton(home, name);
                Require(button != null && button.IsInteractable(), $"The FPS map research button {name} must be available.");
                button.onClick.Invoke();
            }

            static int Count(LegacyOpeningLeague state, int id, int map, int stars) =>
                (int)InvokeRegionalCup(ReadRegionalCup(state, "FpsResearch"), "Count", id, map, stars);
        }

        private static Member[] PlayerMembers(LegacyOpeningLeague league) =>
            league.Teams.Single(team => team.ClubId == int.MaxValue).Members.ToArray();

        private static Member Current(LegacyOpeningLeague league, int id) =>
            PlayerMembers(league).Single(member => member.Id == id);

        private static object Active(LegacyOpeningLeague league, int id) =>
            InvokeRegionalCup(ReadRegionalCup(league, "Training"), "GetActive", id);
    }
}
