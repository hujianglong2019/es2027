using System;
using System.Collections.Generic;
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
        private readonly RectTransform plan, heroes, result, research;
        private readonly Text stamina, selectedHero, researchLine, practice, researchStep;
        private readonly Button selectPlan, confirmHero;
        private readonly Transform resultRows, resultTemplate;
        private readonly List<GameObject> shownRows = new();
        private readonly Dictionary<int, (RectTransform Card, Image Mark, Sprite Artwork)> heroCards = new();
        private readonly Font font;
        private LegacyPlayerCareer career;
        private int heroChoice;

        internal LegacyPlayerCareerTrainingView(Transform parent, Font font, Action<Func<bool>> act, Action close)
        {
            this.font = font;
            plan = Load("plan", parent);
            BindPlan();
            stamina = TextAt(plan, "Left/StaminaText/StaminaCurrent");
            selectPlan = plan.Find("Buttons/BtnConfirm").GetComponent<Button>();
            selectPlan.gameObject.name = "Confirm Player Career Training Plan";
            selectPlan.onClick.AddListener(() => act(() => career.ChooseTrainingPlan(rules.plan.id)));
            var leavePlan = plan.Find("Buttons/BtnBack").GetComponent<Button>();
            leavePlan.gameObject.SetActive(true);
            leavePlan.gameObject.name = "Leave Player Career Training Plan";
            leavePlan.onClick.AddListener(() => close());
            leavePlan.GetComponentInChildren<Text>(true).text = "主菜单";

            heroes = Rect("Player Career Training Heroes", parent, Vector2.zero, Vector2.one);
            AddSurface(heroes);
            Label("Player Career Hero Pool Heading", heroes, font, "选择训练英雄", 36, new Vector2(.07f, .85f), new Vector2(.8f, .94f),
                TextAnchor.MiddleLeft);
            var viewport = Rect("Hero Pool Viewport", heroes, new Vector2(.07f, .16f), new Vector2(.93f, .84f));
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Hero Pool Cards", viewport, Vector2.up, Vector2.one);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1f);
            content.anchorMin = Vector2.up;
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(126, 145);
            grid.spacing = new Vector2(12, 10);
            grid.padding = new RectOffset(8, 8, 8, 8);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 10;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = heroes.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            var prefab = Resources.Load<GameObject>("PlayerCareer/Training/hero_pool");
            foreach (var hero in rules.heroes)
            {
                var card = (RectTransform)Object.Instantiate(prefab, content, false).transform;
                int id = hero.id;
                var button = card.Find("Bg").GetComponent<Button>();
                button.gameObject.name = $"Select Player Career Training Hero {id}";
                button.onClick.AddListener(() => Choose(id));
                foreach (var graphic in card.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = graphic == button.targetGraphic;
                var sprite = Resources.Load<Sprite>(hero.portrait);
                card.Find("Icon").GetComponent<Image>().sprite = sprite;
                TextAt(card, "Name").text = hero.name;
                card.Find("Level").gameObject.SetActive(false);
                var lockmark = card.Find("Lock").GetComponent<Image>();
                lockmark.gameObject.SetActive(false);
                heroCards.Add(hero.id, (card, lockmark, sprite));
                card.gameObject.SetActive(true);
            }
            selectedHero = Label("Player Career Selected Training Hero", heroes, font, "", 23,
                new Vector2(.33f, .056f), new Vector2(.67f, .13f));
            AddButton("Return to Player Career Training Plan", heroes, font, "返回训练计划", new Vector2(.07f, .056f), new Vector2(.26f, .13f),
                () => act(() => career.ReturnToTrainingPlan()));
            confirmHero = AddButton("Confirm Player Career Training Hero", heroes, font, "开始训练", new Vector2(.74f, .056f),
                new Vector2(.93f, .13f), () => act(() => career.ChooseTrainingHero(heroChoice)));

            result = Load("result", parent);
            TextAt(result, "Bg/Title").text = "训练结算";
            resultRows = result.Find("Content/Viewport/Content");
            resultRows.Find("Money").gameObject.SetActive(false);
            resultTemplate = resultRows.Find("Player");
            resultTemplate.gameObject.SetActive(false);
            AddButton("Confirm Player Career Training Result", result, font, "确定", new Vector2(.77f, .04f), new Vector2(.93f, .115f),
                () => act(() => career.SettleTraining()));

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
            heroes.gameObject.SetActive(false);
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
                    selectPlan.interactable = state.Stamina >= rules.plan.stamina;
                    break;
                case "TrainingHero":
                    heroes.gameObject.SetActive(true);
                    foreach (var (id, entry) in heroCards)
                        TextAt(entry.Card, "UnderstandCount").text = state.HeroUnderstanding(id).ToString();
                    Choose(0);
                    break;
                case "TrainingResult":
                    result.gameObject.SetActive(true);
                    BindResult();
                    break;
                case "ResearchTutorial":
                    research.gameObject.SetActive(true);
                    BindResearch();
                    break;
            }
        }

        private void BindPlan()
        {
            var card = plan.Find("Left/Scroll View/Viewport/Content/Item");
            card.gameObject.SetActive(true);
            card.Find("Selected").gameObject.SetActive(true);
            card.Find("Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(rules.plan.icon);
            TextAt(card, "Name").text = rules.plan.name;
            TextAt(card, "Level").text = $"Lv. {rules.plan.level}";
            TextAt(plan, "Left/StaminaText").text = "当前行动力 / 上限";
            TextAt(plan, "Left/StressText").text = "当前压力 / 上限";
            TextAt(plan, "Left/StaminaText/StaminaCurrent/StaminaLimit").text = LegacyPlayerCareer.Original.startingStamina.ToString();
            TextAt(plan, "Left/StressText/StressCurrent").text = "0/";
            TextAt(plan, "Left/StressText/StressCurrent/StressLimit").text = rules.startingStressLimit.ToString();
            plan.Find("Left/Sort").gameObject.SetActive(false);
            var info = plan.Find("Right/Detail");
            TextAt(info, "Exp/Info").text = "选手经验";
            TextAt(info, "Exp/Value").text = $"+ {rules.plan.exp}";
            TextAt(info, "Hero/Value").text = rules.plan.heroCount.ToString();
            TextAt(info, "Understand/Info").text = "专用英雄理解";
            TextAt(info, "Understand/Value").text = $"+ {rules.plan.understand}";
            TextAt(info, "Stamina/Value").text = $"- {rules.plan.stamina}";
            info.Find("Stamina/Warning").gameObject.SetActive(false);
            info.Find("Fans").gameObject.SetActive(false);
            info.Find("Character").gameObject.SetActive(false);
            info.Find("Stress").gameObject.SetActive(false);
        }

        private void Choose(int id)
        {
            heroChoice = id;
            foreach (var (key, card) in heroCards)
                card.Mark.gameObject.SetActive(key == id);
            confirmHero.interactable = id != 0;
            selectedHero.text = id == 0 ? "" : Array.Find(rules.heroes, hero => hero.id == id).name;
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
                text.text = member == 0 ? career.PlayerNickname : career.ActorName(member);
                panel.Find("Icon").gameObject.SetActive(false);
                TextAt(panel, "EXP/ExpText").text = $"+ {rules.plan.exp}";
                panel.Find("EXP/LevelUp").gameObject.SetActive(false);
                panel.Find("Hero").gameObject.SetActive(member == 0);
                panel.Find("Hero/Common").gameObject.SetActive(false);
                panel.Find("Hero/Hero").gameObject.SetActive(false);
                if (member != 0)
                    continue;
                var specific = panel.Find("Hero/Specific");
                specific.gameObject.SetActive(true);
                TextAt(specific, "Understand").text = $"+ {rules.plan.understand}";
                var trained = career.TrainedHero;
                TextAt(specific, "Hero/Name").text = trained.name;
                specific.Find("Hero/Icon").GetComponent<Image>().sprite = heroCards[trained.id].Artwork;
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
