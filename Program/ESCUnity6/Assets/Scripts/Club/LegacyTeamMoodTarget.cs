using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ESportsClub.Club
{
    // Only consume hover. In particular, the morale arrow must still let the roster scroll.
    internal sealed class LegacyTeamMoodTarget : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal Action Show, Hide;

        public void OnPointerEnter(PointerEventData eventData) => Show?.Invoke();
        public void OnPointerExit(PointerEventData eventData) => Hide?.Invoke();
        private void OnDisable() => Hide?.Invoke();
    }
}
