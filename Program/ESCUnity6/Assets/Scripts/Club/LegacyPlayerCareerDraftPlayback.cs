using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ESportsClub.Club
{
    [DefaultExecutionOrder(-200)]
    internal sealed class LegacyPlayerCareerDraftPlayback : MonoBehaviour
    {
        internal Action SwitchView, OpenHeroes;
        internal Action UpdateDetail;
        internal Func<bool> CanStep;
        private int stepFrame = -1;
        internal bool CaptureReturn()
        {
            if (!CanStep()) return false;
            ClearSelection();
            stepFrame = Time.frameCount;
            return true;
        }

        internal bool TakeReturn()
        {
            if (stepFrame != Time.frameCount) return false;
            stepFrame = -1;
            return true;
        }

        private Action next;
        private float time;

        internal void Schedule(Action turn, float delay = .12f)
        {
            next = turn;
            time = Time.unscaledTime + delay;
        }

        private void Update()
        {
            UpdateDetail?.Invoke();
            // Capture before Submit. The career view dispatches Return once, before it can
            // advance the duties screen that replaces this board on the same frame.
            if (Input.GetKeyDown(KeyCode.Return) && CaptureReturn())
                return;
            if (Input.GetKeyDown(KeyCode.A))
                SwitchView?.Invoke();
            else if (Input.GetKeyDown(KeyCode.Space))
            {
                // Space is also mapped to Submit. Do not click the last selected card after opening or confirming.
                ClearSelection();
                OpenHeroes?.Invoke();
            }
            if (next == null || Time.unscaledTime < time)
                return;
            var turn = next;
            next = null;
            turn();
        }

        private void ClearSelection()
        {
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject != null &&
                events.currentSelectedGameObject.transform.IsChildOf(transform))
                events.SetSelectedGameObject(null);
        }

        private void OnDisable()
        {
            next = null;
            stepFrame = -1;
        }
    }
}
