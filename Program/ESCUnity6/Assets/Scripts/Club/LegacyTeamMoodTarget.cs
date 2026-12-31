using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    // A click is opt-in. Hover-only targets must still let their row and list handle input.
    internal sealed class LegacyTeamMoodTarget : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal Action Show, Hide;
        private Action clicked;

        internal void BindClick(Image icon, Action action)
        {
            if (clicked == null)
            {
                var button = icon.GetComponent<Button>() ?? icon.gameObject.AddComponent<Button>();
                button.targetGraphic = icon;
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => clicked?.Invoke());
            }
            clicked = action;
        }

        public void OnPointerEnter(PointerEventData eventData) => Show?.Invoke();
        public void OnPointerExit(PointerEventData eventData) => Hide?.Invoke();
        private void OnDisable() => Hide?.Invoke();
    }
}
