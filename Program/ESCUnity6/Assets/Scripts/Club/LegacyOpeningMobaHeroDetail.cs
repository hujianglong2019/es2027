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

        internal static LegacyOpeningMobaHeroDetail BindBaseInfo(Transform content)
        {
            var view = content.gameObject.AddComponent<LegacyOpeningMobaHeroDetail>();
            var header = content.Find("BaseInfo");
            view.portrait = header.Find("HeroIcon/productIcon").GetComponent<Image>();
            view.heroName = header.Find("HeroIcon/productname").GetComponent<Text>();
            view.defense = (RectTransform)header.Find("ATT1/slider/sVlue");
            view.offense = (RectTransform)header.Find("ATT2/slider/sVlue");
            view.difficulty = (RectTransform)header.Find("ATT3/slider/sVlue");
            view.roles = new Text[4];
            for (int i = 0; i < view.roles.Length; i++)
            {
                string index = (i % 2 + 1).ToString();
                var tag = header.Find("Tpye/Type" + index + (i >= 2 ? " (1)" : ""));
                view.roles[i] = tag.Find("type" + index).GetComponent<Text>();
            }
            view.strongTerms = new Text[3];
            for (int i = 0; i < view.strongTerms.Length; i++)
                view.strongTerms[i] = header.Find($"StrongTime/StrongTime ({i + 1})").GetComponent<Text>();
            view.equipment = header.Find("EquipmentReq/StrongTime (1)").GetComponent<Text>();

            return view;
        }

        internal static LegacyOpeningMobaHeroDetail BindDraftProfile(Transform content)
        {
            var view = BindBaseInfo(content);
            RelatedHero[] BindRelated(string name)
            {
                var list = content.Find("Collocation/" + name);
                var slots = new RelatedHero[3];
                for (int i = 0; i < slots.Length; i++)
                {
                    var icon = list.Find(i == 0 ? "HeroIcon" : $"HeroIcon ({i})");
                    icon.Find("Proficiency").gameObject.SetActive(false);
                    icon.Find("select")?.gameObject.SetActive(false);
                    slots[i].portrait = icon.Find("productIcon").GetComponent<Image>();
                    slots[i].label = icon.Find("productname").GetComponent<Text>();
                }
                return slots;
            }
            view.partners = BindRelated("Collocation");
            view.counters = BindRelated("Restraint");
            view.counteredBy = BindRelated("BeRestraint");
            return view;
        }

        internal void ShowBaseInfo(Catalog catalog, Catalog.Champion hero, Func<string, string> localize)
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
        }

        internal void Show(Catalog catalog, Catalog.Champion hero, Func<string, string> localize)
        {
            ShowBaseInfo(catalog, hero, localize);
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
