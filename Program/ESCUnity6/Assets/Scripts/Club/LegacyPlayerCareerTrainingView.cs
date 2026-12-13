using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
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
        private readonly Transform resultRows, resultTemplate;
        private readonly List<GameObject> shownRows = new();
        private readonly RectTransform planList;
        private readonly List<Button> planCards = new();
        private LegacyPlayerCareer.TrainingPlan selectedPlan;
        private LegacyPlayerCareer career;

        internal LegacyPlayerCareerTrainingView(Transform parent, Font font, Action<Func<bool>> act, Action close)
        {
            plan = Load("plan", parent);
            planList = (RectTransform)plan.Find("Left/Scroll View/Viewport/Content");
            var card = (RectTransform)planList.Find("Item");
            planCards.Add(BindPlanCard(card));
            BindPlanLabels();
            stamina = TextAt(plan, "Left/StaminaText/StaminaCurrent");
            selectPlan = plan.Find("Buttons/BtnConfirm").GetComponent<Button>();
            selectPlan.gameObject.name = "Confirm Player Career Training Plan";
            selectPlan.onClick.AddListener(() => act(() => career.ChooseTrainingPlan(selectedPlan.id)));
            var leavePlan = plan.Find("Buttons/BtnBack").GetComponent<Button>();
            leavePlan.gameObject.SetActive(true);
            leavePlan.gameObject.name = "Leave Player Career Training Plan";
            leavePlan.onClick.AddListener(() => close());
            leavePlan.GetComponentInChildren<Text>(true).text = "主菜单";

            heroes = new LegacyPlayerCareerTrainingHeroes(parent, font, act);

            result = Load("result", parent);
            TextAt(result, "Bg/Title").text = "训练结算";
            resultRows = result.Find("Content/Viewport/Content");
            resultRows.Find("Money").gameObject.SetActive(false);
            resultTemplate = resultRows.Find("Player");
            resultTemplate.gameObject.SetActive(false);
            var bar = Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Practice/receipt_bottom"), result, false).transform;
            bar.SetAsLastSibling();
            resultMoney = TextAt(bar, "Content/Money");
            resultDate = TextAt(bar, "Content/Date");
            confirmResult = bar.GetComponentInChildren<Button>(true);
            confirmResult.gameObject.SetActive(true);
            confirmResult.name = "Confirm Player Career Training Result";
            confirmResult.onClick.AddListener(() => act(() => career.SettleTraining()));

            research = Rect("Player Career Research Tutorial", parent, Vector2.zero, Vector2.one);
            AddSurface(research);
            Label("Player Career Research Heading", research, font, "开发英雄技巧", 37, new Vector2(.10f, .79f), new Vector2(.90f, .91f),
                TextAnchor.MiddleLeft);
            practice = Label("Player Career Research Preview", research, font, "", 25,
                new Vector2(.10f, .44f), new Vector2(.90f, .73f), TextAnchor.UpperLeft);
            researchLine = Label("Player Career Research Line", research, font, "", 27,
                new Vector2(.10f, .23f), new Vector2(.90f, .41f), TextAnchor.MiddleLeft);
            researchStep = Label("Player Career Research Step", research, font, "", 21,
                new Vector2(.10f, .097f), new Vector2(.30f, .16f), TextAnchor.MiddleLeft);
            AddButton("Advance Player Career Research Tutorial", research, font, "继续", new Vector2(.72f, .09f), new Vector2(.90f, .17f),
                () => act(() => career.AdvanceResearchTutorial()));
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
            career = state;
            Hide();
            switch (state.Node.action)
            {
                case "TrainingPlan":
                    plan.gameObject.SetActive(true);
                    stamina.text = $"{state.Stamina}/";
                    TextAt(plan, "Left/StressText/StressCurrent").text = $"{state.Stress:0.#}/";
                    BindPlans(state.AvailableCareerTrainingPlans);
                    break;
                case "TrainingHero":
                    heroes.Show(state);
                    break;
                case "TrainingResult":
                    result.gameObject.SetActive(true);
                    resultMoney.text = state.Money.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
                    resultDate.text = LegacyTitleGameSettings.FormatDate(state.Date) +
                        (LegacyPlayerCareer.IsThirdDay(state.Node.id) ? "    上午" : "    中午");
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
                var options = career.AvailableCareerTrainingPlans;
                int index = planCards.IndexOf(button);
                if (index >= 0 && index < options.Count)
                    SelectPlan(options[index], index);
            });
            return button;
        }

        private void BindPlans(IReadOnlyList<LegacyPlayerCareer.TrainingPlan> options)
        {
            while (planCards.Count < options.Count)
            {
                var copy = Object.Instantiate((RectTransform)planCards[0].transform, planList, false);
                var button = copy.GetComponent<Button>();
                button.onClick.RemoveAllListeners();
                planCards.Add(BindPlanCard(copy));
            }
            for (int index = 0; index < planCards.Count; index++)
            {
                var card = planCards[index];
                card.gameObject.SetActive(index < options.Count);
                if (index >= options.Count)
                    continue;
                var option = options[index];
                card.name = $"Select Player Career Training Plan {option.id}";
                card.transform.Find("Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(option.icon);
                TextAt(card.transform, "Name").text = option.name;
                TextAt(card.transform, "Level").text = $"Lv. {option.level}";
            }
            int selected = options.ToList().FindIndex(option => option == selectedPlan);
            selected = Mathf.Max(0, selected);
            SelectPlan(options[selected], selected);
            LayoutRebuilder.ForceRebuildLayoutImmediate(planList);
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
            TextAt(info, "Understand/Info").text = heroClass.Length == 0 ? "专用英雄理解" : $"{heroClass}理解";
            TextAt(info, "Stamina/Value").text = $"- {choice.stamina}";
            info.Find("Stamina/Warning").gameObject.SetActive(career.Stamina < choice.stamina);
            info.Find("Fans").gameObject.SetActive(choice.fans > 0);
            TextAt(info, "Fans/Info").text = "粉丝";
            TextAt(info, "Fans/Value").text = $"- {choice.fans}";
            info.Find("Fans/Warning").gameObject.SetActive(!career.CanPayTrainingFans(choice));
            info.Find("Character").gameObject.SetActive(choice.roleCharacterAbility > 0);
            TextAt(info, "Character/Info").text = "品格点数";
            TextAt(info, "Character/Value").text = career.TrainingPlanTraitCost(choice);
            info.Find("Character/Warning").gameObject.SetActive(!career.CanPayTrainingTrait(choice));
        }

        private void BindPlanLabels()
        {
            TextAt(plan, "Left/StaminaText").text = "当前行动力 / 上限";
            TextAt(plan, "Left/StressText").text = "当前压力 / 上限";
            TextAt(plan, "Left/StaminaText/StaminaCurrent/StaminaLimit").text = LegacyPlayerCareer.Original.startingStamina.ToString();
            TextAt(plan, "Left/StressText/StressCurrent").text = "0/";
            TextAt(plan, "Left/StressText/StressCurrent/StressLimit").text = LegacyPlayerCareer.PlayerStressLimit.ToString("0.#");
            plan.Find("Left/Sort").gameObject.SetActive(false);
            var info = plan.Find("Right/Detail");
            TextAt(info, "Exp/Info").text = "选手经验";
            TextAt(info, "Understand/Info").text = "专用英雄理解";
            info.Find("Fans").gameObject.SetActive(false);
            info.Find("Character").gameObject.SetActive(false);
            info.Find("Stress").gameObject.SetActive(false);
        }

        internal bool TryConfirm()
        {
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
                var text = TextAt(panel, "Level");
                var player = career.PracticeMember(member);
                int level = member == 0 ? career.PlayerRole.level : player.level;
                text.gameObject.SetActive(true);
                text.enabled = true;
                text.text = $"Lv.{level}";
                text.color = new Color32(255, 207, 57, 255);
                panel.Find("Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(player.portrait);
                LegacyPlayerCareerSettlementView.BindExperience(panel.Find("EXP"), level,
                    career.AccumulatedExperience(member), career.AprilTrainingReward(member));
                panel.Find("Hero").gameObject.SetActive(member == 0);
                panel.Find("Hero/Common").gameObject.SetActive(false);
                panel.Find("Hero/Hero").gameObject.SetActive(false);
                if (member != 0)
                    continue;
                var specific = panel.Find("Hero/Specific");
                specific.gameObject.SetActive(true);
                TextAt(specific, "Understand").text = $"+ {career.ActiveCareerTrainingPlan.understand}";
                var trained = career.TrainedHero;
                TextAt(specific, "Hero/Name").text = trained.name;
                specific.Find("Hero/Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(trained.portrait);
                specific.Find("Hero/Level").gameObject.SetActive(false);
                specific.Find("Hero/UnderstandCount").gameObject.SetActive(false);
                specific.Find("Hero/Select").gameObject.SetActive(false);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)resultRows);
        }

        private void BindResearch()
        {
            int step = career.ResearchStep;
            var example = rules.heroes[0];
            int actual = career.HeroUnderstanding(example.id);
            practice.text = step >= 4 ? $"演示英雄　{example.name}\n现有英雄理解　{actual}\n演示理解　{actual + rules.tutorialUnderstanding}" : "";
            if (step >= 5)
                practice.text += "\n各等级所需理解　" + string.Join(" / ", rules.skillCosts);
            researchLine.text = rules.tutorial[step];
            researchStep.text = $"{step + 1} / {rules.tutorial.Length}";
        }

        private static void AddSurface(RectTransform panel) =>
            panel.gameObject.AddComponent<Image>().color = new Color(.07f, .13f, .20f);

        private static Text TextAt(Transform parent, string path) => parent.Find(path).GetComponent<Text>();

        private static RectTransform Load(string name, Transform parent) =>
            (RectTransform)Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Training/" + name), parent, false).transform;
    }
}
