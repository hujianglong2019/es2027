using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerTrainingHeroes
    {
        private readonly RectTransform root, tiles;
        private readonly ScrollRect scroll;
        private readonly Dropdown filter, sort;
        private readonly Button confirm, back;
        private readonly Transform slot, empty, selected, categoryMarker;
        private readonly Dictionary<int, Transform> cards = new();
        private readonly Dictionary<int, int[]> categories;
        private readonly Dictionary<int, Transform> categoryButtons = new();
        private readonly bool ladder;
        private LegacyPlayerCareer career;
        private int chosen, category;

        internal LegacyPlayerCareerTrainingHeroes(Transform parent, Font font, Action<Func<bool>> act,
            Action<int> onLadderConfirmed = null, Action onLadderBack = null)
        {
            ladder = onLadderConfirmed != null;
            string context = ladder ? "Ladder" : "Training";
            root = (RectTransform)Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Training/hero_select"), parent, false).transform;
            root.name = $"Original Player Career {context} Heroes";
            var panel = Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Training/hero_select_panel"), root, false).transform;
            foreach (var label in root.GetComponentsInChildren<Text>(true))
                label.font = font;

            root.Find("Bg (1)/Title").GetComponent<Text>().text = "英雄选择";
            panel.Find("Detail/Title").GetComponent<Text>().text = ladder ? "选择天梯英雄" : "选择训练英雄";
            var buttons = root.Find("Buttons");
            buttons.Find("BtnDetail").gameObject.SetActive(false);
            confirm = Bind(buttons.Find("BtnConfirm"), $"Confirm Player Career {context} Hero", () =>
            {
                if (ladder)
                    onLadderConfirmed(chosen);
                else
                    act(() => career.ChooseTrainingHero(chosen));
            });
            confirm.GetComponentInChildren<Text>(true).text = "确定";
            back = Bind(buttons.Find("BtnBackToTrainPlan"), ladder ? "Return to Player Career Ladder Goals" : "Return to Player Career Training Plan",
                () =>
                {
                    if (ladder)
                        onLadderBack();
                    else
                        act(() => career.ReturnToTrainingPlan());
                });
            back.gameObject.SetActive(true);
            back.GetComponentInChildren<Text>(true).text = "返回";

            var pool = panel.Find("Pool");
            scroll = pool.Find("Heros").GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            tiles = scroll.content;
            var template = tiles.Find("Item");
            template.gameObject.SetActive(false);
            var grid = tiles.GetComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            var columns = (scroll.viewport.rect.width + grid.spacing.x) / (grid.cellSize.x + grid.spacing.x);
            grid.constraintCount = Mathf.Max(1, Mathf.FloorToInt(columns));
            var fitter = tiles.GetComponent<ContentSizeFitter>() ?? tiles.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            categories = LegacyPlayerCareerDraftRules.Original.champions.ToDictionary(hero => hero.id, hero => hero.characters);
            foreach (var hero in LegacyPlayerCareer.Training.heroes)
            {
                var card = Object.Instantiate(template, tiles, false);
                int id = hero.id;
                Bind(card.Find("Bg"), $"Select Player Career {context} Hero {id}", () => Choose(id));
                ApplyArt(card, hero);
                cards.Add(id, card);
            }

            var options = pool.Find("Buttons");
            categoryMarker = options.Find("Selected");
            string[] categoryNames = { "NONE", "Fighters", "Master", "Assassin", "Tank", "Shooter", "Support" };
            for (int index = 0; index < categoryNames.Length; index++)
            {
                int value = index;
                var option = options.Find(categoryNames[index]);
                categoryButtons.Add(value, option);
                Bind(option, $"Filter Player Career {context} Role {value}", () =>
                {
                    category = value;
                    RefreshPool();
                });
            }
            foreach (var decoration in categoryMarker.GetComponentsInChildren<Graphic>(true))
                decoration.raycastTarget = false;

            filter = pool.Find("Filter").GetComponent<Dropdown>();
            sort = pool.Find("Sort").GetComponent<Dropdown>();
            SetOptions(filter, "全部", "熟练度 5", "熟练度 4", "熟练度 3", "熟练度 2", "熟练度 1", "熟练度 0");
            SetOptions(sort, "默认排序", "熟练度", "英雄理解");
            filter.onValueChanged.AddListener(_ => RefreshPool());
            sort.onValueChanged.AddListener(_ => RefreshPool());

            slot = panel.Find("Detail/Scroll View/Viewport/Slots/Slot");
            empty = slot.Find("Lock");
            var originalSelected = slot.Find("Item");
            selected = Object.Instantiate(template, originalSelected, false);
            var rect = (RectTransform)selected;
            rect.anchoredPosition = Vector2.zero;
            Bind(selected.Find("Bg"), $"Remove Player Career {context} Hero", () => Choose(0));
            Hide();
        }

        internal void Show(LegacyPlayerCareer state)
        {
            career = state;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            var grid = tiles.GetComponent<GridLayoutGroup>();
            Canvas.ForceUpdateCanvases();
            float width = scroll.viewport.rect.width - grid.padding.horizontal;
            grid.constraintCount = Mathf.Max(1, Mathf.FloorToInt((width + grid.spacing.x) / (grid.cellSize.x + grid.spacing.x)));
            category = 0;
            filter.SetValueWithoutNotify(0);
            sort.SetValueWithoutNotify(0);
            Choose(0);
            RefreshPool();
        }

        internal void Hide() => root.gameObject.SetActive(false);

        internal void Back() => back.onClick.Invoke();

        internal bool IsOpen => root.gameObject.activeInHierarchy;

        internal bool TryConfirm()
        {
            if (!root.gameObject.activeInHierarchy || !confirm.IsInteractable())
                return false;
            confirm.onClick.Invoke();
            return true;
        }

        private void RefreshPool()
        {
            if (career == null)
                return;
            categoryMarker.position = categoryButtons[category].position;
            var ordered = sort.value switch
            {
                1 => cards.Keys.OrderByDescending(SkillLevel).ThenBy(id => id),
                2 => cards.Keys.OrderByDescending(career.HeroUnderstanding).ThenBy(id => id),
                _ => cards.Keys.OrderBy(id => id)
            };
            foreach (int id in ordered)
            {
                var card = cards[id];
                bool visible = (category == 0 || categories[id].Contains(category)) &&
                    (filter.value == 0 || SkillLevel(id) == 6 - filter.value) && (ladder || career.CanTrainHero(id));
                card.gameObject.SetActive(visible);
                card.SetAsLastSibling();
                card.Find("UnderstandCount").GetComponent<Text>().text = career.HeroUnderstanding(id).ToString();
                card.Find("Level").GetComponent<Text>().text = SkillLevel(id).ToString();
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(tiles);
            scroll.verticalNormalizedPosition = 1f;
        }

        private int SkillLevel(int id) => career.PlayerRole.skills.Where(skill => !skill.isCommon && skill.hero == id)
            .Select(skill => skill.level).DefaultIfEmpty().Max();

        private void Choose(int id)
        {
            chosen = id;
            foreach (var (hero, card) in cards)
                card.Find("Lock").gameObject.SetActive(hero == id);
            bool filled = id != 0;
            slot.Find("Item").gameObject.SetActive(filled);
            selected.gameObject.SetActive(filled);
            empty.gameObject.SetActive(!filled);
            confirm.interactable = filled;
            confirm.gameObject.SetActive(filled);
            if (!filled)
                return;
            var data = LegacyPlayerCareer.Training.heroes.Single(hero => hero.id == id);
            ApplyArt(selected, data);
            selected.Find("Level").GetComponent<Text>().text = SkillLevel(id).ToString();
            selected.Find("UnderstandCount").GetComponent<Text>().text = career.HeroUnderstanding(id).ToString();
            selected.Find("Lock").gameObject.SetActive(false);
        }

        private static void ApplyArt(Transform card, LegacyPlayerCareer.Hero hero)
        {
            card.Find("Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(hero.portrait);
            card.Find("Name").GetComponent<Text>().text = hero.name;
            var button = card.GetComponentInChildren<Button>(true);
            foreach (var graphic in card.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = graphic == button.targetGraphic;
        }

        private static Button Bind(Transform target, string name, UnityEngine.Events.UnityAction action)
        {
            var button = target.GetComponent<Button>() ?? target.gameObject.AddComponent<Button>();
            button.targetGraphic ??= target.GetComponentInChildren<Graphic>(true);
            if (button.targetGraphic != null)
                button.targetGraphic.raycastTarget = true;
            target.name = name;
            button.onClick.AddListener(action);
            return button;
        }

        private static void SetOptions(Dropdown dropdown, params string[] options)
        {
            dropdown.ClearOptions();
            dropdown.AddOptions(options.ToList());
        }
    }
}
