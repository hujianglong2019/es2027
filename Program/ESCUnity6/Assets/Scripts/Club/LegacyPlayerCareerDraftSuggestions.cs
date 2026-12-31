using System;
using System.Collections.Generic;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using DraftSkill = ESportsClub.Club.LegacyPlayerCareerDraftRules.DraftSkill;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    // Original UICareerStartMatchBP/Suggestion, beside the team lists rather than over them.
    internal sealed class LegacyPlayerCareerDraftSuggestions
    {
        private readonly Transform root, ban, pick, skill;
        private readonly IReadOnlyDictionary<int, Sprite> portraits;
        private readonly IReadOnlyDictionary<int, string> names;
        private readonly ScrollRect scroll;
        private readonly Text heading, empty;
        private readonly Button exchange, manage, close;
        private readonly Font font;

        internal LegacyPlayerCareerDraftSuggestions(Transform board, Font font, IReadOnlyDictionary<int, Sprite> portraits,
            IReadOnlyDictionary<int, string> names, Action closeSkills)
        {
            this.font = font;
            this.names = names;
            this.portraits = portraits;
            root = Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Practice/draft_suggestion"), board, false).transform;
            root.name = "Suggestion";
            foreach (var label in root.GetComponentsInChildren<Text>(true))
            {
                label.font = font;
                label.raycastTarget = false;
                label.supportRichText = false;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 14;
                label.resizeTextMaxSize = 22;
            }
            ban = root.Find("Ban");
            pick = root.Find("Pick");
            skill = root.Find("Skill");
            heading = At(skill, "Bg/Title");
            heading.name = "Draft Skill Heading";
            empty = At(skill, "Empty");
            empty.name = "Draft Skill Empty";
            empty.rectTransform.anchoredPosition = new Vector2(13, 0);
            empty.rectTransform.sizeDelta = new Vector2(275, 220);
            empty.color = Color.black;
            scroll = skill.Find("Scroll View").GetComponent<ScrollRect>();
            LegacyPlayerCareerHeroCatalogView.EnableScroll(scroll);
            scroll.scrollSensitivity = 32;
            var template = scroll.content.Find("Item/Button").GetComponent<Button>();
            exchange = Footer("Exchange From Draft Skills", -94);
            manage = Footer("Manage Player Career Draft Skills", 13);
            close = Footer("Close Player Career Draft Skills", 120);
            close.onClick.AddListener(closeSkills.Invoke);
            Hide();

            Button Footer(string name, float x)
            {
                var button = Object.Instantiate(template, skill, false);
                button.name = name;
                var rect = (RectTransform)button.transform;
                rect.anchoredPosition = new Vector2(x, -361);
                rect.sizeDelta = new Vector2(102, 43);
                At(rect, "Text").color = Color.white;
                return button;
            }
        }

        internal bool SkillsVisible => skill.gameObject.activeInHierarchy;

        internal void Hide() => root.gameObject.SetActive(false);

        private void Show(Transform page)
        {
            ban.gameObject.SetActive(page == ban);
            pick.gameObject.SetActive(page == pick);
            skill.gameObject.SetActive(page == skill);
            root.gameObject.SetActive(true);
        }

        internal void ShowHeroes(LegacyPlayerCareer career, Action<int> choose)
        {
            var turn = LegacyPlayerCareerDraftRules.Turn(career.ActivePracticeOpponent, career.PracticeDraftTurn);
            bool coached = career.CoachDemonstratesBan;
            var panel = turn.IsBan ? ban : pick;
            Show(panel);
            At(panel, "Bg/Title").text = Localize("教练建议", "Coach's advice");
            if (turn.IsBan)
                At(panel, "Title (1)").text = coached
                    ? Localize("教练代选 · 建议禁用", "Coach's suggested bans")
                    : Localize("点击禁用，立即锁定", "Ban to lock in immediately");
            else
            {
                At(panel, "Title (1)").text = Localize("位置", "Role");
                At(panel, "PositionBg/position").text = LegacyPlayerCareerPreparationView.Positions[turn.Slot];
                At(panel, "Title (2)").text = Localize("选用即锁定", "Pick to lock in");
            }

            var options = career.PracticeDraftSuggestions();
            var rows = panel.Find("Heroes");
            Prepare(rows, options.Length);
            for (int i = 0; i < options.Length; i++)
            {
                var (hero, level, partner) = options[i];
                var row = rows.GetChild(i + 1);
                row.Find("Hero/Hint").gameObject.SetActive(false);
                row.Find("Hero/Icon").GetComponent<Image>().sprite = portraits[hero];
                At(row, "Hero/Level").text = $"Lv. {level}";
                string reason = turn.IsBan ? Localize($"对方最高熟练度 {level}", $"Opponent's best mastery: {level}")
                    : Localize($"本位置熟练度 {level}", $"Starter's mastery: {level}");
                if (partner > 0)
                {
                    var link = LegacyCareerChessCombatStats.AllyLink(partner);
                    string bonus = LegacyCareerChessView.Bonus(link.Ability, link.Value);
                    string note = link.Ability == 0 ? Localize("（生命不变）", " (HP unchanged)") :
                        link.Ability is 1 or 2 ? Localize("（仅面板）", " (stats only)") : "";
                    reason = Localize($"同场存活时，{names[partner]}{bonus}{note}",
                        $"While both are alive, {names[partner]} gets {bonus}{note}");
                }
                At(row, "Desc").text = names[hero] + "\n" + reason;
                var button = row.GetComponentInChildren<Button>(true);
                button.name = coached ? $"Coach Suggested Ban {hero}" : $"Lock Player Career Suggested Hero {hero}";
                button.interactable = !coached;
                At(button.transform, "Text").text = turn.IsBan ? Localize("禁用", "Ban") : Localize("选用", "Pick");
                button.onClick.RemoveAllListeners();
                if (!coached)
                    button.onClick.AddListener(() => choose(hero));
            }
        }

        internal void ShowSkills(int slot, int hero, IReadOnlyList<DraftSkill> options, int equipped,
            Action<int> choose, Action swap, Action all)
        {
            Show(skill);
            string position = LegacyPlayerCareerPreparationView.Positions[slot];
            heading.text = position + " · " + names[hero];
            At(skill, "Title (1)").text = Localize("位置", "Role");
            At(skill, "PositionBg/position").text = position;
            var summary = At(skill, "Title (2)");
            summary.text = Localize("本局技巧", "Match skills");
            empty.gameObject.SetActive(options.Count == 0);
            empty.text = Localize("该选手没有适用于此英雄的技巧。可交换英雄，或返回保留当前阵容。",
                "This player has no compatible skill for this hero. Swap heroes or go back to keep the lineup.");
            scroll.gameObject.SetActive(options.Count > 0);
            scroll.StopMovement();
            scroll.content.anchoredPosition = Vector2.zero;
            Prepare(scroll.content, options.Count);
            float height = 0, selectedTop = 0;
            float spacing = scroll.content.GetComponent<VerticalLayoutGroup>().spacing;
            for (int i = 0; i < options.Count; i++)
            {
                var option = options[i];
                var row = (RectTransform)scroll.content.GetChild(i + 1);
                var card = row.Find("Skill");
                card.Find("Hint").gameObject.SetActive(false);
                var rules = LegacyPlayerCareer.ResearchRules;
                var attack = Array.Find(rules.attacks, item => item.id == option.id);
                var effect = Array.Find(rules.effects, item => item.id == option.effect);
                var icon = card.Find("Type").GetComponent<Image>();
                icon.sprite = string.IsNullOrEmpty(attack?.icon) ? null : Resources.Load<Sprite>(attack.icon);
                icon.enabled = icon.sprite != null;
                icon.rectTransform.sizeDelta = new Vector2(42, 42);
                var portrait = card.Find("Icon").GetComponent<Image>();
                portrait.sprite = portraits[hero];
                portrait.preserveAspect = true;
                portrait.rectTransform.sizeDelta = new Vector2(42, 42);
                var background = (RectTransform)card.Find("Di (2)");
                background.sizeDelta = new Vector2(284, 76);
                background.anchoredPosition = new Vector2(152, 38);
                var stars = (RectTransform)card.Find("Effect/value/valuemask");
                stars.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 113.2f * Mathf.Clamp(option.level, 0, 5) / 5f);
                var title = At(card, "Name");
                title.gameObject.SetActive(true);
                title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(.5f, 1);
                title.rectTransform.anchoredPosition = new Vector2(9, -18);
                title.rectTransform.sizeDelta = new Vector2(262, 30);
                title.color = Color.white;
                title.alignment = TextAnchor.MiddleCenter;
                title.text = option.DisplayName + (string.IsNullOrEmpty(option.DisplayEffect) ? "" : " · " + option.DisplayEffect);
                var desc = row.Find("Description")?.GetComponent<Text>() ??
                    Label("Description", row, font, "", 18, new Vector2(.03f, 1), new Vector2(.97f, 1));
                desc.color = Color.black;
                desc.resizeTextForBestFit = false;
                desc.rectTransform.pivot = new Vector2(.5f, 1);
                desc.rectTransform.anchoredPosition = new Vector2(0, -85);
                desc.text = effect?.DisplayDescription ?? "";
                float lines = Mathf.Max(32, Mathf.Ceil(desc.preferredHeight) + 4);
                desc.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, lines);
                row.sizeDelta = new Vector2(303, 135 + lines);
                row.GetComponent<LayoutElement>().preferredHeight = row.sizeDelta.y;
                if (option.index == equipped)
                {
                    selectedTop = height;
                    if (options.Count > 1)
                        summary.text = Localize($"已装备\n第 {i + 1}/{options.Count} 项", $"Equipped\n{i + 1}/{options.Count}");
                }
                height += row.sizeDelta.y + spacing;
                var button = row.GetComponentInChildren<Button>(true);
                var action = (RectTransform)button.transform;
                action.anchorMin = action.anchorMax = new Vector2(.5f, 0);
                action.anchoredPosition = new Vector2(0, 24);
                button.name = $"Choose Player Career Draft Skill {option.index}";
                button.interactable = option.index != equipped;
                var caption = At(button.transform, "Text");
                caption.color = Color.white;
                caption.text = button.interactable ? Localize("装备", "Equip") : Localize("已装备", "Equipped");
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => choose(option.index));
            }
            scroll.content.anchoredPosition = new Vector2(0,
                Mathf.Clamp(selectedTop, 0, Mathf.Max(0, height - spacing - ((RectTransform)scroll.transform).rect.height)));
            SetAction(exchange, Localize("交换英雄", "Swap heroes"), swap);
            SetAction(manage, Localize("全部技巧", "All skills"), all);
            At(close.transform, "Text").text = Localize("返回", "Back");
        }

        private static void SetAction(Button button, string caption, Action action)
        {
            button.gameObject.SetActive(action != null);
            At(button.transform, "Text").text = caption;
            button.onClick.RemoveAllListeners();
            if (action != null)
                button.onClick.AddListener(action.Invoke);
        }

        private static Text At(Transform parent, string path) => parent.Find(path).GetComponent<Text>();

        private static void Prepare(Transform rows, int count)
        {
            // Keep the original inactive Item as the template so runtime listeners are never cloned.
            while (rows.childCount <= count)
                Object.Instantiate(rows.GetChild(0), rows, false);
            for (int i = 1; i < rows.childCount; i++)
                rows.GetChild(i).gameObject.SetActive(i <= count);
        }
    }
}
