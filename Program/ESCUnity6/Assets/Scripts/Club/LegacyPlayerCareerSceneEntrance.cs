using UnityEngine;

namespace ESportsClub.Club
{
    // The free-time panel also runs without a story controller (e.g. imported day previews).
    internal sealed class LegacyPlayerCareerSceneEntrance : MonoBehaviour
    {
        private RectTransform visitors, items;
        private Vector2 visitorsOrigin, itemsOrigin;
        private float start;
        internal bool Playing { get; private set; }

        internal void Play(RectTransform contacts, RectTransform actions)
        {
            Stop();
            visitors = contacts;
            items = actions;
            visitorsOrigin = visitors.anchoredPosition;
            itemsOrigin = items.anchoredPosition;
            start = Time.unscaledTime;
            Playing = true;
            Update();
        }

        private void Update()
        {
            if (!Playing)
                return;
            // UICareerMain: one second of OutExpo, from below for visitors and right for items.
            float elapsed = Time.unscaledTime - start;
            if (elapsed >= 1f)
            {
                Stop();
                return;
            }
            float delta = 300f * Mathf.Pow(2f, -10f * elapsed);
            visitors.anchoredPosition = visitorsOrigin + Vector2.down * delta;
            items.anchoredPosition = itemsOrigin + Vector2.right * delta;
        }

        private void OnDisable() => Stop();

        internal void Stop()
        {
            if (!Playing)
                return;
            visitors.anchoredPosition = visitorsOrigin;
            items.anchoredPosition = itemsOrigin;
            Playing = false;
        }
    }
}
