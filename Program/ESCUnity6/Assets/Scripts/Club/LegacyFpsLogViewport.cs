using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    // The original translucent match log overlaps the south-west corner of the map.
    // Keep scrolling between markers and give a live marker priority inside its own bounds.
    internal sealed class LegacyFpsLogViewport : MonoBehaviour, ICanvasRaycastFilter
    {
        internal Image[,] Markers;

        public bool IsRaycastLocationValid(Vector2 point, Camera eventCamera)
        {
            if (Markers == null)
                return true;
            foreach (var marker in Markers)
            {
                if (marker != null && marker.isActiveAndEnabled && marker.raycastTarget &&
                    RectTransformUtility.RectangleContainsScreenPoint(marker.rectTransform, point, eventCamera))
                    return false;
            }
            return true;
        }
    }
}
