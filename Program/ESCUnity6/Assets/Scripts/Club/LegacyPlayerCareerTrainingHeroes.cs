using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerTrainingHeroes
    {
        private readonly RectTransform root, tiles;
        private readonly ScrollRect scroll;
        private readonly Dropdown filter, sort;
        private readonly Button confirm, back, inspect, remove;
        private readonly List<int> visibleHeroes = new();
        private LegacyPlayerCareerHeroCatalogView details;
        private int preview;
        private readonly Transform empty, selected, categoryMarker;
        private readonly Dictionary<int, (Transform Card, Transform Background)> cards = new();
        private readonly Dictionary<int, int> masteryLevels = new();
        private readonly Dictionary<int, int[]> categories;
        private readonly Dictionary<int, Transform> categoryButtons = new();
        private readonly bool ladder;
        private readonly Text heading;
        private LegacyPlayerCareer career;
        private int chosen, category, returnedFrame;

        internal LegacyPlayerCareerTrainingHeroes(Transform parent, Font font, Action<Func<bool>> act,
            Action<int> onLadderConfirmed = null, Action onLadderBack = null)
        {
            ladder = onLadderConfirmed != null;
            string context = ladder ? "Ladder" : "Training";
            root = (RectTransform)Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Training/hero_select"), parent, false).transform;
            root.name = $"Original Player Career {context} Heroes";
            var panel = Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Training/hero_select_panel"), root, false).transform;
            foreach (var label in root.GetComponentsInChildren<Text>(true))
            {
                label.font = font;
                LegacyPlayerCareerHeroCatalogView.Fit(label);
            }

            heading = panel.Find("Detail/Title").GetComponent<Text>();
            var buttons = root.Find("Buttons");
            inspect = Bind(buttons.Find("BtnDetail"), $"Inspect Player Career {context} Hero", () => Inspect(preview));
            confirm = Bind(buttons.Find("BtnConfirm"), $"Confirm Player Career {context} Hero", () =>
            {
                if (ladder)
                    onLadderConfirmed(chosen);
                else
                    act(() => career.ChooseTrainingHero(chosen));
            });
            back = Bind(buttons.Find("BtnBackToTrainPlan"), ladder ? "Return to Player Career Ladder Goals" : "Return to Player Career Training Plan",
                () =>
                {
                    if (ladder)
                        onLadderBack();
                    else
                        act(() => career.ReturnToTrainingPlan());
                });
            back.gameObject.SetActive(true);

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
                var button = Bind(card.Find("Bg"), $"Select Player Career {context} Hero {id}", () => Choose(id));
                button.gameObject.AddComponent<LegacyCareerHeroPointer>().Bind(() => preview = id, () => Inspect(id));
                card.Find("Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(hero.portrait);
                foreach (var graphic in card.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = graphic == button.targetGraphic;
                cards.Add(id, (card, button.transform));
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
                }).interactable = true;
            }
            foreach (var decoration in categoryMarker.GetComponentsInChildren<Graphic>(true))
                decoration.raycastTarget = false;

            filter = pool.Find("Filter").GetComponent<Dropdown>();
            sort = pool.Find("Sort").GetComponent<Dropdown>();
            filter.onValueChanged.AddListener(_ => RefreshPool());
            sort.onValueChanged.AddListener(_ => RefreshPool());

            var slot = panel.Find("Detail/Scroll View/Viewport/Slots/Slot");
            slot.gameObject.SetActive(true);
            remove = Bind(slot, $"Remove Player Career {context} Hero", () => Choose(0));
            empty = slot.Find("Lock");
            empty.GetComponent<Image>().sprite = Resources.LoadAll<Sprite>("PlayerCareer/CareerUI")
                .Single(sprite => sprite.name == "icon_hero");
            selected = slot.Find("Item");
            foreach (var graphic in slot.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = graphic == remove.targetGraphic;
            Hide();
        }

        internal void Show(LegacyPlayerCareer state)
        {
            details?.Hide();
            career = state;
            root.Find("Bg (1)/Title").GetComponent<Text>().text = Localize("英雄选择", "Hero selection");
            heading.text = ladder ? Localize("选择天梯英雄", "Select a ranked hero") : Localize("选择训练英雄", "Select a training hero");
            confirm.GetComponentInChildren<Text>(true).text = ladder
                ? Localize("确认英雄", "Confirm hero") : Localize("开始训练", "Start training");
            back.GetComponentInChildren<Text>(true).text = Localize("返回", "Back");
            inspect.GetComponentInChildren<Text>(true).text = Localize("查看详情", "View details");
            string mastery = Localize("熟练度", "Mastery");
            SetOptions(filter, new[] { Localize("全部", "All") }.Concat(Enumerable.Range(0, 6)
                .Select(index => $"{mastery} {5 - index}")).ToArray());
            SetOptions(sort, Localize("默认排序", "Default"), mastery, Localize("英雄理解", "Hero knowledge"));
            foreach (var hero in LegacyPlayerCareer.Training.heroes)
            {
                masteryLevels[hero.id] = state.PlayerHeroMastery(hero.id);
                var (card, background) = cards[hero.id];
                card.Find("Name").GetComponent<Text>().text = hero.DisplayName;
                ShowMastery(card, background, SkillLevel(hero.id));
            }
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

        internal void Hide()
        {
            details?.Hide();
            root.gameObject.SetActive(false);
        }

        private void Inspect(int id)
        {
            if (!root.gameObject.activeInHierarchy || !visibleHeroes.Contains(id))
                return;
            details ??= new LegacyPlayerCareerHeroCatalogView(root.parent, heading.font, () =>
            {
                returnedFrame = Time.frameCount;
                root.gameObject.SetActive(true);
            });
            scroll.StopMovement();
            root.gameObject.SetActive(false);
            details.ShowPickerDetails(visibleHeroes, id);
        }

        internal void UpdateShortcuts()
        {
            if (details?.IsOpen == true)
                details.UpdateShortcuts();
        }

        internal void Back()
        {
            if (details?.TryBack() == true)
                return;
            foreach (var dropdown in new[] { filter, sort })
                if (dropdown.transform.Find("Dropdown List") != null)
                {
                    dropdown.Hide();
                    return;
                }
            back.onClick.Invoke();
        }

        internal bool IsOpen => root.gameObject.activeInHierarchy || details?.IsOpen == true;

        internal static bool UsingDropdown(Dropdown dropdown) => dropdown.transform.Find("Dropdown List") != null ||
            EventSystem.current != null && EventSystem.current.currentSelectedGameObject == dropdown.gameObject;

        // StandaloneInputModule already submits Return to the focused control.
        internal static bool HasButtonFocus(Transform panel) =>
            EventSystem.current != null && EventSystem.current.currentSelectedGameObject is { } focus &&
            focus.transform.IsChildOf(panel) && focus.TryGetComponent<Button>(out var button) && button.IsInteractable();

        internal bool TryConfirm()
        {
            if (details?.IsOpen == true)
                return true;
            if (root.gameObject.activeInHierarchy && (UsingDropdown(filter) || UsingDropdown(sort) ||
                Input.GetKeyDown(KeyCode.Return) && (Time.frameCount == returnedFrame || HasButtonFocus(root))))
                return true;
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
            visibleHeroes.Clear();
            foreach (int id in ordered)
            {
                var card = cards[id].Card;
                bool visible = (category == 0 || categories[id].Contains(category)) &&
                    (filter.value == 0 || SkillLevel(id) == 6 - filter.value) && (ladder || career.CanTrainHero(id));
                card.gameObject.SetActive(visible);
                if (visible)
                    visibleHeroes.Add(id);
                card.SetAsLastSibling();
                card.Find("UnderstandCount").GetComponent<Text>().text = career.HeroUnderstanding(id).ToString();
            }
            preview = visibleHeroes.Contains(chosen) ? chosen : visibleHeroes.FirstOrDefault();
            inspect.gameObject.SetActive(preview != 0);
            LayoutRebuilder.ForceRebuildLayoutImmediate(tiles);
            scroll.verticalNormalizedPosition = 1f;
        }

        private int SkillLevel(int id) => masteryLevels[id];

        private void Choose(int id)
        {
            chosen = id;
            if (id != 0)
                preview = id;
            foreach (var (hero, tile) in cards)
                tile.Card.Find("Lock").gameObject.SetActive(hero == id);
            bool filled = id != 0;
            remove.interactable = filled;
            selected.gameObject.SetActive(filled);
            empty.gameObject.SetActive(!filled);
            confirm.interactable = filled;
            confirm.gameObject.SetActive(filled);
            if (!filled)
                return;
            var card = cards[id].Card;
            selected.Find("Icon").GetComponent<Image>().sprite = card.Find("Icon").GetComponent<Image>().sprite;
            selected.Find("Name").GetComponent<Text>().text = card.Find("Name").GetComponent<Text>().text;
            ShowMastery(selected, selected.Find("Bg"), SkillLevel(id));
            confirm.Select();
        }

        private static void ShowMastery(Transform card, Transform background, int level)
        {
            card.Find("Level").GetComponent<Text>().text = level.ToString();
            Color color = LegacyOpeningMobaPickSelector.MasteryColor(level);
            foreach (var image in background.GetComponentsInChildren<Image>(true))
            {
                color.a = image.color.a;
                image.color = color;
            }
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
