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
        private readonly bool draft;
        private readonly List<int> priorities = new();
        private readonly List<Button> slots = new();
        private int draftMember;
        private ScrollRect priorityScroll;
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
        private readonly RectTransform draftLayer;
        private readonly Text draftMoney, draftDate;
        private LegacyPlayerCareer career;
        private int chosen, category, returnedFrame;

        internal LegacyPlayerCareerTrainingHeroes(Transform parent, Font font, Action<Func<bool>> act,
            Action<int> onLadderConfirmed = null, Action onLadderBack = null, bool draft = false)
        {
            ladder = onLadderConfirmed != null;
            this.draft = draft;
            string context = draft ? "Draft" : ladder ? "Ladder" : "Training";
            if (draft)
            {
                // Block both the previous screen and its input while a draft list or details are open.
                draftLayer = LegacyOpeningScheduleView.Rect("Player Career Draft Overlay", parent, Vector2.zero, Vector2.one);
                draftLayer.gameObject.AddComponent<Image>().color = Color.black;
                parent = draftLayer;
            }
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
            confirm = Bind(buttons.Find("BtnConfirm"), draft ? "Confirm Player Career Hero Priorities" :
                $"Confirm Player Career {context} Hero", () =>
            {
                if (draft)
                    act(() => draftMember == -1 ? career.SavePracticeBans(priorities) :
                        career.SavePracticePicks(draftMember, priorities));
                else if (ladder)
                    onLadderConfirmed(chosen);
                else
                    act(() => career.ChooseTrainingHero(chosen));
            });
            back = Bind(buttons.Find("BtnBackToTrainPlan"), draft ? "Cancel Player Career Hero Priorities" :
                ladder ? "Return to Player Career Ladder Goals" : "Return to Player Career Training Plan",
                () =>
                {
                    if (draft)
                        Hide();
                    else if (ladder)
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
                var button = Bind(card.Find("Bg"), $"Select Player Career {context} Hero {id}", () =>
                {
                    LegacyPlayerCareerInterfaceAudio.Play(card, LegacyPlayerCareerInterfaceAudio.Cue.Hero);
                    Choose(id);
                });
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
                    LegacyPlayerCareerInterfaceAudio.Play(option, LegacyPlayerCareerInterfaceAudio.Cue.HeroRole);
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
            if (draft)
            {
                priorityScroll = slot.GetComponentInParent<ScrollRect>(true);
                for (int index = 0; index < 6; index++)
                {
                    int position = index;
                    var item = index == 0 ? slot : Object.Instantiate(slot, slot.parent, false);
                    slots.Add(BindSlot(item, $"Remove Player Career Draft Priority {position}", () =>
                    {
                        if (position < priorities.Count)
                            Choose(priorities[position]);
                    }));
                }
            }
            else
            {
                remove = BindSlot(slot, $"Remove Player Career {context} Hero", () => Choose(0));
                empty = slot.Find("Lock");
                empty.GetComponent<Image>().sprite = Resources.LoadAll<Sprite>("PlayerCareer/CareerUI")
                    .Single(sprite => sprite.name == "icon_hero");
                selected = slot.Find("Item");
            }
            if (draft)
            {
                var footer = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Practice/receipt_bottom", root,
                    "Original Player Career Draft Footer", font).transform.Find("Content");
                footer.Find("BtnBack").gameObject.SetActive(false);
                draftMoney = footer.Find("Money").GetComponent<Text>();
                draftDate = footer.Find("Date").GetComponent<Text>();
                FitCaption(draftMoney);
                FitCaption(draftDate);
                foreach (var decoration in footer.GetComponentsInChildren<Graphic>(true))
                    decoration.raycastTarget = false;
            }
            Hide();
        }

        private static Button BindSlot(Transform slot, string name, UnityEngine.Events.UnityAction action)
        {
            var button = Bind(slot, name, action);
            foreach (var graphic in slot.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = graphic == button.targetGraphic;
            return button;
        }

        internal void ShowDraft(LegacyPlayerCareer state, int member)
        {
            draftLayer.gameObject.SetActive(true);
            draftLayer.SetAsLastSibling();
            draftMoney.text = state.Money.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            draftDate.text = FormatDate(state.Date) + "    " +
                (state.IsQualifierMatch ? Localize("上午", "Morning") : state.UsesOpeningSchedule && state.Node.id == "practice:preferences"
                    ? Localize("自由时间", "Free time") : Localize("晚上", "Evening"));
            draftMember = member;
            priorities.Clear();
            priorities.AddRange(member == -1 ? state.PracticeBans : state.PracticePicks(member));
            var atlas = Resources.LoadAll<Sprite>("PlayerCareer/CareerUI");
            var emptyIcon = atlas.Single(sprite => sprite.name == (member == -1 ? "icon_ban1" : "icon_hero"));
            var lockIcon = atlas.Single(sprite => sprite.name == (member == -1 ? "icon_ban2" : "icon_pick2"));
            foreach (var slot in slots)
                slot.transform.Find("Lock").GetComponent<Image>().sprite = emptyIcon;
            foreach (var tile in cards.Values)
                tile.Card.Find("Lock").GetChild(0).GetComponent<Image>().sprite = lockIcon;
            Show(state);
            heading.text = member == -1 ? Localize("选择要禁用的英雄", "Choose heroes to ban") :
                Localize("选择要选用的英雄", "Choose heroes to pick");
            confirm.GetComponentInChildren<Text>(true).text = Localize("确定", "Confirm");
            LayoutRebuilder.ForceRebuildLayoutImmediate(priorityScroll.content);
            priorityScroll.StopMovement();
            priorityScroll.verticalNormalizedPosition = 1;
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
            int seat = draft && draftMember > 0 ? Array.IndexOf(state.TeamMembers().ToArray(), draftMember) : -1;
            foreach (var hero in LegacyPlayerCareer.Training.heroes)
            {
                masteryLevels[hero.id] = seat < 0 ? state.PlayerHeroMastery(hero.id) :
                    state.AutomaticPracticeSkill(seat, hero.id)?.level ?? 0;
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
            if (draft)
                draftLayer.gameObject.SetActive(false);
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
                    (filter.value == 0 || SkillLevel(id) == 6 - filter.value) && (draft || ladder || career.CanTrainHero(id));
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
            if (draft)
            {
                ChoosePriority(id);
                return;
            }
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

        private void ChoosePriority(int id)
        {
            if (id != 0)
            {
                preview = id;
                if (!priorities.Remove(id) && priorities.Count < slots.Count)
                    priorities.Add(id);
            }
            foreach (var (hero, tile) in cards)
                tile.Card.Find("Lock").gameObject.SetActive(priorities.Contains(hero));
            for (int index = 0; index < slots.Count; index++)
            {
                bool filled = index < priorities.Count;
                var slot = slots[index];
                slot.interactable = filled;
                var item = slot.transform.Find("Item");
                slot.transform.Find("Lock").gameObject.SetActive(!filled);
                item.gameObject.SetActive(filled);
                if (!filled)
                    continue;
                int hero = priorities[index];
                var source = cards[hero].Card;
                item.Find("Icon").GetComponent<Image>().sprite = source.Find("Icon").GetComponent<Image>().sprite;
                item.Find("Name").GetComponent<Text>().text = source.Find("Name").GetComponent<Text>().text;
                ShowMastery(item, item.Find("Bg"), SkillLevel(hero));
            }
            confirm.interactable = true;
            confirm.gameObject.SetActive(true);
        }

        private void ShowMastery(Transform card, Transform background, int level)
        {
            card.Find("Level").GetComponent<Text>().text = draft ?
                LegacyPlayerCareerResearchView.MasteryName(level) : level.ToString();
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
