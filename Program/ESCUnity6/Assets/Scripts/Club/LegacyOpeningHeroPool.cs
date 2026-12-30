using System;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningHeroPool : MonoBehaviour
    {
        [Serializable]
        private struct HeroCard
        {
            public Image portrait, background, frame;
            public Text displayName, level;
        }

        [Serializable]
        private struct HeroLabel
        {
            public string key, label;
        }

        private static readonly Color32[] LevelColors =
        {
            new(86, 89, 104, 255), new(77, 156, 54, 255), new(40, 160, 147, 255),
            new(33, 125, 192, 255), new(130, 44, 201, 255), new(201, 113, 45, 255),
        };

        [SerializeField] private HeroCard[] cards;
        [SerializeField] private HeroLabel[] names;
        [SerializeField] private string[] levels;
        [SerializeField] private LegacyRosterExperienceBar depth;

        // The transfer sheet has its own copy of the original compact pool and depth meter.
        internal void BindScouted(Transform section, LegacyStarterRoster.Specialization development,
            LegacyStarterDevelopmentRules.Catalog catalog)
        {
            var view = section.gameObject.AddComponent<LegacyOpeningHeroPool>();
            view.names = names;
            view.levels = levels;
            view.depth = LegacyRosterExperienceBar.BindOriginal(section.Find("HeroPoolDeep/CurrentBar"));
            var slots = section.Find("Heroes");
            view.cards = new HeroCard[slots.childCount];
            for (int i = 0; i < slots.childCount; ++i)
            {
                Transform card = slots.GetChild(i);
                card.Find("Hide").gameObject.SetActive(false);
                view.cards[i] = new HeroCard
                {
                    background = card.Find("Bg").GetComponent<Image>(),
                    frame = card.Find("Bg/BgKuang").GetComponent<Image>(),
                    portrait = card.Find("Icon").GetComponent<Image>(),
                    level = card.Find("TextLevel").GetComponent<Text>(),
                    displayName = card.Find("Name").GetComponent<Text>()
                };
            }
            view.Draw(development, catalog, false);
        }

        internal void Show(LegacyStarterRoster.Specialization development, LegacyStarterDevelopmentRules.Catalog catalog) =>
            Draw(development, catalog, true);

        private void Draw(LegacyStarterRoster.Specialization development, LegacyStarterDevelopmentRules.Catalog catalog,
            bool includeHidden)
        {
            depth.Show(development.SkillCost / 10f, development.Capacity / 10f);
            var ranked = catalog.RankHeroes(development, includeHidden);
            for (int i = 0; i < cards.Length; i++)
            {
                var card = cards[i];
                card.background.transform.parent.gameObject.SetActive(i < ranked.Count);
                if (i >= ranked.Count)
                    continue;

                var (hero, level) = ranked[i];
                int label = Array.FindIndex(names, name => name.key == hero.NameKey);
                if (label < 0 || level < 0 || level >= levels.Length || level >= LevelColors.Length)
                    throw new InvalidOperationException($"Missing original label or level for champion {hero.Id} (level {level}).");

                card.portrait.sprite = LegacyRosterPortraits.ResolveHero(hero.Image);
                SetLabel(card.displayName, LegacyMobaEnglish.Resolve(hero.NameKey, names[label].label));
                SetLabel(card.level, LegacyMobaEnglish.LevelNames(levels)[level]);
                card.background.color = card.frame.color = LevelColors[level];
            }
        }

        private static void SetLabel(Text label, string text)
        {
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = label.fontSize;
            label.text = text;
        }
    }
}
