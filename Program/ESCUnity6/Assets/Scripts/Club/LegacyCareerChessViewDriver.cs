using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ESportsClub.Club
{
    internal sealed class LegacyCareerChessViewDriver : MonoBehaviour, IPointerClickHandler, IPointerMoveHandler,
        IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        private Action<float> tick;
        private Action<Vector2> click, inspect;
        private Action<Vector2?> hover;
        private Action<float, float, Vector2?> adjustView;
        private bool rotating;
        private Action dispose;
        private RectTransform surface;

        internal void Bind(Action<float> tick, Action<Vector2> click, Action<Vector2?> hover, Action dispose,
            Action<Vector2> inspect = null, Action<float, float, Vector2?> adjustView = null)
        {
            this.tick = tick;
            this.click = click;
            this.inspect = inspect;
            this.adjustView = adjustView;
            this.hover = hover;
            this.dispose = dispose;
            surface = (RectTransform)transform;
        }

        private void Update() => tick?.Invoke(Time.unscaledDeltaTime);
        private void OnDestroy() => dispose?.Invoke();
        private void OnDisable() => rotating = false;

        public void OnBeginDrag(PointerEventData data)
        {
            if (adjustView == null || data.button != PointerEventData.InputButton.Right)
                return;
            rotating = true;
            data.eligibleForClick = false;
        }

        public void OnDrag(PointerEventData data)
        {
            if (rotating && data.button == PointerEventData.InputButton.Right && data.delta.x != 0)
                adjustView(360f * data.delta.x / Mathf.Max(1, Screen.width), 0, null);
        }

        public void OnEndDrag(PointerEventData data)
        {
            if (!rotating || data.button != PointerEventData.InputButton.Right)
                return;
            rotating = false;
            OnPointerMove(data);
        }

        public void OnScroll(PointerEventData data)
        {
            if (!rotating && data.scrollDelta.y != 0 && TryRead(data.position, data.enterEventCamera, out var point))
                adjustView?.Invoke(0, data.scrollDelta.y, point);
        }

        public void OnPointerClick(PointerEventData data)
        {
            if (rotating || !TryRead(data.position, data.pressEventCamera, out var point))
                return;
            if (data.button == PointerEventData.InputButton.Right)
                inspect?.Invoke(point);
            else if (data.button == PointerEventData.InputButton.Left)
                click?.Invoke(point);
        }

        public void OnPointerMove(PointerEventData data)
        {
            if (!rotating)
                hover?.Invoke(TryRead(data.position, data.enterEventCamera, out var point) ? point : (Vector2?)null);
        }

        public void OnPointerExit(PointerEventData data) => hover?.Invoke(null);

        private bool TryRead(Vector2 screen, Camera camera, out Vector2 point)
        {
            point = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(surface, screen, camera, out var local))
                return false;
            point = Rect.PointToNormalized(surface.rect, local);
            return surface.rect.Contains(local);
        }
    }
}
