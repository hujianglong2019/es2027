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

        internal void Bind(LegacyStarterDevelopmentRules.Catalog catalog,
            Action<LegacyOpeningMobaDraftHero, int, int> showHero, Action onClose)
        {
            int example = 0;
            for (int id = 1; id < 100 && example < examples.Length; id++)
            {
                if (!catalog.ContainsChampion(id))
                    continue;
                showHero(examples[example], id, 5 - example);
                example++;
            }
            if (example != examples.Length)
                throw new InvalidOperationException("The original skill guide requires three configured example heroes.");
            close.onClick.AddListener(() => onClose());
        }

        internal void Show()
        {
            gameObject.SetActive(true);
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
