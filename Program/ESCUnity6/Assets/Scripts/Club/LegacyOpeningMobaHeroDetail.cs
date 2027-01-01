using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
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

        private RectTransform traitHint;
        private Catalog.Champion currentHero;

        // UIHeroMember and MobaUIHeroAbility use the rating at the same index as the role.
        internal static void BindRoleHints(Text[] labels, RectTransform panel, Func<Catalog.Champion> current)
        {
            for (int i = 0; i < labels.Length; ++i)
            {
                int index = i;
                BindTag(labels[i], panel, () =>
                {
                    var hero = current();
                    var role = hero.Roles[index];
                    int rating = hero.RoleRatings[index];
                    return Localize($"评分 {rating}", $"Rating {rating}") + "\n" + Description(role);
                });
            }
        }

        private static void BindTag(Text label, RectTransform panel, Func<string> describe)
        {
            var target = label.transform.parent.GetComponent<Image>();
            var source = target != null ? (Graphic)target : label;
            source.raycastTarget = true;
            source.gameObject.AddComponent<LegacyOpeningTrainingHint>().BindText(panel, null, null, describe);
        }

        private static string Description(string key) => key switch
        {
            "Fighters" => Localize("兼顾防御和输出，保护队友免受刺客威胁。", "Balances damage and defense, protecting allies from assassins."),
            "Master" => Localize("擅长在短时间内造成大量伤害。", "Deals heavy burst damage."),
            "Assassin" => Localize("突入敌方后排，威胁法师和射手。", "Dives into the back line to threaten mages and marksmen."),
            "Tank" => Localize("依靠强大的防御能力，保护队友免受刺客威胁。", "Uses strong defenses to protect allies from assassins."),
            "Shooter" => Localize("擅长持续造成大量伤害。", "Deals high sustained damage."),
            "Support" => Localize("支援和保护队内的法师、射手等输出英雄。", "Supports and protects damage dealers such as mages and marksmen."),
            "EarlyTerm" => Localize("在比赛前期作用较大。", "Strongest in the early game."),
            "MidTerm" => Localize("在比赛中期作用较大。", "Strongest in the mid game."),
            "LateTerm" => Localize("在比赛后期作用较大。", "Strongest in the late game."),
            "Low" => Localize("经济较低也能发挥作用。", "Effective even with little gold."),
            "Medium" => Localize("需要一定的经济才能发挥作用。", "Needs a moderate amount of gold to be effective."),
            "High" => Localize("需要大量经济才能发挥作用。", "Needs a lot of gold to be effective."),
            _ => throw new ArgumentException($"Unknown hero description {key}.", nameof(key))
        };

        // Passive hover previews reuse the artwork and must never become pointer targets themselves.
        internal void EnableHints(Transform owner)
        {
            if (traitHint != null) return;
            traitHint = LegacyOpeningTrainingHint.Create(owner, heroName.font, "Hero Attribute Hint");
            BindRoleHints(roles, traitHint, () => currentHero);
            for (int i = 0; i < strongTerms.Length; ++i)
            {
                int index = i;
                var label = strongTerms[i];
                label.raycastTarget = true;
                label.gameObject.AddComponent<LegacyOpeningTrainingHint>().BindText(traitHint, null, null,
                    () => Description(currentHero.StrongTerms[index]));
            }
            BindTag(equipment, traitHint, () => Description(currentHero.GoldNeed));
        }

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
            currentHero = hero;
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
