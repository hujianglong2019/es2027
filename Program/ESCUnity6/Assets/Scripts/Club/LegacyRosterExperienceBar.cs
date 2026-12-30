using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyRosterExperienceBar : MonoBehaviour
    {
        [SerializeField] private GridLayoutGroup front, background;
        [SerializeField] private RectTransform frontTemplate, backgroundTemplate, backgroundMask;

        internal static LegacyRosterExperienceBar BindOriginal(Transform panel)
        {
            var bar = panel.gameObject.AddComponent<LegacyRosterExperienceBar>();
            bar.front = panel.Find("UIbarFront").GetComponent<GridLayoutGroup>();
            bar.background = panel.Find("UIbarBG").GetComponent<GridLayoutGroup>();
            bar.frontTemplate = (RectTransform)panel.Find("frontItem");
            bar.backgroundTemplate = (RectTransform)panel.Find("bgItem");
            return bar;
        }

        internal void ShowGain(float current, float capacity, float amount)
        {
            Show(current, capacity);
            for (int i = 0; i < front.transform.childCount; i++)
            {
                var cell = front.transform.GetChild(i).GetComponent<Image>();
                cell.color = i >= Mathf.Max(0, current - amount)
                    ? new Color32(145, 240, 36, 255) : frontTemplate.GetComponent<Image>().color;
            }
        }

        internal void Show(float current, float capacity)
        {
            int totalCells = Mathf.CeilToInt(capacity);
            ShowCells(background, backgroundTemplate, totalCells);
            ShowCells(front, frontTemplate, Mathf.CeilToInt(current));
            float whole = Mathf.Floor(current);
            float width = whole * (front.cellSize.x + front.spacing.x) + (current - whole) * front.cellSize.x;
            var mask = (RectTransform)front.transform;
            mask.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            if (backgroundMask != null)
            {
                float capacityWidth = Mathf.Floor(capacity) * (background.cellSize.x + background.spacing.x) +
                    (capacity - totalCells) * background.cellSize.x - background.spacing.x;
                backgroundMask.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, capacityWidth);
            }
        }

        private static void ShowCells(GridLayoutGroup grid, RectTransform template, int count)
        {
            var parent = grid.transform;
            while (parent.childCount < count)
                Instantiate(template, parent, false);

            for (int i = 0; i < parent.childCount; i++)
                parent.GetChild(i).gameObject.SetActive(i < count);
        }
    }
}
