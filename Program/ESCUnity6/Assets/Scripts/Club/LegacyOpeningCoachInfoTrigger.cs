using UnityEngine;
using UnityEngine.EventSystems;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningCoachInfoTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private LegacyOpeningCoachRow row;

        public void OnPointerEnter(PointerEventData eventData) => row.ShowInfo((RectTransform)transform);
        public void OnPointerExit(PointerEventData eventData) => row.HideInfo((RectTransform)transform);

        private void OnDisable() => row.HideInfo((RectTransform)transform);
    }
}
