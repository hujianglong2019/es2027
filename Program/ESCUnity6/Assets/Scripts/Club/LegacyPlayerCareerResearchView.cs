using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyPlayerCareer;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerResearchView
    {
        private enum Stage { Hero, Level, Type, Effect, Preview }

        private readonly Transform research, result, manage, confirmation, chosenTargetSlot;
        private readonly Transform[] panels;
        private readonly Button[] tabs;
        private readonly Sprite[] roleIcons;
        private readonly Button next, start, forget, select;
        private readonly ScrollRect resultScroll;
        private readonly RowList heroes, levels, attacks, effects, learned, improvements;
        private readonly Text notice;
        private readonly Action closed;
        private bool manageFromResearch;
        private LegacyPlayerCareer career;
        private Stage stage;
        private int hero, character, level, attack, effect, selected, selectHero, category;

        internal LegacyPlayerCareerResearchView(Transform parent, Font font, Action closed)
        {
            this.closed = closed;
            research = Load("research", "Original Player Career Research", parent, font);
            result = Load("result", "Original Player Career Research Result", parent, font);
            manage = Load("manage", "Original Player Career Skill Manage", parent, font);
            confirmation = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Room/dialogue", parent,
                "Original Player Career Forget Skill Confirmation", font).transform;

            panels = new[] { Child(research, "HeroPanel"), Child(research, "LevelPanel"), Child(research, "TypePanel"),
                Child(research, "EffectPanel"), Child(research, "PreviewPanel") };
            string[] names = { "Hero", "Level", "Type", "Effect", "Preview" };
            string[] labels = { "研究对象", "熟练度", "技巧类型", "技巧效果", "总览" };
            tabs = names.Select((name, index) => Bind(research, "Top/Btn" + name, $"Open Player Career Research {name}", labels[index],
                () => ShowStage((Stage)index))).ToArray();
            next = Bind(research, "Bottom/BtnNext", "Next Player Career Research Step", "下一步",
                () => ShowStage(stage + 1));
            start = Bind(research, "Bottom/BtnStart", "Start Player Career Research", "开始研发", StartResearch);
            CopyControl(next, "Close Player Career Research", "返回", -270f, Close);
            CopyControl(next, "Manage Player Career Research Skills", "技巧管理", -530f, () => OpenManageFromResearch());
            notice = MakeNotice(font, research.Find("Bottom"));

            heroes = new RowList(panels[0].Find("Pool/Heros/Viewport/Content/Item"));
            levels = new RowList(panels[1].Find("Levels/Item"), new Vector2(214, 0));
            attacks = new RowList(panels[2].Find("Levels/Item"), new Vector2(185, 0));
            effects = new RowList(panels[3].Find("Scroll View/Viewport/Content/Item"), new Vector2(0, -86));
            ConfigureScroll(panels[0].Find("Pool/Heros"), heroes.Parent);
            ConfigureScroll(panels[3].Find("Scroll View"), effects.Parent);
            ConfigureHeroGrid(panels[0].Find("Pool/Heros"), heroes.Parent);
            var filters = panels[0].Find("Pool/Buttons");
            roleIcons = OriginalRoleNames.Select(role => filters.Find($"{role}/{role} (1)").GetComponent<Image>().sprite).ToArray();
            for (int index = 0; index < OriginalRoleNames.Length; index++)
            {
                int filter = index;
                Bind(filters, OriginalRoleNames[filter], $"Filter Player Career Research Role {filter}", null, () =>
                {
                    category = filter;
                    RefreshHeroes();
                });
            }
            foreach (var node in new[] { "Filter", "Sort", "Buttons/BtnFilter", "Buttons/BtnSort", "Buttons/Selected" })
                Set(panels[0].Find("Pool"), node, false);
            Set(panels[0], "BtnDetail", false);
            chosenTargetSlot = Child(panels[0], "Selected/Slot");
            Bind(chosenTargetSlot, "", "Clear Player Career Research Target", null, () => ChooseTarget(0, 0));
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
            ConfigureScroll(manage.Find("Scroll View"), learned.Parent);
            forget = Bind(manage, "Bottom/BtnForget", "Forget Selected Player Career Skill", "遗忘", OpenConfirmation);
            select = CopyControl(forget, "Equip Selected Player Career Skill", "确定", 0, EquipSkill);
            CopyControl(forget, "Close Player Career Skill Manage", "返回", -275f, BackFromManagement);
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
            Hide();
        }

        internal bool IsOpen => research.gameObject.activeInHierarchy || result.gameObject.activeInHierarchy ||
            manage.gameObject.activeInHierarchy || confirmation.gameObject.activeInHierarchy;

        internal void ShowResearch(LegacyPlayerCareer state)
        {
            career = state;
            manageFromResearch = false;
            hero = character = level = attack = effect = category = 0;
            if (career.PendingResearch.HasValue)
            {
                ShowReceipt();
                return;
            }
            if (!career.CanOpenResearch)
                return;
            if (career.ResearchDraftSkills.Count >= career.ResearchCapacity)
            {
                OpenManageFromResearch();
                return;
            }
            Activate(research);
            ShowStage(Stage.Hero);
        }

        internal void ShowManage(LegacyPlayerCareer state)
        {
            career = state;
            manageFromResearch = false;
            if (career.PendingResearch.HasValue)
            {
                ShowReceipt();
                return;
            }
            ShowManagement(0);
        }

        internal void ShowSelect(LegacyPlayerCareer state, int heroId)
        {
            career = state;
            manageFromResearch = false;
            ShowManagement(heroId);
        }

        internal bool TryConfirm()
        {
            if (!research.gameObject.activeInHierarchy)
                return false;
            var control = stage == Stage.Preview ? start : next;
            if (control.gameObject.activeInHierarchy && control.IsInteractable())
                control.onClick.Invoke();
            return true;
        }

        internal void UpdateShortcuts()
        {
            if (!result.gameObject.activeInHierarchy)
                return;
            if (Input.GetKeyDown(KeyCode.Space))
                ManageReceipt();
            else if (Input.GetKeyDown(KeyCode.A))
                ContinueReceipt();
        }

        internal bool TryBack()
        {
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
                tabs[index].interactable = (Stage)index != stage && StageAvailable((Stage)index);
            foreach (var (cover, index) in new[] { ("Level", 1), ("Type", 2), ("Effect", 3), ("Preview", 4) })
                Set(research, "Top/Cover" + cover, !StageAvailable((Stage)index));
            next.gameObject.SetActive(stage != Stage.Preview);
            next.interactable = StageAvailable(stage + 1);
            start.gameObject.SetActive(stage == Stage.Preview);
            string block = stage == Stage.Preview ? career.ResearchBlock(hero, character, level, attack, effect) : null;
            start.interactable = stage == Stage.Preview && block == null;
            notice.text = block ?? (stage == Stage.Preview ? $"消耗 {ResearchSkillCost(level)} 理解" : "");
        }

        private void RefreshHeroes()
        {
            heroes.Clear();
            foreach (var role in ResearchRules.roles.Where(row => category == 0 || row.character == category))
                AddTarget(0, role.character);
            foreach (var option in Training.heroes.Where(option => category == 0 ||
                Champion(option.id).characters.Contains(category)))
                AddTarget(option.id, 0);

            var card = Child(chosenTargetSlot, "Item");
            bool hasTarget = hero > 0 || character > 0;
            card.gameObject.SetActive(hasTarget);
            Set(chosenTargetSlot, "Empty", !hasTarget);
            if (hasTarget)
                BindTarget(card.Find("Bg"), hero, character, null, null);
            heroes.Layout();

            void AddTarget(int heroId, int role)
            {
                string id = heroId > 0 ? $"Hero {heroId}" : $"Class {role}";
                var row = heroes.Add();
                Bind(row, "", "Select Player Career Research " + id, null, () => ChooseTarget(heroId, role));
                BindTarget(row, heroId, role, null, career.ResearchUnderstanding(heroId, role));
                Set(row, "Select", hero == heroId && character == role);
            }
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
            int available = career.ResearchUnderstanding(hero, character);
            Label(panels[1], "UnderstandAmount", available.ToString());
            for (int value = 1; value <= (hero > 0 ? 5 : 3); value++)
            {
                int stars = value;
                int cost = ResearchSkillCost(stars);
                int required = ResearchRoleLevelRequired(stars);
                string warning = !career.ResearchLevelUnlocked(hero, character, stars) ? "尚未解锁" :
                    career.SettledMemberLevel(0) < required ? $"需要 Lv.{required}" : available < cost ? "理解不足" : "";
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
                Set(button.transform, "Select", level == stars);
                Set(row, "Lock", warning.Length > 0);
                Set(row, "Warning", warning.Length > 0);
                Label(row, "Warning", warning);
            }
        }

        private void RefreshAttacks()
        {
            attacks.Clear();
            foreach (var available in career.ResearchAttacks(hero, character))
            {
                var row = attacks.Add();
                Bind(row, "", $"Select Player Career Research Attack {available.id}", null, () =>
                {
                    if (attack != available.id)
                        effect = 0;
                    attack = available.id;
                    RefreshAttacks();
                    attacks.Layout();
                    RefreshNavigation();
                });
                Label(row, "Content/Name", available.name);
                Set(row, "Content/Level", false);
                Set(row, "Content/UnderstandCount", false);
                Set(row, "Content/Select", attack == available.id);
                Icon(row, "Content/Icon", available.icon);
            }
            if (ResearchRules.attacks.FirstOrDefault(option => option.id == attack) is { } chosen)
            {
                Set(panels[2], "Deail", true);
                Label(panels[2], "Deail/Content/ContentName/Name", chosen.name);
                Label(panels[2], "Deail/Content/ContentDesc/Desc", chosen.description);
                foreach (var graphic in panels[2].Find("Deail").GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
            }
            else
                Set(panels[2], "Deail", false);
        }

        private void RefreshEffects()
        {
            effects.Clear();
            int type = ResearchRules.attacks.Single(item => item.id == attack).type;
            foreach (var available in ResearchRules.effects.Where(option => career.ResearchEffectUnlocked(option.id))
                .OrderBy(option => EffectOrder(option, type)).ThenBy(option => option.id))
            {
                var row = effects.Add();
                var button = Bind(row, "", $"Select Player Career Research Effect {available.id}", available.name, () =>
                {
                    effect = available.id;
                    RefreshEffects();
                    RefreshNavigation();
                });
                bool allowed = EffectOrder(available, type) < 2;
                button.interactable = allowed;
                Set(row, "Disable", !allowed);
                Set(row, "Selected", effect == available.id);
            }
            effects.Layout();
            var detail = panels[3].Find("Deail");
            if (ResearchRules.effects.FirstOrDefault(option => option.id == effect) is { } chosen)
            {
                detail.gameObject.SetActive(true);
                Label(detail, "Content/ContentName/Name", chosen.name);
                Label(detail, "Content/ContentDesc/Desc", chosen.description);
                foreach (var graphic in detail.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
            }
            else
                detail.gameObject.SetActive(false);
        }

        private void RefreshPreview()
        {
            var action = ResearchRules.attacks.Single(option => option.id == attack);
            var bonus = ResearchRules.effects.Single(option => option.id == effect);
            var panel = panels[4];
            Label(panel, "Content/Name/Bg/Name", FullName(action.name, bonus.name));
            Label(panel, "Content/Desc", action.description);
            Label(panel, "Content/Effect/Bg/Name", bonus.name);
            Label(panel, "Content/EffectDesc", bonus.description);
            BindSkill(panel.Find("Skill"), attack, effect, level, hero, character, action.name);
        }

        private void StartResearch()
        {
            if (career.TryStartResearch(hero, character, level, attack, effect))
                ShowReceipt();
            else
                RefreshNavigation();
        }

        private void ShowReceipt()
        {
            if (career.PendingResearch is not { } receipt)
                return;
            Activate(result);
            Label(result, "Top/Title", "技巧研发完成");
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
            Label(resultScroll.content, "Empty", "英雄熟练度未变动");
            resultScroll.verticalNormalizedPosition = 1f;
        }

        private void ManageReceipt()
        {
            if (career.TryConfirmResearch())
                OpenManageFromResearch();
        }

        private void ContinueReceipt()
        {
            if (career.TryConfirmResearch())
                ShowResearch(career);
        }

        private void OpenManageFromResearch()
        {
            manageFromResearch = true;
            ShowManagement(0);
        }

        private void ShowManagement(int forHero)
        {
            selectHero = forHero;
            selected = 0;
            Activate(manage);
            RefreshManagement();
        }

        private void RefreshManagement()
        {
            learned.Clear();
            var skills = career.ResearchDraftSkills;
            Label(manage, "Top/ForgetTitle/Count", $"{skills.Count}/{career.ResearchCapacity}");
            Set(manage, "Top/ForgetTitle", selectHero == 0);
            Set(manage, "Top/SelectTitle", selectHero > 0);
            var compatible = selectHero > 0 ? career.CompatibleResearchSkills(selectHero).Select(skill => skill.index).ToHashSet() : null;
            foreach (var skill in skills)
            {
                var row = learned.Add();
                var card = row.Find("Skill");
                BindSkill(card.Find("Bg"), skill.id, skill.effect, skill.level, skill.hero, skill.character, skill.name);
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
            forget.gameObject.SetActive(selectHero == 0);
            forget.interactable = selected > 0 && career.CanOpenResearch;
            select.gameObject.SetActive(selectHero > 0);
            select.interactable = selected > 0;
        }

        private void BackFromManagement()
        {
            bool backToResearch = manageFromResearch && career.ResearchDraftSkills.Count < career.ResearchCapacity;
            if (backToResearch)
                ShowResearch(career);
            else
                Close();
        }

        private void EquipSkill()
        {
            if (career.TrySelectResearchMatchSkill(selectHero, selected))
                Close();
        }

        private void OpenConfirmation()
        {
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
            if (career.TryForgetResearchSkill(selected))
                selected = 0;
            CancelConfirmation();
            RefreshManagement();
        }

        private void Close()
        {
            if (result.gameObject.activeSelf && career.PendingResearch.HasValue && !career.TryConfirmResearch())
                return;
            Hide();
            closed?.Invoke();
        }

        private void Activate(Transform panel)
        {
            Hide();
            panel.SetAsLastSibling();
            panel.gameObject.SetActive(true);
        }
    }
}
