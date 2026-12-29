using UnityEngine;

namespace ESportsClub.Club
{
    // UICareerSNSPhone.Open animates the feed and (only outside dialogue) its close button.
    internal sealed class LegacyPlayerCareerSocialSlide : MonoBehaviour
    {
        private RectTransform feed, close;
        private float start;
        internal bool Ready => !enabled;

        internal void Play(RectTransform panel, RectTransform back)
        {
            feed = panel;
            close = back;
            start = Time.unscaledTime;
            enabled = true;
            Place(0);
        }

        private void Update()
        {
            float time = Mathf.Clamp01(Time.unscaledTime - start);
            Place(time * (2f - time)); // One-second OutQuad.
            if (time >= 1f)
                enabled = false;
        }

        private void Place(float t)
        {
            feed.anchoredPosition = new Vector2(Mathf.Lerp(-285, 307, t), -14);
            close.anchoredPosition = new Vector2(Mathf.Lerp(300, 0, t), close.anchoredPosition.y);
        }
    }
}
