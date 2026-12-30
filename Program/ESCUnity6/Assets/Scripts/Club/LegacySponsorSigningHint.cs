using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    // Only handle hover. Selection belongs to the card and scrolling to its viewport.
    public sealed class LegacySponsorSigningHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private GameObject hint;
        private Text details;
        private Transform costCard;
        private Font costFont;
        private string costText;
        private bool listing;

        internal void Bind(Transform card, Font font, string breakdown)
        {
            if (!hint)
            {
                hint = LegacyOpeningCareerMenu.Instantiate("UI/Club/SponsorMail/UIHint", card,
                    "Sponsor Signing Hint", font);
                var rect = (RectTransform)hint.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.sizeDelta = new Vector2(330, 98);
                rect.anchoredPosition = new Vector2(0, -72);
                details = hint.transform.Find("content/content").GetComponent<Text>();
                foreach (var graphic in card.Find("select").GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
            }
            details.text = breakdown;
            hint.SetActive(false);
        }

        internal void BindListing(Transform panel, Font font, string reason)
        {
            listing = true;
            BindCost(panel, font, reason);
            enabled = !string.IsNullOrEmpty(reason);
        }

        internal void BindCost(Transform card, Font font, string text)
        {
            (costCard, costFont, costText) = (card, font, text);
            if (!TryGetComponent<Graphic>(out _))
                gameObject.AddComponent<Image>().color = Color.clear;
            if (hint)
            {
                details.text = text;
                hint.SetActive(false);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!isActiveAndEnabled)
                return;
            // Build on first hover, not for every product in the unlock catalog.
            if (!hint && costCard)
            {
                hint = LegacyOpeningCareerMenu.Instantiate("UI/Club/SponsorMail/UIHint", costCard,
                    listing ? "Contract Listing Hint" : "Business Cost Hint", costFont);
                var rect = (RectTransform)hint.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
                rect.sizeDelta = new Vector2(330, 78);
                rect.anchoredPosition = listing ? new Vector2(216, -89) :
                    new Vector2(((RectTransform)transform.parent).anchoredPosition.x, -44);
                foreach (var layer in rect.GetComponentsInChildren<Graphic>(true))
                    layer.raycastTarget = false;
                rect.Find("content").GetComponent<RectTransform>().sizeDelta = rect.sizeDelta;
                details = rect.Find("content/content").GetComponent<Text>();
                details.supportRichText = false;
                if (listing)
                {
                    details.resizeTextMinSize = 14;
                    details.resizeTextMaxSize = 20;
                    details.resizeTextForBestFit = true;
                }
                details.text = costText;
            }
            if (hint)
                hint.SetActive(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (hint)
                hint.SetActive(false);
        }

        private void OnDisable()
        {
            if (hint)
                hint.SetActive(false);
        }
    }
}
