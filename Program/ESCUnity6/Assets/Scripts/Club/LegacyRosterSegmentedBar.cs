using UnityEngine;

namespace ESportsClub.Club
{
    public sealed class LegacyRosterSegmentedBar : MonoBehaviour
    {
        [SerializeField] private RectTransform[] segments;
        [SerializeField] private RectTransform fill;

        internal void Show(float fraction)
        {
            float remaining = Mathf.Clamp01(fraction);
            float weight = 1f / segments.Length;
            int segment = 0;
            while (segment < segments.Length - 1 && remaining > weight)
            {
                remaining -= weight;
                segment++;
            }
            var rect = segments[segment];
            float width = rect.anchoredPosition.x + rect.sizeDelta.x * segments.Length * Mathf.Min(remaining, weight);
            fill.sizeDelta = new Vector2(width, fill.sizeDelta.y);
        }
    }
}
