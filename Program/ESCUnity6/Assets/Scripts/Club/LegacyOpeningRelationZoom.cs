using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    // Keep drag events on the original ScrollRect. Its viewport consumes only the wheel.
    internal sealed class LegacyOpeningRelationZoom : MonoBehaviour, IScrollHandler
    {
        private ScrollRect graph;
        internal void Bind(ScrollRect owner) => graph = owner;

        public void OnScroll(PointerEventData data)
        {
            if (graph == null || !graph.IsActive() || data.scrollDelta.y == 0)
                return;
            var content = graph.content;
            float previous = content.localScale.x;
            // UIScrollRectScaler defaults to .5. ShowGraph already fits the default view to the roster.
            float scale = Mathf.Clamp(previous * .5f + data.scrollDelta.y * graph.scrollSensitivity, .4f, 1f) * 2;
            if (Mathf.Approximately(previous, scale))
                return;
            var viewport = graph.viewport;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, data.position,
                    data.enterEventCamera, out var point))
                return;

            graph.StopMovement();
            // Both content anchors and its pivot are at the upper left. Keep the player under the pointer.
            var cursor = point - new Vector2(viewport.rect.xMin, viewport.rect.yMax);
            var offset = cursor + (content.anchoredPosition - cursor) * (scale / previous);
            var extent = Vector2.Max(Vector2.zero, content.rect.size * scale - viewport.rect.size);
            content.localScale = Vector3.one * scale;
            content.anchoredPosition = new Vector2(Mathf.Clamp(offset.x, -extent.x, 0),
                Mathf.Clamp(offset.y, 0, extent.y));
            data.Use();
        }
    }
}
