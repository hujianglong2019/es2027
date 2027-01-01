using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyPlayerCareer;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerResearchView
    {
        private enum Stage { Hero, Level, Type, Effect, Preview }

        private readonly Transform research, result, manage, confirmation, chosenTargetSlot;
        private readonly RectTransform layer;
        private readonly Sprite[] activeTabArt;
        private RawImage office;
        private readonly Transform[] panels;
        private readonly Button[] tabs;
        private readonly Sprite[] roleIcons;
        private readonly Button next, start, forget, select;
        private readonly Button inspect, openSkills;
        private readonly ScrollRect heroScroll;
        private readonly LegacyPlayerCareerHeroCatalogView.HeroHint heroHint;
        private readonly LegacyCareerHeroHover slotHover;
        private readonly Dropdown masteryFilter, heroSort;
        private readonly RectTransform roleSelection;
        private readonly RectTransform[] roleFilters;
        private readonly List<int> visibleHeroes = new();
        private LegacyPlayerCareerHeroCatalogView details;
        private int previewHero, returnedFrame = -1;
        private readonly ScrollRect resultScroll, learnedScroll;
        private readonly RowList heroes, levels, attacks, effects, learned, improvements;
        private readonly Text notice;
        private readonly Action closed, refreshCaptions;
        private LegacyCareerTalentWindow learnedHint;
        private readonly Sprite knowledgeIcon;
        private bool manageFromResearch;
        private LegacyPlayerCareer career;
        private Stage stage;
        private int hero, character, level, attack, effect, selected, selectHero, category;
        private int draftSlot = -1;
        private ThirdEveningReward ladderReward;
        private Action resumeGoals;

        internal LegacyPlayerCareerResearchView(Transform parent, Font font, Action closed)
        {
            this.closed = closed;
            layer = LegacyOpeningScheduleView.Rect("Player Career Research Layer", parent, Vector2.zero, Vector2.one);
            parent = layer;
            research = Load("research", "Original Player Career Research", parent, font);
            result = Load("result", "Original Player Career Research Result", parent, font);
            manage = Load("manage", "Original Player Career Skill Manage", parent, font);
            confirmation = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Room/dialogue", parent,
                "Original Player Career Forget Skill Confirmation", font).transform;

            panels = new[] { Child(research, "HeroPanel"), Child(research, "LevelPanel"), Child(research, "TypePanel"),
                Child(research, "EffectPanel"), Child(research, "PreviewPanel") };
            knowledgeIcon = panels[1].Find("Image").GetComponent<Image>().sprite;
            string[] names = { "Hero", "Level", "Type", "Effect", "Preview" };
            string[] labels = { "研究对象", "熟练度", "技巧类型", "技巧效果", "总览" };
            tabs = names.Select((name, index) => Bind(research, "Top/Btn" + name, $"Open Player Career Research {name}", labels[index],
                () => ShowStage((Stage)index))).ToArray();
            activeTabArt = tabs.Select(tab => tab.spriteState.disabledSprite).ToArray();
            next = Bind(research, "Bottom/BtnNext", "Next Player Career Research Step", "下一步",
                () => ShowStage(stage + 1));
            start = Bind(research, "Bottom/BtnStart", "Start Player Career Research", "开始研发", StartResearch);
            openSkills = CopyControl(next, "Manage Player Career Research Skills", "技巧管理", -255f, OpenManageFromResearch);
            openSkills.transform.Find("Image").GetComponent<Image>().sprite =
                result.Find("Bottom/BtnManage/Image").GetComponent<Image>().sprite;
            AddFooter(research, font, "Close Player Career Research", Close);
            AddFooter(result, font, null, null);
            AddFooter(manage, font, "Close Player Career Skill Manage", BackFromManagement);
            notice = MakeNotice(font, research);
            LegacyPlayerCareerHeroCatalogView.Fit(notice);

            heroes = new RowList(panels[0].Find("Pool/Heros/Viewport/Content/Item"));
            levels = new RowList(panels[1].Find("Levels/Item"), new Vector2(214, 0));
            attacks = new RowList(panels[2].Find("Levels/Item"), new Vector2(185, 0));
            effects = new RowList(panels[3].Find("Scroll View/Viewport/Content/Item"), new Vector2(0, -86));
            heroScroll = ConfigureScroll(panels[0].Find("Pool/Heros"), heroes.Parent);
            heroHint = new LegacyPlayerCareerHeroCatalogView.HeroHint((RectTransform)research, font);
            heroScroll.onValueChanged.AddListener(_ => heroHint.Reposition());
            ConfigureScroll(panels[3].Find("Scroll View"), effects.Parent);
            ConfigureHeroGrid(panels[0].Find("Pool/Heros"), heroes.Parent);
            var filters = panels[0].Find("Pool/Buttons");
            roleSelection = (RectTransform)filters.Find("Selected");
            foreach (var image in roleSelection.GetComponentsInChildren<Graphic>(true))
                image.raycastTarget = false;
            roleFilters = OriginalRoleNames.Select(role => (RectTransform)filters.Find(role)).ToArray();
            roleIcons = OriginalRoleNames.Select(role => filters.Find($"{role}/{role} (1)").GetComponent<Image>().sprite).ToArray();
            for (int index = 0; index < OriginalRoleNames.Length; index++)
            {
                int filter = index;
                Bind(filters, OriginalRoleNames[filter], $"Filter Player Career Research Role {filter}", null, () =>
                {
                    category = filter;
                    RefreshHeroOrder();
                });
            }
            masteryFilter = panels[0].Find("Pool/Filter").GetComponent<Dropdown>();
            heroSort = panels[0].Find("Pool/Sort").GetComponent<Dropdown>();
            masteryFilter.onValueChanged.AddListener(_ => RefreshHeroOrder());
            heroSort.onValueChanged.AddListener(_ => RefreshHeroOrder());
            inspect = Bind(panels[0], "BtnDetail", "Inspect Player Career Research Hero", "查看详情",
                () => InspectHero(previewHero));
            // The original shortcut would overlap the migrated Back and Manage buttons.
            ((RectTransform)inspect.transform).anchoredPosition = new Vector2(-765, 51);
            LegacyPlayerCareerHeroCatalogView.Fit(inspect.GetComponentInChildren<Text>(true));
            chosenTargetSlot = Child(panels[0], "Selected/Slot");
            Bind(chosenTargetSlot, "", "Clear Player Career Research Target", null, () => ChooseTarget(0, 0));
            slotHover = chosenTargetSlot.gameObject.AddComponent<LegacyCareerHeroHover>();
            slotHover.enabled = false;
            Set(panels[1], "TextUnderstand", true);
            Label(panels[1], "TextUnderstand", "当前理解");
            Set(panels[2], "Deail", false);
            Set(panels[3], "Deail", false);

            resultScroll = ConfigureScroll(result.Find("Scroll View"), (RectTransform)result.Find("Scroll View/Viewport/Content"));
            improvements = new RowList(resultScroll.content.Find("LevelUps/Item"));
            Bind(result, "Bottom/BtnManage", "Manage Player Career Research Result", "技巧管理", ManageReceipt);
            Bind(result, "Bottom/BtnContinue", "Continue Player Career Research", "继续研发", ContinueReceipt);
            Bind(result, "Bottom/BtnEsc", "Confirm Player Career Research Result", "确定", Close);

            learned = new RowList(manage.Find("Scroll View/Viewport/Content/Item"), new Vector2(0, -112));
            learnedScroll = ConfigureScroll(manage.Find("Scroll View"), learned.Parent);
            forget = Bind(manage, "Bottom/BtnForget", "Forget Selected Player Career Skill", "遗忘", OpenConfirmation);
            select = CopyControl(forget, "Equip Selected Player Career Skill", "确定", 0, EquipSkill);
            select.transform.Find("Image").GetComponent<Image>().sprite = next.transform.Find("Image").GetComponent<Image>().sprite;
            Label(manage, "Top/ForgetTitle/Title", "技巧管理");
            Label(manage, "Top/SelectTitle/Title", "选择技巧");

            var options = confirmation.Find("DialogueOptionsGroup/Options");
            var option = options.Find("Option");
            var cancel = Object.Instantiate(option, options, false);
            Bind(options, option.name, "Confirm Forget Player Career Skill", "确定", ForgetSkill);
            Bind(options, cancel.name, "Cancel Forget Player Career Skill", "取消", CancelConfirmation);
            option.gameObject.SetActive(true);
            cancel.gameObject.SetActive(true);
            Set(confirmation, "SubtitlesGroup/Portrait", false);
            Set(confirmation, "SubtitlesGroup/NameBG", false);
            Set(confirmation, "SubtitlesGroup/WaitInput", false);
            Label(confirmation, "SubtitlesGroup/Speech", "确定要遗忘这项技巧吗？");
            foreach (var panel in new[] { research, result, manage, confirmation })
                refreshCaptions += LegacyTitleGameSettings.BindCaptions(panel.gameObject);
            Hide();
        }

        internal bool IsOpen => details?.IsOpen == true || research.gameObject.activeInHierarchy || result.gameObject.activeInHierarchy ||
            manage.gameObject.activeInHierarchy || confirmation.gameObject.activeInHierarchy;

        internal void ShowResearch(LegacyPlayerCareer state)
        {
            ladderReward = null;
            resumeGoals = null;
            BeginResearch(state);
        }

        internal void ShowReward(LegacyPlayerCareer state, ThirdEveningReward reward, Action returnToGoals)
        {
            if (!state.CanResearchLadderReward(reward))
                return;
            ladderReward = reward;
            resumeGoals = returnToGoals;
            BeginResearch(state);
        }

        // Lessons use the same target cards and selectors as evening research. The original
        // adds and removes 500 knowledge temporarily. Keep it outside the player's ledger.
        private bool teaching;
        internal Button LessonNext => next;

        internal Button ShowLesson(LegacyPlayerCareer state, int line)
        {
            BeginResearch(state, line);
            openSkills.gameObject.SetActive(false);
            string part = line switch
            {
                4 => "Hero " + Training.heroes[0].id,
                8 => "Level 1",
                13 => "Attack " + career.ResearchAttacks(hero, 0).First().id,
                16 => "Effect " + FirstLessonEffect(),
                _ => null
            };
            return part == null ? null : research.GetComponentsInChildren<Button>()
                .First(item => item.name == "Select Player Career Research " + part);
        }

        private int FirstLessonEffect()
        {
            int type = ResearchRules.attacks.First(item => item.id == attack).type;
            return OrderedEffects(type, 0).First(item => EffectOrder(item, type) < 2).id;
        }

        private IEnumerable<ResearchEffect> OrderedEffects(int type, int preferred) =>
            ResearchRules.effects.Where(option => career.ResearchEffectUnlocked(option.id))
                .OrderBy(option => option.id == preferred && EffectOrder(option, type) < 2 ? -1 : EffectOrder(option, type))
                .ThenBy(option => option.id);

        private int ShownKnowledge(int id, int role) => career.ResearchUnderstanding(id, role) +
            (teaching && id == Training.heroes[0].id ? Training.tutorialUnderstanding : 0);

        private void BeginResearch(LegacyPlayerCareer state, int lesson = -1)
        {
            teaching = lesson >= 4;
            career = state;
            manageFromResearch = false;
            hero = character = level = attack = effect = category = 0;
            if (!teaching && career.PendingResearch.HasValue)
            {
                ShowReceipt();
                return;
            }
            if (!teaching && !career.CanOpenResearch)
                return;
            if (!teaching && career.ResearchDraftSkills.Count >= career.ResearchCapacity)
            {
                OpenManageFromResearch();
                return;
            }
            Activate(research);
            ResetHeroFilters();
            string[] labels = English ? new[] { "Hero", "Level", "Type", "Skill effect", "Preview" }
                : new[] { "英雄选择", "等级选择", "类型选择", "英雄技巧效果", "预览" };
            for (int i = 0; i < tabs.Length; i++)
                tabs[i].GetComponentInChildren<Text>(true).text = labels[i];
            Label(panels[0], "Selected/Title", Localize("英雄选择", "Hero selection"));
            Label(panels[1], "Text", Localize("选择要研发的技巧等级", "Choose a skill level"));
            Label(panels[2], "Text", Localize("选择要研发的技巧类型", "Choose a skill type"));
            Label(panels[3], "Text", Localize("选择要研发的技巧效果", "Choose a skill effect"));
            Label(panels[4], "Text", Localize("确认研发这项技巧吗？", "Research this skill?"));
            heroScroll.StopMovement();
            heroes.Parent.anchoredPosition = Vector2.zero;
            if (ladderReward is { kind: ThirdEveningRewardKind.HeroUnderstanding })
                character = category = ladderReward.character;
            if (!teaching)
            {
                ShowStage(character == 0 ? Stage.Hero : Stage.Level);
                return;
            }

            // Reconstruct the example from the original twenty saved dialogue indices.
            if (lesson >= 5) hero = Training.heroes[0].id;
            if (lesson >= 9) level = 1;
            if (lesson >= 14) attack = career.ResearchAttacks(hero, 0).First().id;
            if (lesson >= 17) effect = FirstLessonEffect();
            ShowStage(lesson switch
            {
                4 => Stage.Hero,
                <= 8 => Stage.Level,
                <= 13 => Stage.Type,
                <= 16 => Stage.Effect,
                _ => Stage.Preview
            });
        }

        internal void ShowManage(LegacyPlayerCareer state)
        {
            ladderReward = null;
            resumeGoals = null;
            career = state;
            manageFromResearch = false;
            if (career.PendingResearch.HasValue)
            {
                ShowReceipt();
                return;
            }
            ShowManagement(0);
        }

        internal void ShowSelect(LegacyPlayerCareer state, int heroId, int equippedIndex, int slot = -1)
        {
            ladderReward = null;
            resumeGoals = null;
            career = state;
            manageFromResearch = false;
            ShowManagement(heroId, equippedIndex, slot);
        }

        internal bool TryConfirm()
        {
            if (details?.IsOpen == true)
                return true;
            if (manage.gameObject.activeInHierarchy && select.gameObject.activeInHierarchy)
            {
                if (select.IsInteractable() && !LegacyPlayerCareerTrainingHeroes.HasButtonFocus(manage))
                    select.onClick.Invoke();
                return true;
            }
            if (!research.gameObject.activeInHierarchy)
                return false;
            if (Input.GetKeyDown(KeyCode.Return) && (Time.frameCount == returnedFrame ||
                LegacyPlayerCareerTrainingHeroes.HasButtonFocus(research) || (stage == Stage.Hero &&
                    (LegacyPlayerCareerTrainingHeroes.UsingDropdown(masteryFilter) ||
                     LegacyPlayerCareerTrainingHeroes.UsingDropdown(heroSort)))))
                return true;
            var control = stage == Stage.Preview ? start : next;
            if (control.gameObject.activeInHierarchy && control.IsInteractable())
                control.onClick.Invoke();
            return true;
        }

        internal void UpdateShortcuts()
        {
            if (details?.IsOpen == true)
            {
                details.UpdateShortcuts();
                return;
            }
            if (manage.gameObject.activeInHierarchy && forget.gameObject.activeInHierarchy &&
                forget.IsInteractable() && Input.GetKeyDown(KeyCode.D))
            {
                forget.onClick.Invoke();
                return;
            }
            if (research.gameObject.activeInHierarchy && Input.GetKeyDown(KeyCode.Space) &&
                !LegacyPlayerCareerTrainingHeroes.UsingDropdown(masteryFilter) &&
                !LegacyPlayerCareerTrainingHeroes.UsingDropdown(heroSort))
            {
                openSkills.onClick.Invoke();
                return;
            }
            if (!result.gameObject.activeInHierarchy)
                return;
            if (Input.GetKeyDown(KeyCode.Space))
                ManageReceipt();
            else if (Input.GetKeyDown(KeyCode.A))
                ContinueReceipt();
        }

        internal bool TryBack()
        {
            if (details?.TryBack() == true)
                return true;
            if (panels[0].gameObject.activeInHierarchy)
                foreach (var menu in new[] { masteryFilter, heroSort })
                    if (menu.transform.Find("Dropdown List") != null)
                    {
                        menu.Hide();
                        return true;
                    }
            if (confirmation.gameObject.activeSelf)
                CancelConfirmation();
            else if (manage.gameObject.activeSelf)
                BackFromManagement();
            else if (IsOpen)
                Close();
            else
                return false;
            return true;
        }

        internal void Hide()
        {
            HidePanels();
            layer.gameObject.SetActive(false);
            if (office != null)
                office.gameObject.SetActive(false);
        }

        private void HidePanels()
        {
            details?.Hide();
            foreach (var panel in new[] { research, result, manage, confirmation })
                panel.gameObject.SetActive(false);
        }

        private void ShowStage(Stage requested)
        {
            if ((int)requested >= panels.Length || !StageAvailable(requested))
                return;
            stage = requested;
            for (int index = 0; index < panels.Length; index++)
                panels[index].gameObject.SetActive((Stage)index == stage);
            switch (stage)
            {
                case Stage.Hero:
                    RefreshHeroes();
                    break;
                case Stage.Level:
                    RefreshLevels();
                    levels.Layout();
                    break;
                case Stage.Type:
                    RefreshAttacks();
                    attacks.Layout();
                    break;
                case Stage.Effect:
                    RefreshEffects();
                    break;
                case Stage.Preview:
                    RefreshPreview();
                    break;
            }
            RefreshNavigation();
        }

        private bool StageAvailable(Stage candidate) => candidate switch
        {
            Stage.Hero => true,
            Stage.Level => hero != 0 || character != 0,
            Stage.Type => level > 0,
            Stage.Effect => attack > 0,
            Stage.Preview => effect > 0,
            _ => false
        };

        private void RefreshNavigation()
        {
            for (int index = 0; index < tabs.Length; index++)
            {
                // The original disabled sprite means "current", not "locked". Locked tabs keep the grey art under their covers.
                var tab = tabs[index];
                bool current = (Stage)index == stage;
                var art = tab.spriteState;
                art.disabledSprite = current ? activeTabArt[index] : null;
                tab.spriteState = art;
                tab.interactable = !current && StageAvailable((Stage)index);
            }
            foreach (var (cover, index) in new[] { ("Level", 1), ("Type", 2), ("Effect", 3), ("Preview", 4) })
                Set(research, "Top/Cover" + cover, !StageAvailable((Stage)index));
            next.gameObject.SetActive(stage != Stage.Preview);
            next.interactable = StageAvailable(stage + 1);
            start.gameObject.SetActive(stage == Stage.Preview);
            if (teaching)
            {
                start.interactable = false;
                start.GetComponentInChildren<Text>(true).text = Localize("确定", "Confirm");
                notice.text = "";
                return;
            }
            string block = stage == Stage.Preview ? career.ResearchBlock(hero, character, level, attack, effect) : null;
            start.interactable = stage == Stage.Preview && block == null;
            notice.text = block ?? (stage == Stage.Preview ? LegacyTitleGameSettings.Localize(
                $"消耗 {ResearchSkillCost(level)} 理解", $"Costs {ResearchSkillCost(level)} knowledge") : "");
            if (stage != Stage.Preview && ladderReward is { kind: ThirdEveningRewardKind.SkillEffect } &&
                (effect == 0 || effect == ladderReward.itemId))
                notice.text = LegacyTitleGameSettings.Localize($"天梯奖励 · {ladderReward.Description}",
                    $"Ladder reward · {ladderReward.Description}");
        }

        private void ResetHeroFilters()
        {
            Configure(masteryFilter, Localize("筛选", "Filter"), new[] { Localize("全部", "All") }
                .Concat(LegacyMobaEnglish.LevelNames(MasteryNames).Reverse()).ToList());
            Configure(heroSort, Localize("排序", "Sort"), new List<string>
            {
                Localize("默认排序", "Default"), Localize("按熟练度排序", "By mastery"),
                Localize("按理解排序", "By knowledge")
            });

            static void Configure(Dropdown menu, string title, List<string> labels)
            {
                menu.ClearOptions();
                menu.AddOptions(labels);
                menu.SetValueWithoutNotify(0);
                menu.captionText.text = title;
                LegacyPlayerCareerHeroCatalogView.Fit(menu.captionText);
                LegacyPlayerCareerHeroCatalogView.Fit(menu.itemText);
            }
        }

        private void RefreshHeroOrder()
        {
            RefreshHeroes();
            heroScroll.StopMovement();
            heroes.Parent.anchoredPosition = Vector2.zero;
        }

        private void RefreshHeroes()
        {
            roleSelection.gameObject.SetActive(true);
            roleSelection.anchoredPosition = roleFilters[category].anchoredPosition;
            // UICareerChampionScroll disables only the current role. The prefab starts with All disabled.
            for (int i = 0; i < roleFilters.Length; i++)
                roleFilters[i].GetComponent<Button>().interactable = i != category;
            heroes.Clear();
            visibleHeroes.Clear();
            foreach (var role in ResearchRules.roles.Where(row => category == 0 || row.character == category))
                AddTarget(0, role.character);
            // UICareerChampionScroll keeps class-wide research above the filtered hero list.
            var options = Training.heroes.Where(option => category == 0 ||
                Champion(option.id).characters.Contains(category)).Select(option => option.id);
            int tier = 6 - masteryFilter.value;
            if (masteryFilter.value > 0)
                options = options.Where(id => career.ResearchHeroSkillLevel(id) == tier);
            var ordered = heroSort.value switch
            {
                1 => options.OrderByDescending(career.ResearchHeroSkillLevel).ThenBy(id => id),
                2 => options.OrderByDescending(career.HeroUnderstanding).ThenBy(id => id),
                _ => options.OrderBy(id => id)
            };
            foreach (int id in ordered)
                AddTarget(id, 0);

            var card = Child(chosenTargetSlot, "Item");
            bool hasTarget = hero > 0 || character > 0;
            // UICareerChampionItem supplies a champion only for a specific hero. The
            // selected slot survives a change to class-wide research or an empty choice.
            if (hero > 0)
                slotHover.Bind(heroHint, hero);
            slotHover.enabled = hero > 0;
            card.gameObject.SetActive(hasTarget);
            Set(chosenTargetSlot, "Empty", !hasTarget);
            if (hasTarget)
                BindTarget(card.Find("Bg"), hero, character, null, null);
            heroes.Layout();
            inspect.GetComponentInChildren<Text>(true).text = LegacyTitleGameSettings.Localize("查看详情", "View details");
            FocusHero(visibleHeroes.Contains(hero) ? hero : 0);

            void AddTarget(int heroId, int role)
            {
                string id = heroId > 0 ? $"Hero {heroId}" : $"Class {role}";
                var row = heroes.Add();
                Bind(row, "", "Select Player Career Research " + id, null, () => ChooseTarget(heroId, role));
                if (heroId > 0)
                {
                    visibleHeroes.Add(heroId);
                    heroHint.Bind(row, heroId);
                }
                row.gameObject.AddComponent<LegacyCareerHeroPointer>().Bind(() => FocusHero(heroId), () => InspectHero(heroId));
                BindTarget(row, heroId, role, null, ShownKnowledge(heroId, role));
                Set(row, "Select", hero == heroId && character == role);
            }
        }

        private void FocusHero(int id)
        {
            previewHero = id;
            inspect.gameObject.SetActive(id > 0);
        }

        private void InspectHero(int id)
        {
            if (!panels[0].gameObject.activeInHierarchy || !visibleHeroes.Contains(id))
                return;
            details ??= new LegacyPlayerCareerHeroCatalogView(research.parent, notice.font, () =>
            {
                returnedFrame = Time.frameCount;
                research.gameObject.SetActive(true);
            });
            heroScroll.StopMovement();
            research.gameObject.SetActive(false);
            details.ShowPickerDetails(visibleHeroes, id);
        }

        private void ChooseTarget(int heroId, int selectedClass)
        {
            if (hero == heroId && character == selectedClass)
                return;
            (hero, character, level, attack, effect) = (heroId, selectedClass, 0, 0, 0);
            RefreshHeroes();
            RefreshNavigation();
        }

        private void RefreshLevels()
        {
            levels.Clear();
            int available = ShownKnowledge(hero, character);
            Label(panels[1], "TextUnderstand", hero == 0 ? Localize("职业理解", "Class knowledge") :
                Localize("英雄理解", "Hero knowledge"));
            Label(panels[1], "UnderstandAmount", available.ToString());
            for (int value = 1; value <= (hero > 0 ? 5 : 3); value++)
            {
                int stars = value;
                int cost = ResearchSkillCost(stars);
                int required = ResearchRoleLevelRequired(stars);
                var requirements = new List<string>();
                if (available < cost)
                    requirements.Add(Localize("理解不足", "Not enough knowledge"));
                if (career.SettledMemberLevel(0) < required)
                    requirements.Add(Localize($"需要选手达到 Lv.{required}", $"Requires player Lv.{required}"));
                if (!career.ResearchLevelUnlocked(hero, character, stars))
                    requirements.Add(LockedLevelHint(stars));
                string warning = string.Join("\n", requirements);
                var row = levels.Add();
                var button = Bind(row, "Content", $"Select Player Career Research Level {stars}", null, () =>
                {
                    level = stars;
                    RefreshLevels();
                    levels.Layout();
                    RefreshNavigation();
                });
                button.interactable = warning.Length == 0;
                BindTarget(button.transform, hero, character, stars, cost);
                var price = button.transform.Find("UnderstandCount").GetComponent<Text>();
                price.color = available < cost ? new Color32(241, 67, 67, 255) : new Color32(127, 241, 15, 255);
                price.verticalOverflow = VerticalWrapMode.Overflow;
                price.horizontalOverflow = HorizontalWrapMode.Overflow;
                Set(button.transform, "Select", level == stars);
                Set(row, "Lock", warning.Length > 0);
                Set(row, "Warning", warning.Length > 0);
                Label(row, "Warning", warning);
                LegacyPlayerCareerHeroCatalogView.Fit(row.Find("Warning").GetComponent<Text>());
            }
        }

        private string LockedLevelHint(int stars)
        {
            // Ladder knowledge is currency. The level itself comes from a friendly first win.
            var source = career.EveningOpponents.FirstOrDefault(team => team.rewards.Any(reward =>
                reward.kind == ThirdEveningRewardKind.UnlockSkillLevel && reward.level == stars &&
                reward.common == (hero == 0) && (hero == 0 ? reward.character == character :
                    Champion(hero).characters.Contains(reward.character))));
            return source == null ? Localize("尚未解锁", "Locked") :
                Localize($"友谊赛首次战胜\n{source.name} 解锁", $"First friendly win vs.\n{source.name}");
        }

        private void RefreshAttacks()
        {
            attacks.Clear();
            var options = career.ResearchAttacks(hero, character).ToArray();
            var panel = panels[2];
            var detail = (RectTransform)Child(panel, "Deail");
            // Keep the original tooltip clear of the cards even for multi-role champions.
            float edge = options.Length * 185f / 2 + 12f;
            detail.anchoredPosition = edge <= 600f ? new Vector2(edge, 152f) : new Vector2(-detail.rect.width / 2, -145f);
            RectTransform owner = null;
            void Restore()
            {
                owner = null;
                var chosen = options.FirstOrDefault(item => item.id == attack);
                ShowDetail(panel, chosen?.DisplayName, chosen?.DisplayDescription);
            }
            foreach (var available in options)
            {
                var row = attacks.Add();
                Bind(row, "", $"Select Player Career Research Attack {available.id}", null, () =>
                {
                    if (attack != available.id)
                    {
                        effect = 0;
                        panels[3].Find("Scroll View").GetComponent<ScrollRect>().StopMovement();
                        effects.Parent.anchoredPosition = Vector2.zero;
                    }
                    attack = available.id;
                    attacks.MarkSelection(row, "Content/Select");
                    Restore();
                    RefreshNavigation();
                });
                row.gameObject.AddComponent<LegacyCareerHeroPointer>().BindPreview(() =>
                {
                    owner = row;
                    ShowDetail(panel, available.DisplayName, available.DisplayDescription);
                }, () => { if (owner == row) Restore(); });
                Label(row, "Content/Name", available.DisplayName);
                LegacyPlayerCareerHeroCatalogView.Fit(Child(row, "Content/Name").GetComponent<Text>());
                Set(row, "Content/Level", false);
                Set(row, "Content/UnderstandCount", false);
                Set(row, "Content/Select", attack == available.id);
                Icon(row, "Content/Icon", available.icon);
            }
            Restore();
        }

        private void RefreshEffects()
        {
            effects.Clear();
            int type = ResearchRules.attacks.Single(item => item.id == attack).type;
            var panel = panels[3];
            ((RectTransform)Child(panel, "Deail")).anchoredPosition = new Vector2(266, 206);
            RectTransform owner = null;
            void Restore()
            {
                owner = null;
                var chosen = ResearchRules.effects.FirstOrDefault(item => item.id == effect);
                ShowDetail(panel, chosen?.DisplayName, chosen == null ? null : EffectDescription(chosen, type));
            }
            int preferred = ladderReward is { kind: ThirdEveningRewardKind.SkillEffect } ? ladderReward.itemId : 0;
            RectTransform selectedRow = null;
            foreach (var available in OrderedEffects(type, preferred))
            {
                var row = effects.Add();
                bool allowed = EffectOrder(available, type) < 2;
                var button = Bind(row, "", $"Select Player Career Research Effect {available.id}", available.DisplayName, () =>
                {
                    if (!allowed)
                        return;
                    effect = available.id;
                    effects.MarkSelection(row, "Selected");
                    Restore();
                    RefreshNavigation();
                });
                // UICareerResearchEffectPanel.ShowDetail also inspects disabled rows.
                row.gameObject.AddComponent<LegacyCareerHeroPointer>().BindPreview(() =>
                {
                    owner = row;
                    ShowDetail(panel, available.DisplayName, EffectDescription(available, type));
                }, () => { if (owner == row) Restore(); });
                if (allowed && effect == 0 && available.id == preferred)
                    effect = available.id;
                if (effect == available.id)
                    selectedRow = row;
                button.interactable = allowed;
                Set(row, "Disable", !allowed);
                Set(row, "Selected", effect == available.id);
            }
            effects.Layout();
            var scroll = panel.Find("Scroll View").GetComponent<ScrollRect>();
            scroll.StopMovement();
            if (selectedRow != null)
            {
                float span = Mathf.Max(0, effects.Parent.rect.height - scroll.viewport.rect.height);
                float top = -selectedRow.anchoredPosition.y;
                float bottom = top + selectedRow.rect.height;
                float offset = Mathf.Clamp(effects.Parent.anchoredPosition.y, bottom - scroll.viewport.rect.height, top);
                effects.Parent.anchoredPosition = new Vector2(0, Mathf.Clamp(offset, 0, span));
            }
            Restore();
        }

        private void RefreshPreview()
        {
            var action = ResearchRules.attacks.Single(option => option.id == attack);
            var bonus = ResearchRules.effects.Single(option => option.id == effect);
            var panel = panels[4];
            Label(panel, "Content/Name/Bg/Name", FullName(action.DisplayName, bonus.DisplayName));
            Label(panel, "Content/Desc", action.DisplayDescription);
            LegacyPlayerCareerHeroCatalogView.Fit(Child(panel, "Content/Desc").GetComponent<Text>());
            Label(panel, "Content/Effect/Bg/Name", bonus.DisplayName);
            Label(panel, "Content/EffectDesc", EffectDescription(bonus, action.type));
            LegacyPlayerCareerHeroCatalogView.Fit(Child(panel, "Content/EffectDesc").GetComponent<Text>());
            BindSkill(panel.Find("Skill"), attack, effect, level, hero, character, action.DisplayName);
        }

        private void StartResearch()
        {
            if (teaching)
                return;
            bool saved;
            try
            {
                saved = career.TryStartResearch(hero, character, level, attack, effect);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                notice.text = Localize("保存失败，未扣除理解。请重试。", "Save failed. No knowledge spent. Try again.");
                return;
            }
            if (saved)
                ShowReceipt();
            else
                RefreshNavigation();
        }

        private void ShowReceipt()
        {
            if (career.PendingResearch is not { } receipt)
                return;
            Activate(result);
            Label(result, "Top/Title", LegacyTitleGameSettings.Localize("技巧研发完成", "Skill research complete"));
            LegacyPlayerCareerHeroCatalogView.Fit(result.Find("Top/Title").GetComponent<Text>());
            int cost = ResearchSkillCost(receipt.level);
            int left = career.ResearchUnderstanding(receipt.hero, receipt.character);
            Label(resultScroll.content, "Top/Text", receipt.hero == 0 ?
                Localize($"职业理解 -{cost}，剩余 {left}", $"Class knowledge spent: {cost} · Remaining: {left}") :
                Localize($"英雄理解 -{cost}，剩余 {left}", $"Hero knowledge spent: {cost} · Remaining: {left}"));
            Label(resultScroll.content, "Top/Text (1)", Localize("英雄熟练度变化", "Hero mastery changes"));
            BindTarget(resultScroll.content.Find("Top/Hero"), receipt.hero, receipt.character, receipt.level, null);
            BindSkill(resultScroll.content.Find("Top/Skill"), receipt.attack, receipt.effect, receipt.level, receipt.hero, receipt.character, null);
            improvements.Clear();
            var changes = career.ResearchImprovements();
            var single = resultScroll.content.Find("LevelUp");
            single.gameObject.SetActive(changes.Count == 1);
            improvements.Parent.gameObject.SetActive(changes.Count > 1);
            for (int index = 0; index < changes.Count; index++)
            {
                var (id, before, after) = changes[index];
                var row = changes.Count == 1 ? single : improvements.Add();
                BindTarget(row.Find("HeroIcon"), id, 0, before, null, "TextLevel");
                BindTarget(row.Find("HeroIcon (1)"), id, 0, after, null, "TextLevel");
                Set(row, "HeroIcon (1)/Hide", false);
            }
            if (changes.Count > 1)
                improvements.Layout();
            Set(resultScroll.content, "Empty", changes.Count == 0);
            Label(resultScroll.content, "Empty", LegacyTitleGameSettings.Localize("英雄熟练度未变动", "No change in hero mastery"));
            resultScroll.verticalNormalizedPosition = 1f;
        }

        private bool ConfirmReceipt()
        {
            try
            {
                return career.TryConfirmResearch();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Label(result, "Top/Title", Localize("技巧已习得，确认保存失败，请重试。",
                    "Skill learned. Could not save confirmation. Try again."));
                return false;
            }
        }

        private void ManageReceipt()
        {
            if (ConfirmReceipt())
            {
                ladderReward = null;
                OpenManageFromResearch();
            }
        }

        private void ContinueReceipt()
        {
            if (ConfirmReceipt())
            {
                ladderReward = null;
                BeginResearch(career);
            }
        }

        private void OpenManageFromResearch()
        {
            manageFromResearch = true;
            ShowManagement(0);
        }

        private void ShowManagement(int forHero, int equippedIndex = 0, int slot = -1)
        {
            draftSlot = slot;
            selectHero = forHero;
            selected = equippedIndex;
            Activate(manage);
            RefreshManagement(opening: true);
        }

        private void RefreshManagement(bool opening = false)
        {
            learned.Clear();
            int member = draftSlot < 0 ? 0 : career.TeamMembers()[draftSlot];
            var skills = member == 0 ? career.ResearchDraftSkills : career.TeamMemberSkills(member);
            var compatible = selectHero > 0 ? (draftSlot >= 0 ? career.PracticeDraftSkills(draftSlot)
                : career.CompatibleResearchSkills(selectHero)).Select(skill => skill.index).ToHashSet() : null;
            bool equipped = draftSlot >= 0 && selected > 0 && selected == career.PracticeMatchSkill(0, draftSlot)?.index;
            if (selectHero > 0)
            {
                string title = Localize("选择技巧", "Select skill");
                if (draftSlot >= 0)
                {
                    var position = LegacyPlayerCareerPreparationView.Positions[draftSlot];
                    var name = member == 0 ? career.PlayerNickname : career.PracticeMember(member).nickname;
                    title = Localize($"蓝方{position} · {name}", $"Blue {position} · {name}");
                }
                Label(manage, "Top/SelectTitle/Title", title);
                var heading = manage.Find("Top/SelectTitle/Title").GetComponent<Text>();
                heading.supportRichText = false;
                LegacyPlayerCareerHeroCatalogView.Fit(heading);
                string champion = Training.heroes.Single(item => item.id == selectHero).DisplayName;
                Label(manage, "Top/SelectTitle/Title (1)", compatible.Count == 0
                    ? Localize($"没有适用于{champion}的技巧。", $"No skills are compatible with {champion}.")
                    : Localize($"只能装备适用于{champion}的技巧。", $"Only skills compatible with {champion} can be equipped."));
                select.GetComponentInChildren<Text>(true).text = equipped ? Localize("已装备", "Equipped") : Localize("装备", "Equip");
            }
            else
            {
                // The original subtitle spans the entire screen, including the separate capacity counter.
                var hint = manage.Find("Top/ForgetTitle/Title (1)").GetComponent<Text>();
                var count = (RectTransform)manage.Find("Top/ForgetTitle/Count");
                float y = hint.rectTransform.anchoredPosition.y;
                count.anchoredPosition = new Vector2(count.anchoredPosition.x, y);
                count.sizeDelta = new Vector2(108, 46);
                hint.rectTransform.anchoredPosition = new Vector2(-54, y);
                hint.rectTransform.sizeDelta = new Vector2(480, 46);
                hint.text = manageFromResearch && skills.Count >= career.ResearchCapacity
                    ? Localize("技巧已满，请先遗忘一项。", "Full. Forget a skill to continue.")
                    : Localize("选中技巧后可选择遗忘。", "Select a skill to forget.");
                LegacyPlayerCareerHeroCatalogView.Fit(hint);
            }
            Label(manage, "Top/ForgetTitle/Count", $"{skills.Count}/{career.ResearchCapacity}");
            Set(manage, "Top/ForgetTitle", selectHero == 0);
            Set(manage, "Top/SelectTitle", selectHero > 0);
            learnedHint ??= CreateLearnedHint();
            Action restore = () => learnedHint.Root.gameObject.SetActive(false);
            Transform inspecting = null;
            RectTransform selectedRow = null;
            foreach (var skill in skills)
            {
                var row = learned.Add();
                var card = row.Find("Skill");
                BindSkill(card.Find("Bg"), skill.id, skill.effect, skill.level, skill.hero, skill.character, skill.DisplayName);
                void Inspect() => ShowLearnedSkill(skill);
                if (selected == skill.index)
                {
                    selectedRow = row;
                    restore = Inspect;
                }
                row.gameObject.AddComponent<LegacyCareerHeroPointer>().BindPreview(() =>
                {
                    inspecting = row;
                    Inspect();
                }, () =>
                {
                    if (inspecting == row && row.gameObject.activeInHierarchy)
                        restore();
                });
                var button = Bind(row, "", $"Select Player Career Learned Skill {skill.index}", null, () =>
                {
                    selected = skill.index;
                    RefreshManagement();
                });
                button.interactable = compatible == null || compatible.Contains(skill.index);
                Set(row, "Skill/Select", selected == skill.index);
                Set(row, "Skill/Disabled", !button.interactable);
            }
            learned.Layout();
            learnedScroll.StopMovement();
            // Enter on the equipped row, but do not jump back to the top on every selection.
            float visible = learnedScroll.viewport.rect.height;
            float range = Mathf.Max(0, learned.Parent.rect.height - visible);
            float offset = opening ? 0 : learned.Parent.anchoredPosition.y;
            if (selectedRow != null)
            {
                float top = -selectedRow.anchoredPosition.y - selectedRow.rect.yMax;
                float bottom = top + selectedRow.rect.height;
                offset = Mathf.Clamp(offset, bottom - visible, top);
            }
            learned.Parent.anchoredPosition = new Vector2(0, Mathf.Clamp(offset, 0, range));
            restore();
            forget.gameObject.SetActive(selectHero == 0);
            forget.interactable = selected > 0 && career.CanManageResearchSkills;
            select.gameObject.SetActive(selectHero > 0);
            select.interactable = selected > 0 && !equipped && compatible?.Contains(selected) == true;
        }

        private void BackFromManagement()
        {
            bool backToResearch = manageFromResearch && career.ResearchDraftSkills.Count < career.ResearchCapacity;
            if (backToResearch)
                BeginResearch(career);
            else
                Close();
        }

        private void EquipSkill()
        {
            bool saved;
            try
            {
                saved = draftSlot >= 0 ? career.TryEquipDraftSkill(draftSlot, selectHero, selected)
                    : career.TrySelectResearchMatchSkill(selectHero, selected);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                saved = false;
            }
            if (saved)
                Close();
            else
                Label(manage, "Top/SelectTitle/Title", LegacyTitleGameSettings.Localize("技巧未保存，请重试", "Skill not saved. Try again."));
        }

        private void OpenConfirmation()
        {
            var skills = career.ResearchDraftSkills;
            int row = skills.TakeWhile(candidate => candidate.index != selected).Count();
            if (row == skills.Count)
                return;
            var skill = skills[row];
            string name = $"{skill.DisplayName} · {skill.DisplayEffect}";
            Label(confirmation, "SubtitlesGroup/Speech",
                Localize($"遗忘第 {row + 1} 项「{name}」吗？\n已消耗的理解不会返还。",
                    $"Forget #{row + 1} ({name})?\nSpent knowledge will not be refunded."));
            confirmation.SetAsLastSibling();
            confirmation.gameObject.SetActive(true);

            manage.gameObject.SetActive(false);
        }

        private void CancelConfirmation()
        {
            confirmation.gameObject.SetActive(false);
            manage.gameObject.SetActive(true);
        }

        private void ForgetSkill()
        {
            try
            {
                if (career.TryForgetResearchSkill(selected))
                    selected = 0;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Label(confirmation, "SubtitlesGroup/Speech", Localize("保存失败，技巧已保留。重试遗忘吗？",
                    "Save failed. You still know this skill. Try forgetting it again?"));
                return;
            }
            CancelConfirmation();
            RefreshManagement();
        }

        private void Close()
        {
            if (result.gameObject.activeSelf && career.PendingResearch.HasValue && !ConfirmReceipt())
                return;
            Hide();
            var resume = resumeGoals ?? closed;
            resumeGoals = null;
            ladderReward = null;
            resume?.Invoke();
        }

        private void Activate(Transform panel)
        {
            HidePanels();
            // Evening research is set on the first floor. Equipment and roster pickers keep their own backdrop.
            bool inOffice = panel == research || panel == result || manageFromResearch;
            if (inOffice && office == null)
            {
                office = LegacyOpeningScheduleView.Rect("Research Office", layer.parent, Vector2.zero, Vector2.one)
                    .gameObject.AddComponent<RawImage>();
                office.texture = Resources.Load<Texture2D>("PlayerCareer/Coach/base");
                office.raycastTarget = false;
            }
            if (office != null)
            {
                office.gameObject.SetActive(inOffice);
                if (inOffice && !layer.gameObject.activeSelf)
                    office.transform.SetAsLastSibling();
            }
            layer.SetAsLastSibling();
            layer.gameObject.SetActive(true);
            if (inOffice)
                LegacyOpeningModalBackdrop.Show(layer, .90f);
            refreshCaptions();
            RefreshFooter(panel);
            panel.SetAsLastSibling();
            panel.gameObject.SetActive(true);
        }
    }
}
