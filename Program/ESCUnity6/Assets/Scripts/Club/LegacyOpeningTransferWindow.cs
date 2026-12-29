using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal static class LegacyOpeningTransferWindow
    {
        // Preserve each underlying selection without compositing its sheet and shade again.
        internal static void Cover(RectTransform root, bool covered)
        {
            if (!root.TryGetComponent(out CanvasGroup layer))
                layer = root.gameObject.AddComponent<CanvasGroup>();
            layer.alpha = covered ? 0 : 1;
            layer.blocksRaycasts = !covered;
            layer.interactable = !covered;
        }

        internal static void Resize(RectTransform root, RectTransform panel, bool original)
        {
            var size = root.rect.size;
            float scale = size.x > 0 && size.y > 0
                ? original ? Mathf.Min(size.x / 1920f, size.y / 1080f)
                    : Mathf.Min(1, size.x / 1120, size.y / 810) : 1;
            panel.localScale = Vector3.one * scale;
            panel.sizeDelta = new Vector2(1095, original ? 875 : 795);
            panel.anchoredPosition = original ? new Vector2(-76, -8) * scale : Vector2.zero;
            root.GetComponent<Image>().color = new Color(.035f, .05f, .08f, original ? .32f : .78f);
        }
    }
}
