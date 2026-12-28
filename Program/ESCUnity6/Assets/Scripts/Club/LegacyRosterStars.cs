using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyRosterStars : MonoBehaviour
    {
        private const int Count = 5;

        [SerializeField] private Image currentStar, potentialStar;
        [SerializeField] private RectTransform currentMask, potentialMask;
        private bool expanded;

        // Extracted match panels keep the original images and masks without UIOverallStar.
        internal static LegacyRosterStars Bind(Transform strip)
        {
            if (strip.TryGetComponent<LegacyRosterStars>(out var existing))
                return existing;
            var stars = strip.gameObject.AddComponent<LegacyRosterStars>();
            stars.currentMask = (RectTransform)strip.Find("starMask");
            stars.potentialMask = (RectTransform)strip.Find("bg");
            stars.currentStar = stars.currentMask.Find("star").GetComponent<Image>();
            stars.potentialStar = stars.potentialMask.Find("bgStar").GetComponent<Image>();
            return stars;
        }

        internal void Show(float potential, float current)
        {
            if (!expanded)
            {
                if (!potentialMask.TryGetComponent<Mask>(out _))
                {
                    // The original detail strip creates this invisible mask when first shown.
                    potentialMask.gameObject.AddComponent<Image>().raycastTarget = false;
                    potentialMask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                }
                Expand(currentStar);
                Expand(potentialStar);
                expanded = true;
            }
            Resize(currentMask, currentStar, current);
            Resize(potentialMask, potentialStar, potential);
        }

        private static void Expand(Image template)
        {
            var source = template.rectTransform;
            for (int i = 1; i < Count; i++)
            {
                var star = Instantiate(template, source.parent, false).rectTransform;
                star.anchoredPosition = source.anchoredPosition + new Vector2(i * source.sizeDelta.x, 0);
            }
        }

        private static void Resize(RectTransform mask, Image star, float rating)
        {
            Vector2 size = star.rectTransform.sizeDelta;
            mask.sizeDelta = new Vector2(size.x * (Mathf.Min(rating, 100f) / 100f * Count), size.y);
        }
    }
}
