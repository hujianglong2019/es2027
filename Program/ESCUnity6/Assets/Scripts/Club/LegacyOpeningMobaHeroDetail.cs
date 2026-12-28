using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Catalog = ESportsClub.Club.LegacyStarterDevelopmentRules.Catalog;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaHeroDetail : MonoBehaviour
    {
        [Serializable]
        internal struct LocalizedCopy
        {
            public string key, label;

            internal static string Resolve(LocalizedCopy[] entries, string key)
            {
                int index = Array.FindIndex(entries, entry => entry.key == key);
                return index >= 0 ? LegacyMobaEnglish.Resolve(key, entries[index].label) :
                    throw new InvalidOperationException($"Missing original MOBA localization '{key}'.");
            }
        }

        [Serializable]
        private struct RelatedHero
        {
            public Image portrait;
            public Text label;
        }

        [SerializeField] private Image portrait;
        [SerializeField] private Text heroName, equipment;
        [SerializeField] private RectTransform defense, offense, difficulty;
        [SerializeField] private Text[] roles, strongTerms;
        [SerializeField] private RelatedHero[] partners, counters, counteredBy;

        internal void Show(Catalog catalog, Catalog.Champion hero, Func<string, string> localize)
        {
            portrait.sprite = LegacyRosterPortraits.ResolveHero(hero.Image);
            heroName.text = localize(hero.NameKey);
            defense.localScale = new Vector3(hero.Defense / 10f, 1f, 1f);
            offense.localScale = new Vector3(hero.Offense / 10f, 1f, 1f);
            difficulty.localScale = new Vector3(hero.Difficulty / 10f, 1f, 1f);
            for (int i = 0; i < roles.Length; i++)
            {
                bool visible = i < hero.Roles.Length;
                roles[i].transform.parent.gameObject.SetActive(visible);
                if (visible)
                    roles[i].text = localize(catalog.GetHeroCopy(hero.Roles[i]).NameKey);
            }
            for (int i = 0; i < strongTerms.Length; i++)
            {
                bool visible = i < hero.StrongTerms.Length;
                strongTerms[i].gameObject.SetActive(visible);
                if (visible)
                    strongTerms[i].text = localize(catalog.GetHeroCopy(hero.StrongTerms[i]).NameKey);
            }
            equipment.text = localize(catalog.GetHeroCopy(hero.GoldNeed).NameKey);
            SetHeroes(partners, hero.Partners, catalog, localize);
            SetHeroes(counters, hero.Counters, catalog, localize);
            SetHeroes(counteredBy, catalog.GetCounteredBy(hero.Id), catalog, localize);
        }

        private static void SetHeroes(RelatedHero[] slots, IReadOnlyList<int> ids, Catalog catalog, Func<string, string> localize)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                bool visible = i < ids.Count;
                var slot = slots[i];
                if (visible)
                {
                    var hero = catalog.GetChampion(ids[i]);
                    slot.portrait.sprite = LegacyRosterPortraits.ResolveHero(hero.Image);
                    slot.label.text = localize(hero.NameKey);
                }
                slot.portrait.transform.parent.gameObject.SetActive(visible);
            }
        }
    }
}
