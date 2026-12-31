using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerTrainingView
    {
        private readonly LegacyPlayerCareer.TrainingDefinition rules = LegacyPlayerCareer.Training;
        private readonly RectTransform plan, result, research;
        private readonly LegacyPlayerCareerTrainingHeroes heroes;
        private readonly Text stamina, researchLine, practice, researchStep, resultMoney, resultDate;
        private readonly Button selectPlan, confirmResult;
        private readonly Text researchHeading, advanceCaption, leaveCaption, resultCosts;
        private readonly Transform resultRows, resultTemplate;
        private readonly List<GameObject> shownRows = new();
        private readonly RectTransform planList;
        private readonly ScrollRect planScroll;
        private readonly Dropdown planSort;
        private readonly List<Button> planCards = new();
        private IReadOnlyList<LegacyPlayerCareer.TrainingPlan> displayedPlans;
        private LegacyPlayerCareer.TrainingPlan selectedPlan;
        private DateTime planDate;
        private int planShownFrame;
        private LegacyPlayerCareer career;

        internal LegacyPlayerCareerTrainingView(Transform parent, Font font, Action<Func<bool>> act, Action close)
        {
            plan = Load("plan", parent);
            planScroll = plan.Find("Left/Scroll View").GetComponent<ScrollRect>();
            // The plan prefab defaults to one unit per notch, versus 50 on the hero grid.
            planScroll.scrollSensitivity = 50;
            planScroll.movementType = ScrollRect.MovementType.Clamped;
            planList = planScroll.content;
            planSort = plan.Find("Left/Sort").GetComponent<Dropdown>();
            planSort.onValueChanged.AddListener(_ => BindPlans(false));
            foreach (var label in plan.GetComponentsInChildren<Text>(true))
                LegacyPlayerCareerHeroCatalogView.Fit(label);
            var card = (RectTransform)planList.Find("Item");
            planCards.Add(BindPlanCard(card));
            stamina = TextAt(plan, "Left/StaminaText/StaminaCurrent");
            selectPlan = plan.Find("Buttons/BtnConfirm").GetComponent<Button>();
            selectPlan.gameObject.name = "Confirm Player Career Training Plan";
            selectPlan.onClick.AddListener(() => act(() => career.ChooseTrainingPlan(selectedPlan.id)));
            var leavePlan = plan.Find("Buttons/BtnBack").GetComponent<Button>();
            leavePlan.gameObject.SetActive(true);
            leavePlan.gameObject.name = "Leave Player Career Training Plan";
            leavePlan.onClick.AddListener(() => close());
            leaveCaption = leavePlan.GetComponentInChildren<Text>(true);

            heroes = new LegacyPlayerCareerTrainingHeroes(parent, font, act);

            result = Load("result", parent);
            resultRows = result.Find("Content/Viewport/Content");
            resultRows.Find("Money").gameObject.SetActive(false);
            resultTemplate = resultRows.Find("Player");
            resultTemplate.gameObject.SetActive(false);
            var bar = Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Practice/receipt_bottom"), result, false).transform;
            bar.SetAsLastSibling();
            resultMoney = TextAt(bar, "Content/Money");
            resultDate = TextAt(bar, "Content/Date");
            resultCosts = Label("Career Training Costs Paid", bar.Find("Content"), font, "", 24,
                new Vector2(.26f, .04f), new Vector2(.85f, .96f));
            confirmResult = bar.GetComponentInChildren<Button>(true);
            LegacyPlayerCareerHeroCatalogView.Fit(confirmResult.GetComponentInChildren<Text>(true));
            LegacyPlayerCareerHeroCatalogView.Fit(resultDate);
            confirmResult.gameObject.SetActive(true);
            confirmResult.name = "Confirm Player Career Training Result";
            confirmResult.onClick.AddListener(() => act(() => career.SettleTraining()));

            research = Rect("Player Career Research Tutorial", parent, Vector2.zero, Vector2.one);
            AddSurface(research);
            researchHeading = Label("Player Career Research Heading", research, font, "", 37, new Vector2(.10f, .79f), new Vector2(.90f, .91f),
                TextAnchor.MiddleLeft);
            practice = Label("Player Career Research Preview", research, font, "", 25,
                new Vector2(.10f, .44f), new Vector2(.90f, .73f), TextAnchor.UpperLeft);
            researchLine = Label("Player Career Research Line", research, font, "", 27,
                new Vector2(.10f, .23f), new Vector2(.90f, .41f), TextAnchor.MiddleLeft);
            researchStep = Label("Player Career Research Step", research, font, "", 21,
                new Vector2(.10f, .097f), new Vector2(.30f, .16f), TextAnchor.MiddleLeft);
            advanceCaption = AddButton("Advance Player Career Research Tutorial", research, font, "继续", new Vector2(.72f, .09f), new Vector2(.90f, .17f),
                () => act(() => career.AdvanceResearchTutorial())).GetComponentInChildren<Text>(true);
            Hide();
        }

        internal void Hide()
        {
            plan.gameObject.SetActive(false);
            heroes.Hide();
            result.gameObject.SetActive(false);
            research.gameObject.SetActive(false);
        }

        internal void Show(LegacyPlayerCareer state)
        {
            bool sameMorning = career == state && planDate == state.Date;
            career = state;
            Hide();
            switch (state.Node.action)
            {
                case "TrainingPlan":
                    planShownFrame = Time.frameCount;
                    plan.gameObject.SetActive(true);
                    planDate = state.Date;
                    int direction = sameMorning ? planSort.value : 0;
                    planSort.ClearOptions();
                    planSort.AddOptions(new List<string>
                    {
                        Localize("等级降序", "Level (high to low)"), Localize("等级升序", "Level (low to high)")
                    });
                    planSort.SetValueWithoutNotify(direction);
                    BindPlanLabels();
                    selectPlan.GetComponentInChildren<Text>(true).text = Localize("选择英雄", "Select hero");
                    leaveCaption.text = Localize("主菜单", "Main menu");
                    stamina.text = $"{state.Stamina}/";
                    TextAt(plan, "Left/StressText/StressCurrent").text = $"{state.Stress:0.#}/";
                    TextAt(plan, "Left/StressText/StressCurrent/StressLimit").text = $"{state.StressLimit:0.#}";
                    BindPlans(sameMorning);
                    break;
                case "TrainingHero":
                    // A resumed hero selection can return to its saved plan without paying for it.
                    if (!sameMorning)
                        planSort.SetValueWithoutNotify(0);
                    planDate = state.Date;
                    selectedPlan = state.ActiveCareerTrainingPlan;
                    heroes.Show(state);
                    break;
                case "TrainingResult":
                    result.gameObject.SetActive(true);
                    TextAt(result, "Bg/Title").text = Localize("训练结算", "Training results");
                    confirmResult.GetComponentInChildren<Text>(true).text = Localize("领取奖励", "Claim rewards");
                    resultCosts.text = PaidCosts();
                    resultMoney.text = state.Money.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
                    resultDate.text = LegacyTitleGameSettings.FormatDate(state.Date) +
                        (LegacyPlayerCareer.IsThirdDay(state.Node.id) ? Localize("    白天", "    Daytime") : Localize("    中午", "    Noon"));
                    BindResult();
                    break;
                case "ResearchTutorial":
                    research.gameObject.SetActive(true);
                    BindResearch();
                    break;
            }
        }

        private Button BindPlanCard(RectTransform card)
        {
            var button = card.GetComponent<Button>() ?? card.gameObject.AddComponent<Button>();
            button.targetGraphic = card.GetComponent<Image>() ?? card.Find("Bg")?.GetComponent<Image>() ??
                card.Find("Icon").GetComponent<Image>();
            button.targetGraphic.raycastTarget = true;
            button.onClick.AddListener(() =>
            {
                int index = planCards.IndexOf(button);
                if (index >= 0 && index < displayedPlans.Count)
                {
                    SelectPlan(displayedPlans[index], index);
                    if (selectPlan.IsInteractable())
                        selectPlan.Select();
                }
            });
            return button;
        }

        private void BindPlans(bool restoreSelection)
        {
            // AvailableCareerTrainingPlans already orders by level, then ID, both descending.
            var options = career.AvailableCareerTrainingPlans;
            if (planSort.value == 1)
                options = options.Reverse().ToArray();
            displayedPlans = options;
            while (planCards.Count < options.Count)
            {
                var copy = Object.Instantiate((RectTransform)planCards[0].transform, planList, false);
                var button = copy.GetComponent<Button>();
                button.onClick.RemoveAllListeners();
                planCards.Add(BindPlanCard(copy));
            }
            int selected = 0;
            for (int index = 0; index < planCards.Count; index++)
            {
                var card = planCards[index];
                card.gameObject.SetActive(index < options.Count);
                if (index >= options.Count)
                    continue;
                var option = options[index];
                if (restoreSelection && option.id == selectedPlan?.id)
                    selected = index;
                card.name = $"Select Player Career Training Plan {option.id}";
                card.transform.Find("Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(option.icon);
                TextAt(card.transform, "Name").text = option.DisplayName;
                TextAt(card.transform, "Level").text = $"Lv. {option.level}";
            }
            SelectPlan(options[selected], selected);
            LayoutRebuilder.ForceRebuildLayoutImmediate(planList);
            planScroll.StopMovement();
            planScroll.verticalNormalizedPosition = options.Count <= 1 ? 1f : 1f - (float)selected / (options.Count - 1);
        }

        private void SelectPlan(LegacyPlayerCareer.TrainingPlan choice, int index)
        {
            selectedPlan = choice;
            for (int i = 0; i < planCards.Count; i++)
                planCards[i].transform.Find("Selected").gameObject.SetActive(i == index);
            selectPlan.interactable = career.CanPayTraining(choice);
            var info = plan.Find("Right/Detail");
            TextAt(info, "Exp/Value").text = $"+ {choice.exp}";
            TextAt(info, "Hero/Value").text = choice.heroCount.ToString();
            TextAt(info, "Understand/Value").text = $"+ {choice.understand}";
            string heroClass = career.TrainingPlanClass(choice);
            TextAt(info, "Understand/Info").text = heroClass.Length == 0 ? Localize("专用英雄理解", "Hero knowledge") :
                Localize($"{heroClass}英雄理解", $"Hero knowledge ({heroClass})");
            TextAt(info, "Stamina/Value").text = $"- {choice.stamina}";
            info.Find("Stamina/Warning").gameObject.SetActive(career.Stamina < choice.stamina);
            info.Find("Stress").gameObject.SetActive(choice.stress != 0);
            info.Find("Stress/Warning").gameObject.SetActive(!career.CanPayTrainingStress(choice));
            if (choice.stress != 0)
            {
                TextAt(info, "Stress/Info").text = Localize("压力", "Stress");
                TextAt(info, "Stress/Value").text = $"+ {choice.stress}";
            }
            info.Find("Fans").gameObject.SetActive(choice.fans > 0);
            if (choice.fans > 0)
                TextAt(info, "Fans/Info").text = Localize($"粉丝（现有 {career.CareerFans}）", $"Fans ({career.CareerFans} available)");
            TextAt(info, "Fans/Value").text = $"- {choice.fans}";
            info.Find("Fans/Warning").gameObject.SetActive(!career.CanPayTrainingFans(choice));
            info.Find("Character").gameObject.SetActive(choice.roleCharacterAbility > 0);
            if (choice.roleCharacterAbility > 0)
            {
                var trait = career.StatusTrait(choice.roleCharacter);
                TextAt(info, "Character/Info").text = Localize($"{trait.Name}（本级可用 {trait.Available}）",
                    $"{trait.Name} ({trait.Available} available at this level)");
                TextAt(info, "Character/Value").text = $"- {choice.roleCharacterAbility}";
            }
            info.Find("Character/Warning").gameObject.SetActive(!career.CanPayTrainingTrait(choice));
        }

        private void BindPlanLabels()
        {
            TextAt(plan, "Bg (1)/Title").text = Localize("训练计划选择", "Select a training plan");
            TextAt(plan, "Left/StaminaText").text = Localize("当前行动力 / 上限", "Stamina / Max");
            TextAt(plan, "Left/StressText").text = Localize("当前压力 / 上限", "Stress / Max");
            TextAt(plan, "Left/StaminaText/StaminaCurrent/StaminaLimit").text = LegacyPlayerCareer.Original.startingStamina.ToString();
            TextAt(plan, "Left/StressText/StressCurrent").text = "0/";
            var info = plan.Find("Right/Detail");
            TextAt(info, "Hero/Info").text = Localize("最多训练英雄数量", "Hero limit");
            TextAt(info, "Stamina/Info").text = Localize("行动力", "Stamina");
            info.Find("Stress/Warning").GetComponentInChildren<Text>(true).text =
                Localize("训练后压力须低于上限", "Stress must stay below the limit");
            info.Find("Stamina/Warning").GetComponentInChildren<Text>(true).text =
                Localize("当前行动力不足，无法选择", "Not enough stamina");
            info.Find("Fans/Warning").GetComponentInChildren<Text>(true).text =
                Localize("当前粉丝数不足，无法选择", "Not enough fans");
            info.Find("Character/Warning").GetComponentInChildren<Text>(true).text =
                Localize("当前品格点数不足，无法选择", "Not enough trait points");
            TextAt(info, "Exp/Info").text = Localize("选手经验", "Player XP");
            info.Find("Fans").gameObject.SetActive(false);
            info.Find("Character").gameObject.SetActive(false);
            info.Find("Stress").gameObject.SetActive(false);
        }

        internal bool TryConfirm()
        {
            if (plan.gameObject.activeInHierarchy && (LegacyPlayerCareerTrainingHeroes.UsingDropdown(planSort) ||
                Input.GetKeyDown(KeyCode.Return) && (Time.frameCount == planShownFrame ||
                    LegacyPlayerCareerTrainingHeroes.HasButtonFocus(plan))))
                return true;
            if (heroes.TryConfirm())
                return true;
            var open = result.gameObject.activeInHierarchy ? confirmResult : plan.gameObject.activeInHierarchy ? selectPlan : null;
            if (open == null || !open.IsInteractable())
                return false;
            open.onClick.Invoke();
            return true;
        }

        internal bool TryBack()
        {
            if (plan.gameObject.activeInHierarchy && planSort.transform.Find("Dropdown List") != null)
            {
                planSort.Hide();
                return true;
            }
            if (result.gameObject.activeInHierarchy)
            {
                confirmResult.onClick.Invoke();
                return true;
            }
            if (!heroes.IsOpen)
                return false;
            heroes.Back();
            return true;
        }

        internal void UpdateShortcuts() => heroes.UpdateShortcuts();

        internal bool TryShowClaimError()
        {
            if (!result.gameObject.activeInHierarchy)
                return false;
            resultCosts.text = PaidCosts() + Localize("\n奖励未保存，请重新领取。", "\nRewards not saved. Try claiming again.");
            return true;
        }

        private string PaidCosts()
        {
            // The result checkpoint already includes the charge. Only the rewards are still pending.
            var paid = career.ActiveCareerTrainingPlan;
            string costs = Localize($"行动力 -{paid.stamina}（剩余 {career.Stamina}）",
                $"Stamina -{paid.stamina} ({career.Stamina} left)");
            if (paid.fans > 0)
                costs += Localize($"  ·  粉丝 -{paid.fans}（剩余 {career.CareerFans}）",
                    $"  ·  Fans -{paid.fans} ({career.CareerFans} left)");
            if (paid.stress != 0)
                costs += Localize($"  ·  压力 +{paid.stress}", $"  ·  Stress +{paid.stress}");
            if (paid.roleCharacterAbility > 0)
            {
                var trait = career.StatusTrait(paid.roleCharacter);
                costs += Localize($"  ·  {trait.Name} -{paid.roleCharacterAbility}（本级剩余 {trait.Available}）",
                    $"  ·  {trait.Name} -{paid.roleCharacterAbility} ({trait.Available} left at this level)");
            }
            return paid.DisplayName + "\n" + costs;
        }

        private void BindResult()
        {
            foreach (var item in shownRows)
            {
                item.SetActive(false);
                Object.Destroy(item);
            }
            shownRows.Clear();
            foreach (int member in career.TeamMembers())
            {
                var row = Object.Instantiate(resultTemplate, resultRows, false);
                row.name = $"Player Career Training Receipt {member}";
                row.gameObject.SetActive(true);
                shownRows.Add(row.gameObject);
                var panel = row.Find("Content");
                var player = career.PracticeMember(member);
                panel.Find("Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(player.portrait);
                LegacyPlayerCareerExperienceBar.Show(panel, career, member, career.AprilTrainingReward(member), shownRows.Count - 1);
                panel.Find("Hero").gameObject.SetActive(member == 0);
                panel.Find("Hero/Common").gameObject.SetActive(false);
                panel.Find("Hero/Hero").gameObject.SetActive(false);
                if (member != 0)
                    continue;
                var specific = panel.Find("Hero/Specific");
                specific.gameObject.SetActive(true);
                TextAt(specific, "Text").text = Localize("英雄理解", "Hero knowledge");
                TextAt(specific, "Understand").text = $"+ {career.ActiveCareerTrainingPlan.understand}";
                var trained = career.TrainedHero;
                TextAt(specific, "Hero/Name").text = trained.DisplayName;
                specific.Find("Hero/Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(trained.portrait);
                LegacyPlayerCareerSettlementView.ShowRewardHero(specific, career, trained.id);
                specific.Find("Hero/UnderstandCount").gameObject.SetActive(false);
                specific.Find("Hero/Bg/Image").gameObject.SetActive(false);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)resultRows);
        }

        // Keep the original step indices so a language change can resume any saved lesson.
        private static readonly string[] ResearchEnglish =
        {
            "Today we'll learn how to develop hero skills.",
            "Mastering hero skills is one of the things that sets a pro apart.",
            "In the training room at night, select my portrait.",
            "Choose Develop hero skills.",
            "Let's use this hero to see how much hero knowledge you need.",
            "Skills come in tiers. Higher tiers give you stronger abilities.",
            "They also cost more hero knowledge to develop.",
            "You can unlock advanced skills by challenging other teams and through other activities.",
            "For now, select the first tier.",
            "The main skill types are burst, melee, ranged and support.",
            "Each type can counter other types.",
            "A hero can develop only the types they support.",
            "The hero's attack type determines whether a skill deals physical or magic damage.",
            "Select the first skill type.",
            "You can add a special effect to each hero skill.",
            "You'll earn these effects through other activities.",
            "Let's choose this effect.",
            "You can now preview the finished skill.",
            "Select Confirm to develop the skill.",
            "That's it! Try different combinations as you grow as a player."
        };

        private void BindResearch()
        {
            researchHeading.text = Localize("开发英雄技巧", "Develop hero skills");
            advanceCaption.text = Localize("继续", "Continue");
            int step = career.ResearchStep;
            var example = rules.heroes[0];
            int actual = career.HeroUnderstanding(example.id);
            practice.text = step >= 4 ? Localize($"演示英雄　{example.name}\n现有英雄理解　{actual}\n演示理解　{actual + rules.tutorialUnderstanding}",
                $"Example hero  {example.DisplayName}\nCurrent knowledge  {actual}\nDemo knowledge  {actual + rules.tutorialUnderstanding}") : "";
            if (step >= 5)
                practice.text += Localize("\n各等级所需理解　", "\nKnowledge per tier  ") + string.Join(" / ", rules.skillCosts);
            researchLine.text = English && step < ResearchEnglish.Length ? ResearchEnglish[step] : rules.tutorial[step];
            researchStep.text = $"{step + 1} / {rules.tutorial.Length}";
        }

        private static void AddSurface(RectTransform panel) =>
            panel.gameObject.AddComponent<Image>().color = new Color(.07f, .13f, .20f);

        private static Text TextAt(Transform parent, string path) => parent.Find(path).GetComponent<Text>();

        private static RectTransform Load(string name, Transform parent) =>
            (RectTransform)Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Training/" + name), parent, false).transform;
    }
}
