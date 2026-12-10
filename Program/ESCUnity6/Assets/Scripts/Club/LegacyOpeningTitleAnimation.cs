using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningTitleAnimation : MonoBehaviour
    {
        private const float Destination = 470f;
        private const float Duration = .5f;
        private RectTransform panel;
        private float elapsed;

        internal void Enter(RectTransform target, bool animate)
        {
            panel = animate ? target : null;
            elapsed = 0;
            SetX(target, animate ? 0f : Destination);
        }

        private void Update()
        {
            if (panel == null)
                return;
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / Duration);
            SetX(panel, progress == 1f ? Destination : Destination * (1f - Mathf.Pow(2f, -10f * progress)));
            if (progress == 1f)
                panel = null;
        }

        private static void SetX(RectTransform target, float x) =>
            target.anchoredPosition = new Vector2(x, target.anchoredPosition.y);
    }
}
