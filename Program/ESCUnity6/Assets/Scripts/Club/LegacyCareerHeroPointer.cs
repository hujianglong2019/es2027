using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ESportsClub.Club
{
    // Leave drag and wheel events with the hero grid's ScrollRect.
    internal sealed class LegacyCareerHeroPointer : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler, IPointerClickHandler
    {
        private Action focus, inspect, leave;

        internal void Bind(Action focus, Action inspect)
        {
            this.focus = focus;
            this.inspect = inspect;
        }

        internal void BindPreview(Action show, Action restore)
        {
            focus = show;
            leave = restore;
        }

        public void OnPointerEnter(PointerEventData data)
        {
            if (leave == null || !data.dragging)
                focus();
        }
        public void OnPointerExit(PointerEventData data) => leave?.Invoke();
        public void OnSelect(BaseEventData data) => focus();
        public void OnDeselect(BaseEventData data) => leave?.Invoke();

        public void OnPointerClick(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Right)
                inspect?.Invoke();
        }
    }
}
