using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal static class LegacyPlayerCareerLoadPanel
    {
        private const float Seconds = 5f;

        internal static IEnumerator Show(Transform parent, Action open)
        {
            var panel = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/career_loading"), parent, false);
            panel.name = "Player Career Profile Loading";
            panel.transform.SetAsLastSibling();
            var group = panel.AddComponent<CanvasGroup>();
            group.ignoreParentGroups = true;
            var spinner = panel.transform.Find("bg");
            var progress = (RectTransform)panel.transform.Find("process");
            var value = panel.transform.Find("title").GetComponent<Text>();
            string[] tips = Resources.Load<TextAsset>("PlayerCareer/career_loading_tips").text
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            panel.transform.Find("tip").GetComponent<Text>().text = tips[UnityEngine.Random.Range(0, tips.Length)];
            try
            {
                for (float elapsed = 0; elapsed < Seconds; elapsed += Time.unscaledDeltaTime)
                {
                    Render(elapsed / Seconds);
                    spinner.Rotate(0, 0, -600f * Time.unscaledDeltaTime);
                    yield return null;
                }
                Render(1f);
                yield return null;
                open();
            }
            finally
            {
                panel.SetActive(false);
                UnityEngine.Object.Destroy(panel);
            }

            void Render(float fraction)
            {
                var area = (RectTransform)panel.transform;
                progress.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, area.rect.width * fraction);
                value.text = $"{Mathf.FloorToInt(fraction * 100)}%";
            }
        }
    }
}
