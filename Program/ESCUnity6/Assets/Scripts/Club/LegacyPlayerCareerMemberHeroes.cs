using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Skill = ESportsClub.Club.LegacyPlayerCareerDraftRules.DraftSkill;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyPlayerCareerResearchView;

namespace ESportsClub.Club
{
    // UICareerHeroPool belongs to the selected role. Training and draft pickers always use other filters.
    internal sealed class LegacyPlayerCareerMemberHeroes
    {
        private readonly Transform panel, skills, skillTemplate, specificTitle, commonTitle, selection;
        private readonly Button manage, inspect;
        private readonly ScrollRect scroll, skillScroll;
        private readonly Dropdown filter, sort;
        private readonly Font font;
        private readonly LegacyCareerTalentWindow hint;
        private readonly LegacyPlayerCareerHeroCatalogView.HeroHint heroHint;
        private Transform hovered;
        private readonly Action closed;
        private readonly List<Transform> rows = new();
        private readonly Transform[] tabs = new Transform[7];
        private readonly Sprite[] icons = new Sprite[7];
        private readonly Dictionary<int, (Transform Root, Transform Background)> cards = new();
        private readonly Dictionary<int, Skill[]> matches = new();
        private readonly Dictionary<int, int> knowledge = new();
        private readonly List<int> visible = new();
        private readonly Dictionary<int, LegacyPlayerCareerDraftRules.Champion> champions;
        private LegacyPlayerCareerHeroCatalogView details;
        private LegacyPlayerCareerResearchView management;
        private LegacyPlayerCareer career;
        private bool self, canManage;
        private int selected, category;

        internal LegacyPlayerCareerMemberHeroes(Transform parent, Font font, Action closed)
        {
            this.font = font;
            this.closed = closed;
            panel = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/member_heroes", parent,
                "Career Member Hero Pool", font).transform;
            LegacyPlayerCareerPanelEntrance.Attach(panel.gameObject);
            foreach (var label in panel.GetComponentsInChildren<Text>(true))
                LegacyPlayerCareerHeroCatalogView.Fit(label);
            AddFooter(panel, font, "Close Career Member Heroes", Close);
            manage = BindAction(panel.Find("Buttons/BtnManager"), "Manage Career Member Skills", Manage);
            inspect = BindAction(panel.Find("Buttons/BtnDetail"), "Inspect Career Member Hero", () => Inspect(selected));
            var pool = panel.Find("Pool");
            var buttons = pool.Find("Buttons");
            selection = buttons.Find("Selected");
            foreach (var graphic in selection.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            string[] names = { "NONE", "Fighters", "Master", "Assassin", "Tank", "Shooter", "Support" };
            for (int i = 0; i < names.Length; i++)
            {
                int role = i;
                var tab = tabs[i] = buttons.Find(names[i]);
                icons[i] = tab.Find(names[i] + " (1)").GetComponent<Image>().sprite;
                BindAction(tab, "Filter Career Member Role " + role, () =>
                {
                    category = role;
                    Refresh();
                });
            }
            filter = pool.Find("Filter").GetComponent<Dropdown>();
            sort = pool.Find("Sort").GetComponent<Dropdown>();
            filter.onValueChanged.AddListener(_ => Refresh());
            sort.onValueChanged.AddListener(_ => Refresh());
            scroll = pool.Find("Heros").GetComponent<ScrollRect>();
            LegacyPlayerCareerHeroCatalogView.EnableScroll(scroll);
            heroHint = new LegacyPlayerCareerHeroCatalogView.HeroHint((RectTransform)panel, font);
            scroll.onValueChanged.AddListener(_ => heroHint.Reposition());
            var layout = scroll.content.GetComponent<GridLayoutGroup>();
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            FitContent(scroll.content);
            var template = scroll.content.Find("Item");
            template.gameObject.SetActive(false);
            champions = LegacyPlayerCareerDraftRules.Original.champions.ToDictionary(c => c.id);
            for (int i = 1; i < tabs.Length; i++)
                AddCard(template, -i);
            foreach (var hero in LegacyPlayerCareer.Training.heroes)
                AddCard(template, hero.id);
            skillScroll = panel.Find("Detail/Skills").GetComponent<ScrollRect>();
            LegacyPlayerCareerHeroCatalogView.EnableScroll(skillScroll);
            skills = skillScroll.content;
            skillTemplate = skills.Find("Item");
            specificTitle = skills.Find("Title1");
            commonTitle = skills.Find("Title2");
            skillTemplate.gameObject.SetActive(false);
            FitContent(skillScroll.content);
            hint = new LegacyCareerTalentWindow(panel, font, "Career Member Skill Tooltip");
            hint.Root.anchorMin = hint.Root.anchorMax = new Vector2(.5f, .5f);
            hint.Root.anchoredPosition = new Vector2(-112, 14);
            hint.Root.sizeDelta = new Vector2(490, 360);
            foreach (var graphic in hint.Root.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            hint.Root.Find("ContentDesc/Desc").GetComponent<Text>().supportRichText = true;
            Hide();
        }

        private static void FitContent(RectTransform content)
        {
            var fitter = content.GetComponent<ContentSizeFitter>() ?? content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        private static Button BindAction(Transform target, string name, System.Action click)
        {
            var button = target.GetComponent<Button>() ?? target.gameObject.AddComponent<Button>();
            button.targetGraphic ??= target.GetComponentInChildren<Graphic>(true);
            if (button.targetGraphic != null)
                button.targetGraphic.raycastTarget = true;
            button.name = name;
            button.interactable = true;
            button.onClick.AddListener(() => { LegacyTitleSettingsView.PlayClick(); click(); });
            return button;
        }

        private void AddCard(Transform template, int id)
        {
            var item = Object.Instantiate(template, scroll.content, false);
            var bg = item.Find("Bg");
            var button = BindAction(bg, "Choose Career Member Hero " + id, () =>
            {
                if (id == selected && id > 0) Inspect(id);
                else Select(id);
            });
            foreach (var graphic in item.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = graphic == button.targetGraphic;
            // UICareerHeroPool binds ChampionHint on the grid only. Common roles
            // have no champion, and hovering must leave the learned skills intact.
            if (id > 0)
            {
                heroHint.Bind(bg, id);
                button.gameObject.AddComponent<LegacyCareerHeroPointer>().Bind(() => { }, () => Inspect(id));
            }
            cards.Add(id, (item, bg));
        }

        internal bool IsOpen => panel.gameObject.activeInHierarchy || details?.IsOpen == true || management?.IsOpen == true;

        internal void Show(LegacyPlayerCareer state, int hero, Sprite portrait, Skill[] skillsForMember, bool player,
            bool readOnly = false)
        {
            career = state;
            self = player;
            selected = hero;
            category = 0;
            panel.Find("Detail/PlayerHead").GetComponent<Image>().sprite = portrait;
            TextAt(panel, "Bg/Title", Localize("英雄池", "Hero pool"));
            TextAt(specificTitle, "Text", Localize("英雄专属技巧", "Hero-specific skills"));
            TextAt(commonTitle, "Text", Localize("职业通用技巧", "Shared role skills"));
            TextAt(manage.transform, "Text (1)", Localize("技巧管理", "Manage skills"));
            TextAt(inspect.transform, "Text (1)", Localize("查看详情", "View details"));
            canManage = self && !readOnly && career.CanManageResearchSkills;
            manage.gameObject.SetActive(canManage);
            RefreshFooter(panel, career);
            string mastery = Localize("熟练度", "Mastery");
            filter.ClearOptions();
            filter.AddOptions(new[] { Localize("全部", "All") }.Concat(Enumerable.Range(0, 6)
                .Select(i => MasteryName(5 - i))).ToList());
            sort.ClearOptions();
            sort.AddOptions(new List<string> { Localize("默认排序", "Default"), mastery, Localize("英雄理解", "Hero knowledge") });
            filter.SetValueWithoutNotify(0);
            sort.SetValueWithoutNotify(0);
            filter.captionText.text = Localize("筛选", "Filter");
            sort.captionText.text = Localize("排序", "Sort");
            BindSkills(skillsForMember);
            Open();
        }

        private static void TextAt(Transform root, string path, string value)
        {
            var text = root.Find(path).GetComponent<Text>();
            text.text = value;
            text.raycastTarget = false;
        }

        // Negative keys are the six common role cards, never champion IDs or saved skill indexes.
        private void BindSkills(Skill[] source)
        {
            foreach (int id in cards.Keys)
            {
                matches[id] = source.Where(skill => id < 0
                    ? skill.hero == 0 && skill.character == -id
                    : LegacyPlayerCareer.ResearchSkillFits(skill, champions[id]))
                    .OrderByDescending(skill => skill.level).ToArray();
                knowledge[id] = self ? career.ResearchUnderstanding(Math.Max(id, 0), Math.Max(-id, 0)) : 0;
                var item = cards[id];
                BindCard(item.Root, item.Background, id);
            }
        }

        private int Tier(int id) => id > 0 && matches[id].Length > 0 ? matches[id][0].level : 0;

        private void BindCard(Transform item, Transform background, int id)
        {
            var hero = id > 0 ? Array.Find(LegacyPlayerCareer.Training.heroes, h => h.id == id) : null;
            var role = id < 0 ? Array.Find(LegacyPlayerCareer.ResearchRules.roles, r => r.character == -id) : null;
            TextAt(item, "Name", hero != null ? hero.DisplayName : role.DisplayName);
            TextAt(item, "Level", MasteryName(Tier(id)));
            TextAt(item, "UnderstandCount", knowledge[id].ToString());
            var icon = item.Find("Icon").GetComponent<Image>();
            icon.sprite = hero != null ? Resources.Load<Sprite>(hero.portrait) : icons[-id];
            icon.preserveAspect = true;
            foreach (var image in background.GetComponentsInChildren<Image>(true))
                TintTier(image, Tier(id));
        }

        private void Open()
        {
            panel.SetAsLastSibling();
            panel.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            var grid = scroll.content.GetComponent<GridLayoutGroup>();
            grid.constraintCount = Mathf.Max(1, Mathf.FloorToInt(
                (scroll.viewport.rect.width - grid.padding.horizontal + grid.spacing.x) / (grid.cellSize.x + grid.spacing.x)));
            Refresh();
        }

        private void Refresh()
        {
            selection.position = tabs[category].position;
            visible.Clear();
            for (int i = 1; i < tabs.Length; i++)
                if (category == 0 || category == i)
                    visible.Add(-i);

            var choices = cards.Keys.Where(id => id > 0 &&
                (category == 0 || champions[id].characters.Contains(category)) &&
                (filter.value == 0 || Tier(id) == 6 - filter.value));
            visible.AddRange(sort.value switch
            {
                1 => choices.OrderByDescending(Tier).ThenBy(id => id),
                2 => choices.OrderByDescending(id => knowledge[id]).ThenBy(id => id),
                _ => choices.OrderBy(id => id)
            });
            foreach (var item in cards.Values)
                item.Root.gameObject.SetActive(false);
            foreach (int id in visible)
            {
                var card = cards[id].Root;
                card.SetAsLastSibling();
                card.gameObject.SetActive(true);
            }
            Select(visible.Contains(selected) ? selected : visible[0]);
            scroll.StopMovement();
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            var grid = scroll.content.GetComponent<GridLayoutGroup>();
            int row = visible.IndexOf(selected) / grid.constraintCount;
            float overflow = scroll.content.rect.height - scroll.viewport.rect.height;
            scroll.verticalNormalizedPosition = overflow <= 0 ? 1f :
                1f - Mathf.Clamp01(row * (grid.cellSize.y + grid.spacing.y) / overflow);
        }

        private void Select(int id)
        {
            ClearHint();
            selected = id;
            foreach (int key in visible)
                cards[key].Root.Find("Select").gameObject.SetActive(id == key);
            var target = panel.Find("Detail/Hero");
            BindCard(target, target.Find("Bg"), id);
            inspect.gameObject.SetActive(id > 0);
            int count = 0;
            Group(specificTitle, true);
            Group(commonTitle, false);
            for (int i = count; i < rows.Count; i++)
                rows[i].gameObject.SetActive(false);
            LayoutRebuilder.ForceRebuildLayoutImmediate(skillScroll.content);
            skillScroll.StopMovement();
            skillScroll.verticalNormalizedPosition = 1;

            void Group(Transform heading, bool specific)
            {
                heading.gameObject.SetActive(false);
                foreach (var skill in matches[id].Where(item => (item.hero > 0) == specific))
                {
                    if (!heading.gameObject.activeSelf)
                    {
                        heading.SetAsLastSibling();
                        heading.gameObject.SetActive(true);
                    }
                    if (count == rows.Count)
                    {
                        var item = Object.Instantiate(skillTemplate, skills, false);
                        var surface = item.GetComponent<Image>() ?? item.gameObject.AddComponent<Image>();
                        surface.color = Color.clear;
                        surface.raycastTarget = true;
                        item.gameObject.AddComponent<LegacyCareerHeroPointer>();
                        rows.Add(item);
                    }
                    var row = rows[count++];
                    row.name = "Career Member Skill " + skill.index;
                    row.SetAsLastSibling();
                    row.gameObject.SetActive(true);
                    DrawSkill(row, skill.id, skill.effect, skill.level, skill.hero, skill.character, skill.DisplayName, icons);
                    row.GetComponent<LegacyCareerHeroPointer>().BindPreview(() =>
                    {
                        hovered = row;
                        hint.Root.SetAsLastSibling();
                        ShowSkillHint(hint, skill);
                    }, () =>
                    {
                        if (hovered == row)
                            ClearHint();
                    });
                }
            }
        }

        private void ClearHint()
        {
            hovered = null;
            hint.Root.gameObject.SetActive(false);
        }

        private void Inspect(int id)
        {
            if (id <= 0 || !visible.Contains(id) || !panel.gameObject.activeInHierarchy)
                return;
            if (id != selected) Select(id);
            details ??= new LegacyPlayerCareerHeroCatalogView(panel.parent, font, Open);
            panel.gameObject.SetActive(false);
            details.ShowPickerDetails(visible.Where(key => key > 0).ToList(), id);
        }

        private void Manage()
        {
            if (!canManage || !career.CanManageResearchSkills || !panel.gameObject.activeInHierarchy)
                return;
            management ??= new LegacyPlayerCareerResearchView(panel.parent, font, () =>
            {
                BindSkills(career.TeamMemberSkills(0));
                Open();
            });
            panel.gameObject.SetActive(false);
            management.ShowManage(career);
        }

        internal void UpdateShortcuts()
        {
            if (details?.IsOpen == true)
                details.UpdateShortcuts();
            else if (management?.IsOpen == true)
                management.UpdateShortcuts();
            else if (manage.gameObject.activeInHierarchy && Input.GetKeyDown(KeyCode.Return) &&
                !LegacyPlayerCareerTrainingHeroes.UsingDropdown(filter) &&
                !LegacyPlayerCareerTrainingHeroes.UsingDropdown(sort) &&
                !LegacyPlayerCareerTrainingHeroes.HasButtonFocus(panel))
                Manage();
        }

        internal void Back()
        {
            if (details?.TryBack() == true || management?.TryBack() == true)
                return;
            foreach (var dropdown in new[] { filter, sort })
            {
                if (dropdown.transform.Find("Dropdown List") == null) continue;
                dropdown.Hide();
                return;
            }
            Close();
        }

        private void Close()
        {
            Hide();
            closed();
        }

        internal void Hide()
        {
            ClearHint();
            details?.Hide();
            management?.Hide();
            panel.gameObject.SetActive(false);
        }
    }
}
