using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyRosterExperienceBar : MonoBehaviour
    {
        [SerializeField] private GridLayoutGroup front, background;
        [SerializeField] private RectTransform frontTemplate, backgroundTemplate;

        internal void Show(int current, int capacity)
        {
            ShowCells(background, backgroundTemplate, capacity);
            ShowCells(front, frontTemplate, current);
            var mask = (RectTransform)front.transform;
            mask.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, current * (front.cellSize.x + front.spacing.x));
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
