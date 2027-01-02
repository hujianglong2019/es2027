using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaDraftAdvice : MonoBehaviour
    {
        private const int CardCount = 6;

        [SerializeField] private Animator animator;
        [SerializeField] private Text heading, speech;
        [SerializeField] private Image face;
        [SerializeField] private RectTransform heroPanel, skillPanel;
        [SerializeField] private LegacyOpeningMobaDraftHero heroTemplate;
        [SerializeField] private LegacyOpeningMobaPickSkill skillTemplate;
        [SerializeField] private Vector2 heroGap;
        [SerializeField] private float skillGap;

        private readonly LegacyOpeningMobaDraftHero[] heroCards = new LegacyOpeningMobaDraftHero[CardCount];
        private readonly LegacyOpeningMobaPickSkill[] skillCards = new LegacyOpeningMobaPickSkill[CardCount];
        private readonly int[] skillIndices = new int[CardCount];
        private Button browse, browseSkills;
        private bool closing;

        internal void Bind(Action<int> chooseHero, Action<int> chooseSkill, Action<Button> openDetails)
        {
            speech.resizeTextForBestFit = true;
            speech.resizeTextMaxSize = speech.fontSize;
            speech.resizeTextMinSize = Mathf.Min(12, speech.fontSize);
            // UIBanPickNew/Dialog/Select/PanelHero/Button calls OpenBPDetail.
            browse = heroPanel.Find("Button").GetComponent<Button>();
            // Keep the shortcut below all six recommendations in either panel.
            browseSkills = Instantiate(browse, skillPanel, false);
            browseSkills.name = "Browse Skills";
            BindBrowse(browse);
            BindBrowse(browseSkills);

            void BindBrowse(Button button)
            {
                button.onClick.AddListener(() =>
                {
                    if (!closing && button.isActiveAndEnabled && button.IsInteractable())
                        openDetails(button);
                });
            }

            var heroRect = (RectTransform)heroTemplate.transform;
            var skillRect = (RectTransform)skillTemplate.transform;
            var heroStep = heroRect.sizeDelta + heroGap;
            for (int i = 0; i < CardCount; i++)
            {
                int index = i;
                var hero = i == 0 ? heroTemplate : Instantiate(heroTemplate, heroPanel, false);
                var skill = i == 0 ? skillTemplate : Instantiate(skillTemplate, skillPanel, false);
                ((RectTransform)hero.transform).anchoredPosition = heroRect.anchoredPosition +
                    new Vector2(i % 2 * heroStep.x, -(i / 2) * heroStep.y);
                ((RectTransform)skill.transform).anchoredPosition = skillRect.anchoredPosition +
                    Vector2.down * (i * (skillRect.sizeDelta.y + skillGap));
                hero.BindChoice(chooseHero);
                skill.GetComponentInChildren<Button>(true).onClick.AddListener(() => chooseSkill(skillIndices[index]));
                heroCards[i] = hero;
                skillCards[i] = skill;
            }
        }

        internal void ShowHeroes(string title, string dialogue, Sprite expression, bool isBan,
            IReadOnlyList<(int HeroId, int Level, bool CanChoose)> suggestions,
            Action<LegacyOpeningMobaDraftHero, int, int> showHero)
        {
            Open(title, dialogue, expression);
            heroPanel.gameObject.SetActive(true);
            skillPanel.gameObject.SetActive(false);
            browse.interactable = true;
            browse.GetComponentInChildren<Text>(true).text = isBan
                ? LegacyTitleGameSettings.Localize("查看英雄池并禁用", "Browse heroes to ban")
                : LegacyTitleGameSettings.Localize("查看英雄池并选用", "Browse heroes to pick");
            for (int i = 0; i < CardCount; i++)
            {
                var card = heroCards[i];
                card.gameObject.SetActive(i < suggestions.Count);
                if (i >= suggestions.Count)
                    continue;
                var entry = suggestions[i];
                showHero(card, entry.HeroId, entry.Level);
                card.ShowChoice(isBan, entry.CanChoose);
            }
        }

        internal void ShowSkills(string title, string dialogue, Sprite expression, int equippedIndex,
            IReadOnlyList<(LegacyStarterRoster.HeroSkill Skill, int Index)> suggestions,
            Action<LegacyOpeningMobaPickSkill, LegacyStarterRoster.HeroSkill> showSkill)
        {
            Open(title, dialogue, expression);
            heroPanel.gameObject.SetActive(false);
            skillPanel.gameObject.SetActive(true);
            browseSkills.interactable = true;
            browseSkills.GetComponentInChildren<Text>(true).text =
                LegacyTitleGameSettings.Localize("查看全部技巧", "View all skills");
            for (int i = 0; i < CardCount; i++)
            {
                skillCards[i].gameObject.SetActive(i < suggestions.Count);
                if (i >= suggestions.Count)
                    continue;
                skillIndices[i] = suggestions[i].Index;
                showSkill(skillCards[i], suggestions[i].Skill);
                var button = skillCards[i].GetComponentInChildren<Button>(true);
                bool equipped = skillIndices[i] == equippedIndex;
                button.interactable = !equipped;
                var label = button.GetComponentInChildren<Text>(true);
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 12;
                label.resizeTextMaxSize = label.fontSize;
                label.text = equipped ? LegacyTitleGameSettings.Localize("已选", "Equipped")
                    : LegacyTitleGameSettings.Localize("装备", "Equip");
            }
        }

        private void Open(string title, string dialogue, Sprite expression)
        {
            bool animate = closing || !gameObject.activeSelf;
            closing = false;
            heading.text = title;
            speech.text = dialogue;
            face.sprite = expression;
            gameObject.SetActive(true);
            if (animate)
                animator.Play("BPDialog_Show", 0, 0f);
        }

        internal void Hide(bool immediate)
        {
            browse.interactable = false;
            if (immediate)
                HideImmediately();
            else if (gameObject.activeSelf && !closing)
            {
                closing = true;
                animator.Play("BPDialog_Hide", 0, 0f);
            }
        }

        public void HideImmediately()
        {
            closing = false;
            gameObject.SetActive(false);
        }
    }
}
