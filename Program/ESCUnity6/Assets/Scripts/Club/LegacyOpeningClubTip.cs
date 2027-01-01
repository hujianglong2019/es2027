using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    // UITipsElement shows a non-blocking card beside its control, flipping at canvas edges.
    internal sealed class LegacyOpeningClubTip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private RectTransform overlay, card;
        private Text heading, body;

        internal static LegacyOpeningClubTip Bind(Button source, RectTransform host, Font font, string name)
        {
            var tip = Bind(source.image, host, font, name);
            source.onClick.AddListener(tip.Show);
            return tip;
        }

        internal static LegacyOpeningClubTip Bind(Image source, RectTransform host, Font font, string name)
        {
            source.raycastTarget = true;
            var tip = source.gameObject.AddComponent<LegacyOpeningClubTip>();
            tip.overlay = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/club_tips",
                host, name + " Hint", font).transform;
            tip.card = (RectTransform)tip.overlay.Find("content");
            tip.heading = tip.card.Find("title/title").GetComponent<Text>();
            tip.body = tip.card.Find("content").GetComponent<Text>();
            tip.card.Find("title/icon").GetComponent<Image>().sprite = source.sprite;
            foreach (var graphic in tip.overlay.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            tip.Hide();
            return tip;
        }

        internal void SetText(string title, string description)
        {
            Hide();
            heading.text = title;
            body.text = description;
        }

        private void Show()
        {
            if (!isActiveAndEnabled || string.IsNullOrEmpty(body.text))
                return;
            overlay.SetAsLastSibling();
            overlay.gameObject.SetActive(true);
            var anchor = (RectTransform)transform;
            Vector2 point = overlay.InverseTransformPoint(anchor.TransformPoint(anchor.rect.center));
            float gap = overlay.InverseTransformVector(anchor.TransformVector(Vector3.right * anchor.rect.width)).magnitude / 2;
            float width = card.rect.width;
            float height = Mathf.Ceil(body.preferredHeight) + 100;
            card.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            var bounds = overlay.rect;
            float x = point.x + gap + width > bounds.xMax ? point.x - gap - width : point.x + gap;
            float y = point.y - height < bounds.yMin ? point.y : point.y - height;
            card.localPosition = new Vector2(Mathf.Clamp(x, bounds.xMin, bounds.xMax - width) + width / 2,
                Mathf.Clamp(y, bounds.yMin, bounds.yMax - height) + height / 2);
        }

        private void Hide()
        {
            if (overlay != null)
                overlay.gameObject.SetActive(false);
        }

        public void OnPointerEnter(PointerEventData eventData) => Show();
        public void OnPointerExit(PointerEventData eventData) => Hide();
        private void OnDisable() => Hide();
    }
}
