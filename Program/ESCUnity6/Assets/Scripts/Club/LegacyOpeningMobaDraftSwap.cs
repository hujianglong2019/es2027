using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMobaDraftSwap : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal sealed class Session
        {
            private readonly LegacyOpeningMobaHeroDrag drag;
            private readonly RectTransform[] targets;
            private readonly Action<int, int> swap;
            private readonly Action close;
            private int source = -1;
            private int pointerId;

            internal Session(RectTransform board, Image[] portraits, Action<int, int> swap, Action<int> open, Action close)
            {
                this.swap = swap;
                this.close = close;
                drag = new LegacyOpeningMobaHeroDrag(board);
                targets = portraits.Select(portrait => portrait.rectTransform).ToArray();
                for (int i = 0; i < portraits.Length; i++)
                {
                    var portrait = portraits[i];
                    portrait.raycastTarget = true;
                    int slot = i;
                    var button = portrait.gameObject.AddComponent<Button>();
                    button.targetGraphic = portrait;
                    button.onClick.AddListener(() => open(slot));
                    var handler = portrait.gameObject.AddComponent<LegacyOpeningMobaDraftSwap>();
                    handler.session = this;
                    handler.portrait = portrait;
                    handler.position = i;
                }
            }

            internal void Begin(int position, Sprite portrait, PointerEventData pointer)
            {
                if (source >= 0 || pointer.button != PointerEventData.InputButton.Left)
                    return;
                // Click and drag share the portrait. Dropping must never reopen the selector.
                close();
                pointer.eligibleForClick = false;
                source = position;
                pointerId = pointer.pointerId;
                drag.Start(portrait, pointer);
            }

            internal void Move(int position, PointerEventData pointer)
            {
                if (source == position && pointer.pointerId == pointerId)
                    drag.Move(pointer);
            }

            internal void Finish(int position, PointerEventData pointer)
            {
                if (source != position || pointer.pointerId != pointerId)
                    return;
                int second = drag.Finish(pointer, targets);
                source = -1;
                if (second >= 0 && second != position)
                    swap(position, second);
            }

            internal void Cancel()
            {
                source = -1;
                drag.Stop();
            }

            internal void Cancel(int position)
            {
                if (source == position)
                    Cancel();
            }
        }

        private Session session;
        private Image portrait;
        private int position;

        public void OnBeginDrag(PointerEventData pointer) => session.Begin(position, portrait.sprite, pointer);
        public void OnDrag(PointerEventData pointer) => session.Move(position, pointer);
        public void OnEndDrag(PointerEventData pointer) => session.Finish(position, pointer);
        private void OnDisable() => session?.Cancel(position);
    }
}
