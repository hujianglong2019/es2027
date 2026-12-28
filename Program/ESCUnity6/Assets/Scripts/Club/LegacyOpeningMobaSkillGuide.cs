using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaSkillGuide : MonoBehaviour
    {
        [Serializable]
        private struct Explanation
        {
            public ScrollRect scroll;
            public TextMeshProUGUI label;
        }

        [SerializeField] private Button close;
        [SerializeField] private Explanation[] explanations;
        [SerializeField] private LegacyOpeningMobaDraftHero[] examples;

        private Action refreshLanguage;

        internal void Bind(LegacyStarterDevelopmentRules.Catalog catalog,
            Action<LegacyOpeningMobaDraftHero, int, int> showHero, Action onClose)
        {
            var captions = LegacyTitleGameSettings.BindCaptions(gameObject);
            foreach (var caption in GetComponentsInChildren<Text>(true))
            {
                caption.resizeTextForBestFit = true;
                caption.resizeTextMinSize = Math.Min(caption.fontSize, 12);
                caption.resizeTextMaxSize = caption.fontSize;
            }
            var labels = GetComponentsInChildren<TextMeshProUGUI>(true);
            var original = Array.ConvertAll(labels, label => label.text);
            var ids = new int[examples.Length];
            int example = 0;
            for (int id = 1; id < 100 && example < examples.Length; id++)
            {
                if (!catalog.ContainsChampion(id))
                    continue;
                ids[example++] = id;
            }
            if (example != examples.Length)
                throw new InvalidOperationException("The original skill guide requires three configured example heroes.");
            refreshLanguage = () =>
            {
                captions();
                for (int i = 0; i < labels.Length; i++)
                {
                    var label = labels[i];
                    label.text = LegacyTitleGameSettings.English ? EnglishCopy(label.name, original[i]) : label.name switch
                    {
                        "CommonText" => "熟练度相同时，爆发系、远程系和近身系克制普通系。辅助系与普通系互不克制。",
                        "SupportText" => "熟练度相同时，辅助系不会被普通系技巧限制，也与" +
                            "<sprite name=\"Dart\"> <sprite name=\"RemotePoke\"> <sprite name=\"MeleeAttack\"> 这三系互不克制。",
                        _ => original[i]
                    };
                    if (label.name.EndsWith("Name", StringComparison.Ordinal))
                    {
                        label.enableAutoSizing = true;
                        label.fontSizeMin = 12;
                        label.fontSizeMax = 18;
                    }
                }
                for (int i = 0; i < ids.Length; i++)
                    showHero(examples[i], ids[i], 5 - i);
            };
            close.onClick.AddListener(() => onClose());
        }

        private static string EnglishCopy(string name, string original) => name switch
        {
            "PokeName" => "Ranged",
            "CommonName" => "Normal",
            "MeleeName" => "Melee",
            "DartName" => "Burst",
            "SupportName" => "Support",
            "HeroText" => "A hero's roles determine which skills they can use. Skills determine mastery. " +
                "Higher mastery can weaken an opponent and suppress their skill.",
            "Text" => "Skill types counter one another. A counter can disable the opposing skill and weaken its hero.",
            "CommonText" => "At equal mastery, Burst, Ranged and Melee counter Normal. Support and Normal do not counter each other.",
            "SupportText" => "At equal mastery, Normal skills cannot counter Support. Support has no type advantage or disadvantage against " +
                "<sprite name=\"Dart\"> <sprite name=\"RemotePoke\"> <sprite name=\"MeleeAttack\"> " +
                "(Burst, Ranged and Melee).",
            _ => original
        };

        internal void Show()
        {
            gameObject.SetActive(true);
            refreshLanguage();
            foreach (var explanation in explanations)
            {
                var label = explanation.label;
                var scroll = explanation.scroll;
                float height = Mathf.Ceil(label.GetPreferredValues(label.text, label.rectTransform.rect.width, 0).y);
                label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                scroll.StopMovement();
                scroll.verticalNormalizedPosition = 1f;
            }
        }
    }
}
