using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal static class LegacyPlayerCareerLoadPanel
    {
        private const float Seconds = 5f;

        private static readonly string[] ProfileTips =
        {
            "Tip: Players spend Spirit to use talents in matches.",
            $"Tip: Each ladder game costs {LegacyPlayerCareer.LadderStaminaCost} stamina and adds " +
                $"{LegacyPlayerCareer.LadderStressCost} stress.",
            "Tip: Improve your relationships to boost attributes and unlock player talents.",
            "Tip: Talk to your coach and play ladder games for a chance at bonus rewards.",
            "Tip: Relationships and ladder games unlock effects you can combine to develop unique hero skills."
        };

        internal static string[] LoadingTips(bool practice)
        {
            if (LegacyTitleGameSettings.English)
                return practice ? LegacyOpeningMobaFinishView.MobaTips : ProfileTips;
            return Resources.Load<TextAsset>(practice ? "PlayerCareer/Practice/match_loading_tips" :
                "PlayerCareer/career_loading_tips").text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        }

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
            string[] tips = LoadingTips(false);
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
