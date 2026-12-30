using System.Collections;
using UnityEngine;

namespace ESportsClub.Club
{
    // The converted career panels have the original layout, but no legacy tween components.
    internal sealed class LegacyPlayerCareerPanelEntrance : MonoBehaviour
    {
        private CanvasGroup group;
        private RectTransform match;
        private float duration, delay;

        internal static void Attach(GameObject panel, bool nextMatch = false, float duration = .5f, float delay = 0)
        {
            var effect = panel.AddComponent<LegacyPlayerCareerPanelEntrance>();
            if (!panel.TryGetComponent(out effect.group))
                effect.group = panel.AddComponent<CanvasGroup>();
            effect.duration = duration;
            effect.delay = delay;
            if (nextMatch)
                effect.match = (RectTransform)panel.transform;
            if (panel.activeInHierarchy)
                effect.Play();
        }

        private void OnEnable()
        {
            if (group != null)
                Play();
        }

        private void Play()
        {
            if (Application.isPlaying)
                StartCoroutine(Enter());
            else
                Place(0f);
        }

        private IEnumerator Enter()
        {
            // UICareerMain/Match slides from x=600 using OutExpo. Status and team use DOFade (OutQuad).
            if (delay > 0)
            {
                Place(1f);
                yield return new WaitForSecondsRealtime(delay);
            }
            float start = Time.unscaledTime;
            for (float t = 0; t < 1; t = (Time.unscaledTime - start) / duration)
            {
                Place(match != null ? Mathf.Pow(2f, -10f * t) : (1f - t) * (1f - t));
                yield return null;
            }
            Place(0f);
        }

        private void Place(float remaining)
        {
            group.alpha = 1f - remaining;
            if (match != null)
                match.anchoredPosition = new Vector2(600f * remaining, 0);
        }
    }
}
