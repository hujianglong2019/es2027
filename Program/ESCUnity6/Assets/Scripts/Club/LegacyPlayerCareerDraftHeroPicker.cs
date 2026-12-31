using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using DraftSkill = ESportsClub.Club.LegacyPlayerCareerDraftRules.DraftSkill;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerDraftHeroPicker
    {
        private readonly RectTransform root, cards;
        private readonly Text heading, title, summary, hint;
        private readonly Image portrait;
        private readonly Text[] teams = new Text[2], names = new Text[10], techniques = new Text[10];
        private readonly IReadOnlyDictionary<int, DraftSkill>[] pools = new IReadOnlyDictionary<int, DraftSkill>[10];
        private readonly Dictionary<int, string[]> matchingTalents = new();
        private readonly Button confirm, back, details;
        private readonly Dropdown filter, sort;
        private readonly Transform marker;
        private readonly Transform[] categories = new Transform[7];
        private readonly Dictionary<int, int[]> classes;
        private readonly ScrollRect scroll;
        private readonly Dictionary<int, (Button Button, GameObject Marker)> heroes = new();
        private LegacyPlayerCareer career;
        private int choice, category, pickSlot;
        private bool banning;

        internal LegacyPlayerCareerDraftHeroPicker(Transform parent, Font font, IReadOnlyDictionary<int, Sprite> art,
            Func<int, bool> lockHero, Action openDetail)
        {
            root = (RectTransform)Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Training/hero_select"), parent, false).transform;
            root.name = "Original Player Career Manual Draft Heroes";
            var panel = Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Training/hero_select_panel"), root, false).transform;
            foreach (var text in root.GetComponentsInChildren<Text>(true))
                text.font = font;
            title = root.Find("Bg (1)/Title").GetComponent<Text>();
            heading = panel.Find("Detail/Title").GetComponent<Text>();
            heading.resizeTextForBestFit = true;
            heading.resizeTextMinSize = 16;
            heading.resizeTextMaxSize = 24;
            var controls = root.Find("Buttons");
            details = Bind(controls.Find("BtnDetail"), "Compare Player Career Draft Pools", openDetail.Invoke);
            // BtnDetail mirrors the mouse icon in the original prefab. A key cap must read left to right.
            var key = (RectTransform)details.transform.Find("Image");
            key.pivot = new Vector2(.5f, .5f);
            key.anchoredPosition = new Vector2(42, 0);
            key.localScale = Vector3.one;
            key.GetComponent<Image>().sprite =
                Resources.LoadAll<Sprite>("PlayerCareer/CareerUI2").Single(sprite => sprite.name == "space");
            LegacyPlayerCareerHeroCatalogView.Fit(details.GetComponentInChildren<Text>(true));
            confirm = Bind(controls.Find("BtnConfirm"), "Lock Player Career Draft Hero", () =>
            {
                if (career.CanLockPracticeHero(choice) && !lockHero(choice))
                    hint.text = Localize("未能保存禁选，请重试", "Draft not saved. Try again.");
            });
            back = Bind(controls.Find("BtnBackToTrainPlan"), "Cancel Player Career Manual Draft Hero", Hide);

            var pool = panel.Find("Pool");
            scroll = pool.Find("Heros").GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            cards = scroll.content;
            var template = cards.Find("Item");
            template.gameObject.SetActive(false);
            var grid = cards.GetComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            var fitter = cards.GetComponent<ContentSizeFitter>() ?? cards.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            filter = pool.Find("Filter").GetComponent<Dropdown>();
            sort = pool.Find("Sort").GetComponent<Dropdown>();
            filter.name = "Player Career Draft Mastery Filter";
            sort.name = "Player Career Draft Mastery Sort";
            filter.onValueChanged.AddListener(_ => RefreshPool());
            sort.onValueChanged.AddListener(_ => RefreshPool());
            classes = LegacyPlayerCareerDraftRules.Original.champions.ToDictionary(hero => hero.id, hero => hero.characters);
            var filters = pool.Find("Buttons");
            marker = filters.Find("Selected");
            foreach (var graphic in marker.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            string[] categoryNames = { "NONE", "Fighters", "Master", "Assassin", "Tank", "Shooter", "Support" };
            for (int index = 0; index < categoryNames.Length; index++)
            {
                int value = index;
                categories[value] = filters.Find(categoryNames[value]);
                Bind(categories[value], $"Filter Player Career Manual Draft Role {value}", () =>
                {
                    LegacyPlayerCareerInterfaceAudio.Play(categories[value], LegacyPlayerCareerInterfaceAudio.Cue.HeroRole);
                    category = value;
                    RefreshPool();
                }).interactable = true;
            }

            foreach (var hero in LegacyPlayerCareer.Training.heroes)
            {
                int id = hero.id;
                var card = Object.Instantiate(template, cards, false);
                var button = Bind(card.Find("Bg"), $"Select Player Career Manual Draft Hero {id}", () =>
                {
                    LegacyPlayerCareerInterfaceAudio.Play(card, LegacyPlayerCareerInterfaceAudio.Cue.Hero);
                    Choose(id);
                });
                card.Find("Icon").GetComponent<Image>().sprite = art[id];
                card.Find("Level").gameObject.SetActive(true);
                card.Find("UnderstandCount").gameObject.SetActive(false);
                card.Find("Image").gameObject.SetActive(false);
                foreach (var graphic in card.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = graphic == button.targetGraphic;
                heroes.Add(id, (button, card.Find("Lock").gameObject));
            }

            var detail = panel.Find("Detail");
            detail.Find("Scroll View").gameObject.SetActive(false);
            portrait = Rect("Draft Hero Portrait", detail, new Vector2(.045f, .813f), new Vector2(.135f, .876f))
                .gameObject.AddComponent<Image>();
            portrait.raycastTarget = false;
            portrait.preserveAspect = true;
            summary = Label("Draft Hero Preview", detail, font, "", 24, new Vector2(.15f, .81f), new Vector2(.96f, .88f));
            for (int side = 0; side < 2; side++)
            {
                float top = .81f - side * .365f;
                teams[side] = Label($"Draft Team {side}", detail, font, "", 21,
                    new Vector2(.04f, top - .05f), new Vector2(.96f, top));
                teams[side].color = side == 0 ? new Color32(111, 210, 255, 255) : new Color32(255, 160, 142, 255);
                for (int slot = 0; slot < 5; slot++)
                {
                    int index = side * 5 + slot;
                    float y = top - .052f - slot * .061f;
                    var row = Rect($"Draft Comparison {index}", detail, new Vector2(.035f, y - .058f), new Vector2(.965f, y));
                    names[index] = Label("Starter", row, font, "", 19, new Vector2(.01f, 0), new Vector2(.42f, 1), TextAnchor.MiddleLeft);
                    techniques[index] = Label($"Draft Technique {index}", row, font, "", 19,
                        new Vector2(.43f, 0), new Vector2(.99f, 1), TextAnchor.MiddleRight);
                }
            }
            hint = Label("Draft Mastery Hint", detail, font, "", 19, new Vector2(.04f, .005f), new Vector2(.96f, .08f));
            Hide();
        }

        internal void Show(LegacyPlayerCareer state, bool isBan, int slot)
        {
            career = state;
            banning = isBan;
            pickSlot = slot;
            title.text = Localize("英雄选择", "Hero selection");
            details.GetComponentInChildren<Text>(true).text = Localize("禁选详情", "Draft details");
            heading.text = isBan ? Localize("禁用英雄", "Ban a hero") : Localize("选用英雄", "Pick a hero");
            confirm.GetComponentInChildren<Text>(true).text = isBan ? Localize("确认禁用", "Ban hero") : Localize("确认选用", "Pick hero");
            back.GetComponentInChildren<Text>(true).text = Localize("返回", "Back");
            teams[0].text = Localize("我方", "Your team") + " · " + state.TeamName;
            teams[1].text = Localize("对方", "Opponents") + " · " + state.ActivePracticeOpponent.name;
            var lineup = state.TeamMembers();
            var positions = LegacyPlayerCareerPreparationView.Positions;
            for (int index = 0; index < pools.Length; index++)
            {
                int lane = index % 5;
                int id = index < 5 ? lineup[lane] : state.ActivePracticeOpponent.opponents[lane].id;
                pools[index] = state.PracticeDraftPool(index / 5, lane);
                names[index].text = positions[lane] + " · " + (id == 0 ? state.PlayerNickname : state.PracticeMember(id).nickname);
                names[index].color = techniques[index].color = !isBan && index == slot ? (Color)new Color32(255, 219, 115, 255) : Color.white;
            }
            if (!isBan)
            {
                heading.text += "\n" + names[slot].text;
                var owned = state.PracticeOwnedTalents(0, slot);
                foreach (int hero in heroes.Keys)
                    matchingTalents[hero] = owned.Where(talent => state.PracticeTalentEligible(talent, hero))
                        .Select(talent => talent.DisplayName).ToArray();
            }
            heading.supportRichText = false;
            filter.ClearOptions();
            filter.AddOptions(new[] { Localize("全部", "All"), Localize("可选英雄", "Available") }
                .Concat(Enumerable.Range(0, 6).Select(i => LegacyPlayerCareerResearchView.MasteryName(5 - i))).ToList());
            if (!isBan)
                filter.AddOptions(new List<string> { Localize("匹配天赋", "Talent match"), Localize("技巧和天赋", "Skill + talent") });
            sort.ClearOptions();
            sort.AddOptions(new List<string> { Localize("默认排序", "Default"), Localize("熟练度降序", "Mastery ↓") });
            filter.SetValueWithoutNotify(0);
            sort.SetValueWithoutNotify(0);
            category = 0;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            LegacyOpeningModalBackdrop.Show(root, .55f);
            Canvas.ForceUpdateCanvases();
            var grid = cards.GetComponent<GridLayoutGroup>();
            float width = scroll.viewport.rect.width - grid.padding.horizontal;
            grid.constraintCount = Mathf.Max(1, Mathf.FloorToInt((width + grid.spacing.x) / (grid.cellSize.x + grid.spacing.x)));
            foreach (var hero in LegacyPlayerCareer.Training.heroes)
            {
                var button = heroes[hero.id].Button;
                button.interactable = state.CanLockPracticeHero(hero.id);
                var card = button.transform.parent;
                var label = card.Find("Name").GetComponent<Text>();
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 12;
                label.resizeTextMaxSize = 18;
                label.text = hero.DisplayName;
                LegacyPlayerCareerPreparationView.ShowMastery(card, Mastery(hero.id), background: button.transform);
            }
            choice = 0;
            RefreshPool();
        }

        private int Mastery(int hero) => banning ? pools.Skip(5).Max(pool => pool[hero]?.level ?? 0)
            : pools[pickSlot][hero]?.level ?? 0;

        private bool MatchesFilter(int id, bool available) => filter.value switch
        {
            0 => true,
            1 => available,
            8 => !banning && available && matchingTalents[id].Length > 0,
            9 => !banning && available && matchingTalents[id].Length > 0 && pools[pickSlot][id] != null,
            _ => Mastery(id) == 7 - filter.value
        };

        private void RefreshPool()
        {
            marker.position = categories[category].position;
            int available = 0;
            foreach (int id in heroes.Keys.OrderByDescending(id => sort.value == 1 ? Mastery(id) : 0).ThenBy(id => id))
            {
                var button = heroes[id].Button;
                var card = button.transform.parent;
                bool visible = (category == 0 || classes[id].Contains(category)) && MatchesFilter(id, button.interactable);
                card.gameObject.SetActive(visible);
                card.SetAsLastSibling();
                if (visible && button.interactable)
                    available++;
                if (!visible && id == choice)
                    choice = 0;
            }
            Choose(choice);
            if (available == 0)
                hint.text = Localize("没有可选英雄，请更换筛选条件。", "No available heroes. Change the filters.");
            LayoutRebuilder.ForceRebuildLayoutImmediate(cards);
            scroll.verticalNormalizedPosition = 1f;
        }

        internal bool Open => root.gameObject.activeSelf;
        internal int Choice => choice;
        internal bool FilterOpen => Open && (filter.template.parent.Find("Dropdown List") != null ||
            sort.template.parent.Find("Dropdown List") != null);

        internal bool TryBack()
        {
            if (!Open)
                return false;
            if (FilterOpen)
            {
                filter.Hide();
                sort.Hide();
            }
            else
                Hide();
            return true;
        }

        internal void Hide() => root.gameObject.SetActive(false);

        private void Choose(int id)
        {
            choice = id;
            foreach (var (hero, entry) in heroes)
                entry.Marker.SetActive(hero == id || !entry.Button.interactable);
            confirm.interactable = career.CanLockPracticeHero(id);
            portrait.gameObject.SetActive(id != 0);
            if (id != 0)
                portrait.sprite = heroes[id].Button.transform.parent.Find("Icon").GetComponent<Image>().sprite;
            hint.text = banning ? Localize("卡片显示对方首发的最高熟练度。", "Cards show the highest mastery among opposing starters.")
                : id == 0 ? Localize("卡片显示当前选手的熟练度。", "Cards show the current player's mastery.")
                : matchingTalents[id].Length == 0 ? Localize("没有匹配的天赋，仍可选用。", "No matching talent. You can still pick this hero.")
                : Localize("匹配天赋 · ", matchingTalents[id].Length == 1 ? "Compatible talent · " : "Compatible talents · ") +
                    string.Join(" / ", matchingTalents[id]);
            summary.text = id == 0 ? Localize("选择英雄，对比双方技巧", "Select a hero to compare skills")
                : LegacyPlayerCareer.Training.heroes.Single(hero => hero.id == id).DisplayName + " · " +
                    LegacyPlayerCareerResearchView.MasteryName(Mastery(id));
            for (int index = 0; index < pools.Length; index++)
            {
                var skill = id == 0 ? null : pools[index][id];
                techniques[index].text = id == 0 ? "—" : skill == null ? Localize("无适用技巧", "No compatible skill")
                    : $"Lv. {skill.level} · {skill.DisplayName}" + (string.IsNullOrEmpty(skill.DisplayEffect) ? "" : " · " + skill.DisplayEffect);
            }
        }

        private static Button Bind(Transform target, string name, UnityEngine.Events.UnityAction action)
        {
            var button = target.GetComponent<Button>() ?? target.gameObject.AddComponent<Button>();
            button.targetGraphic ??= target.GetComponentInChildren<Graphic>(true);
            target.name = name;
            button.onClick.AddListener(action);
            return button;
        }
    }
}
