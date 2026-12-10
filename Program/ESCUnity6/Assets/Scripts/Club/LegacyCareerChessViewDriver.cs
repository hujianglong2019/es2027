using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ESportsClub.Club
{
    internal sealed class LegacyCareerChessViewDriver : MonoBehaviour, IPointerClickHandler, IPointerMoveHandler, IPointerExitHandler
    {
        private Action<float> tick;
        private Action<Vector2> click;
        private Action<Vector2?> hover;
        private Action dispose;
        private RectTransform surface;

        internal void Bind(Action<float> tick, Action<Vector2> click, Action<Vector2?> hover, Action dispose)
        {
            this.tick = tick;
            this.click = click;
            this.hover = hover;
            this.dispose = dispose;
            surface = (RectTransform)transform;
        }

        private void Update() => tick?.Invoke(Time.unscaledDeltaTime);
        private void OnDestroy() => dispose?.Invoke();

        public void OnPointerClick(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left && TryRead(data.position, data.pressEventCamera, out var point))
                click?.Invoke(point);
        }

        public void OnPointerMove(PointerEventData data) =>
            hover?.Invoke(TryRead(data.position, data.enterEventCamera, out var point) ? point : (Vector2?)null);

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