using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Moba = ESportsClub.Club.LegacyOpeningMobaResearch;
using Fps = ESportsClub.Club.LegacyOpeningFpsResearch;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private LegacyOpeningMobaPickSelector researchMastery;
        private LegacyOpeningMobaDraftHeroHint.Panel masteryHint;

        private void ShowProgressCard(Transform card, Sprite icon, string name, int level, int heroId = 0, bool hidden = false)
        {
            ResultIcon(card.Find("Icon"), icon);
            ResultText(card, "Name", name);
            bool hero = heroId > 0;
            if (hero)
            {
                masteryHint ??= new LegacyOpeningMobaDraftHeroHint.Panel(KnowledgeLayer, sender.font, "Mail Hero Detail");
                LegacyOpeningMobaDraftHeroHint.BindSummary(ResearchHint(card), masteryHint, league.DevelopmentRules, heroId);
            }
            else
                card.Find("Hint")?.gameObject.SetActive(false);
            card.Find("Hide")?.gameObject.SetActive(hidden);
            card.Find("select").gameObject.SetActive(false);
            var color = LegacyOpeningMobaPickSelector.MasteryColor(level);
            card.Find("Bg").GetComponent<Image>().color = color;
            card.Find("Bg/BgKuang").GetComponent<Image>().color = color;
            if (hero && researchMastery == null)
                researchMastery = Resources.Load<LegacyOpeningMobaPickSelector>("UI/Club/moba_pick_preferences");
            string caption = hero ? researchMastery.MasteryName(level) : Localize($"{level} 级", $"Level {level}");
            var label = card.Find("TextLevel").GetComponent<Text>();
            ResearchLabel(label, caption);
            label.resizeTextMaxSize = 16;
            label.resizeTextMinSize = 10;
        }

        private int ShowHeroProgress(Transform result, Moba.Project project)
        {
            var gains = project.Progress;
            var section = (RectTransform)result.Find("Levelup");
            section.gameObject.SetActive(gains.Length > 0);
            if (gains.Length == 0)
                return 0;
            var single = section.Find("Single");
            var group = (RectTransform)section.Find("Multi");
            bool individual = project.Skill.HeroId > 0;
            single.gameObject.SetActive(individual);
            group.gameObject.SetActive(!individual);
            ResultText(section, "Levelup", Localize("英雄熟练度提升", "Hero mastery gained"));
            void ShowPair(Transform row, Moba.HeroProgress gain)
            {
                var hero = league.DevelopmentRules.GetChampion(gain.hero);
                var image = LegacyRosterPortraits.ResolveHero(hero.Image);
                string name = ResearchArt.Localize(hero.NameKey);
                ShowProgressCard(row.Find("HeroIcon"), image, name, gain.previous, gain.hero);
                ShowProgressCard(row.Find("HeroIcon (1)"), image, name, project.Skill.Stars, gain.hero, project.Skill.HiddenUses > 0);
            }
            if (individual)
            {
                ShowPair(single, gains[0]);
                section.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 184);
                return 184;
            }
            // The original multi-hero row contains three pairs, spaced by 30 horizontally and 20 vertically.
            var template = (RectTransform)group.Find("Item");
            while (group.childCount < gains.Length)
            {
                int index = group.childCount;
                var pair = Instantiate(template, group, false);
                pair.name = "Hero progress " + index;
                pair.anchoredPosition = template.anchoredPosition + new Vector2(
                    (template.sizeDelta.x + 30) * (index % 3), -(template.sizeDelta.y + 20) * (index / 3));
            }
            for (int i = 0; i < group.childCount; i++)
            {
                var pair = group.GetChild(i);
                pair.gameObject.SetActive(i < gains.Length);
                if (i < gains.Length)
                    ShowPair(pair, gains[i]);
            }
            int height = 50 + (gains.Length + 2) / 3 * 159;
            section.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            group.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height - 30);
            return height;
        }

        private void ShowMapProgress(Transform body, Fps.Project project, Sprite plan, string map)
        {
            var section = body.Find("Levelup");
            section.gameObject.SetActive(project.IsSkill && project.mapImproved);
            if (!section.gameObject.activeSelf)
                return;
            ResultText(section, "Levelup", Localize("地图熟练度提升", "Map proficiency gained"));
            ShowProgressCard(section.Find("Single/MapItem1"), plan, map, project.previousMapLevel);
            ShowProgressCard(section.Find("Single/MapItem2"), plan, map, project.level);
        }
    }
}
