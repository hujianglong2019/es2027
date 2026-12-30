using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyRosterFoldout : MonoBehaviour
    {
        [SerializeField] private Button toggle;
        [SerializeField] private RectTransform arrow, panel;
        [SerializeField] private float collapsedHeight, expandedHeight;
        private bool expanded = true;

        private void Awake()
        {
            SetExpanded(true);
            toggle.onClick.AddListener(() => SetExpanded(!expanded));
        }

        internal event System.Action HeightChanged;

        private void Update()
        {
            float target = expanded ? expandedHeight : collapsedHeight;
            if (panel.sizeDelta.y == target)
                return;
            SetHeight(panel, Mathf.MoveTowards(panel.sizeDelta.y, target, 50f));
            HeightChanged?.Invoke();
        }

        internal void ResizeExpanded(float height, bool reset = false)
        {
            if (!reset && expandedHeight == height)
                return;
            expandedHeight = height;
            SetExpanded(true);
            SetHeight(panel, height);
        }

        internal static void SetHeight(RectTransform rect, float height)
        {
            if (rect.sizeDelta.y != height)
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
        }

        private void SetExpanded(bool show)
        {
            expanded = show;
            arrow.localEulerAngles = new Vector3(0, 0, show ? 270 : 0);
        }
    }

    internal static class LegacyRosterPanelLayout
    {
        internal static void Arrange(RectTransform content, float gap)
        {
            float height = 0;
            foreach (RectTransform section in content)
            {
                if (!section.gameObject.activeSelf)
                    continue;
                if (height > 0)
                    height += gap;
                section.anchoredPosition = new Vector2(0, -height);
                height += section.sizeDelta.y;
            }
            if (content.sizeDelta.y != height)
                content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }
    }
}
