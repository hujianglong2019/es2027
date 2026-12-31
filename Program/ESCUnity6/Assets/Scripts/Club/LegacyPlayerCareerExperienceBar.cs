using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    // The same 476-unit bar is used in the original training, ladder and match receipts.
    [DisallowMultipleComponent]
    internal sealed class LegacyPlayerCareerExperienceBar : MonoBehaviour
    {
        private const float Width = 476f;
        private const float DelayPerRow = .5f;
        private Text level;
        private RectTransform existing, earned;
        private Transform arrow;
        private CanvasGroup group;
        private RectTransform content;
        private Vector2 origin;
        private int start, shown;
        private float initial, elapsed;
        private (int Level, float Experience) target;

        internal static void Show(Transform panel, LegacyPlayerCareer career, int member, float reward, int index,
            bool revealRow = true)
        {
            var animation = panel.gameObject.AddComponent<LegacyPlayerCareerExperienceBar>();
            animation.Bind(career, member, reward, index, revealRow);
        }

        private void Bind(LegacyPlayerCareer career, int member, float reward, int index, bool revealRow)
        {
            var exp = transform.Find("EXP");
            level = transform.Find("Level").GetComponent<Text>();
            level.color = new Color32(255, 207, 57, 255);
            var caption = exp.Find("Text").GetComponent<Text>();
            caption.text = "EXP";
            var gain = exp.Find("ExpText").GetComponent<Text>();
            gain.text = $"+{Mathf.FloorToInt(reward)}";
            foreach (var text in new[] { level, caption, gain })
            {
                text.gameObject.SetActive(true);
                text.enabled = true;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            existing = (RectTransform)exp.Find("ProgressBg/Base");
            earned = (RectTransform)exp.Find("ProgressBg/Add");
            arrow = exp.Find("LevelUp");
            arrow.localScale = Vector3.one;
            arrow.gameObject.SetActive(false);
            var before = career.MemberProgress(member, 0);
            target = career.MemberProgress(member, reward);
            start = before.Level;
            initial = before.Experience / LegacyPlayerCareer.ExperienceForLevel(start);
            if (revealRow)
            {
                content = (RectTransform)transform;
                origin = content.anchoredPosition;
                group = content.parent.GetComponent<CanvasGroup>() ?? content.parent.gameObject.AddComponent<CanvasGroup>();
            }
            elapsed = -index * DelayPerRow;
            Draw(!Application.isPlaying);
        }

        private void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            Draw(false);
        }

        private void Draw(bool immediately)
        {
            // Fill one level per second. Claiming early never depends on the visual animation.
            float fraction = immediately ? 1 : Mathf.Clamp01(elapsed);
            if (group != null)
            {
                float ease = 1 - (1 - fraction) * (1 - fraction);
                group.alpha = ease;
                content.anchoredPosition = origin + Vector2.down * (200 * (1 - ease));
            }
            float end = target.Experience / LegacyPlayerCareer.ExperienceForLevel(target.Level);
            float progress = initial + Mathf.Max(0, elapsed);
            int levelOffset = Mathf.FloorToInt(progress);
            bool complete = immediately || progress >= target.Level - start + end;
            int current = complete ? target.Level : start + levelOffset;
            if (shown != current)
            {
                shown = current;
                level.text = $"Lv.{current}";
                arrow.gameObject.SetActive(current > start);
            }
            float prior = current == start ? initial : 0;
            float total = complete ? end : progress - levelOffset;
            existing.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, prior * Width);
            earned.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(0, total - prior) * Width);
            if (complete && (group == null || fraction == 1))
                enabled = false;
        }
    }
}
