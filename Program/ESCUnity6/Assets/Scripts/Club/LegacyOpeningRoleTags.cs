using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    // UIMultilayerTag uses the front badge at rest and fans out other positions on hover.
    internal sealed class LegacyOpeningRoleTags : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Vector2[] offsets;
        private int sibling;

        internal void Collapse()
        {
            if (offsets == null)
            {
                sibling = transform.GetSiblingIndex();
                offsets = new Vector2[transform.childCount];
                for (int i = 0; i < offsets.Length; i++)
                    offsets[i] = Tag(i).anchoredPosition;
                foreach (var button in GetComponentsInChildren<Button>(true))
                    button.enabled = false;
            }
            for (int i = 1; i < offsets.Length; i++)
                Tag(i).anchoredPosition = offsets[i];
            transform.SetSiblingIndex(sibling);
        }

        private RectTransform Tag(int index) => (RectTransform)transform.Find("Position" + (index + 1));

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (offsets == null || offsets.Length < 2 || !Tag(1).gameObject.activeSelf)
                return;
            transform.SetAsLastSibling();
            for (int i = 1; i < offsets.Length; i++)
                Tag(i).anchoredPosition = offsets[0] + Vector2.right * (Tag(0).rect.width * i);
        }

        public void OnPointerExit(PointerEventData eventData) => Collapse();
    }
}
