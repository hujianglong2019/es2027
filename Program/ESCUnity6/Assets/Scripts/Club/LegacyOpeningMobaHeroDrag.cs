using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMobaHeroDrag
    {
        private readonly RectTransform plane;
        private readonly Image ghost;

        internal LegacyOpeningMobaHeroDrag(RectTransform plane)
        {
            this.plane = plane;
            var dragObject = new GameObject("Dragged champion", typeof(RectTransform), typeof(Image));
            dragObject.transform.SetParent(plane, false);
            ghost = dragObject.GetComponent<Image>();
            ghost.raycastTarget = false;
            Stop();
        }

        internal void Start(Sprite portrait, PointerEventData pointer)
        {
            ghost.sprite = portrait;
            ghost.SetNativeSize();
            ghost.gameObject.SetActive(true);
            Move(pointer);
        }

        internal void Move(PointerEventData pointer)
        {
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(plane, pointer.position, pointer.pressEventCamera, out var position))
                ghost.rectTransform.position = position;
        }

        internal int Finish(PointerEventData pointer, IReadOnlyList<RectTransform> targets)
        {
            int nearest = -1;
            float minDistance = 50f * 50f;
            for (int i = 0; i < targets.Count; i++)
            {
                var area = targets[i];
                if (!area.gameObject.activeInHierarchy)
                    continue;
                var center = RectTransformUtility.WorldToScreenPoint(pointer.pressEventCamera, area.position);
                float distance = (pointer.position - center).sqrMagnitude;
                if (distance <= minDistance && (nearest == -1 || distance < minDistance))
                {
                    nearest = i;
                    minDistance = distance;
                }
            }
            Stop();
            return nearest;
        }

        internal void Stop() => ghost.gameObject.SetActive(false);
    }
}
