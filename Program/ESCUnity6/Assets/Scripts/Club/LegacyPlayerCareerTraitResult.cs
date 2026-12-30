using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    // UICareerResult/Ability presents an already committed change, including after a reload.
    internal sealed class LegacyPlayerCareerTraitResult
    {
        private static readonly Color32[] Colors =
        {
            new(191, 91, 57, 255), new(59, 104, 187, 255), new(170, 108, 51, 255),
            new(179, 59, 76, 255), new(91, 150, 47, 255)
        };
        private static readonly string[] Badges = { "德", "智", "体", "美", "劳" };
        private static readonly string[] EnglishBadges = { "INTG", "INT", "FIT", "TST", "DIL" };
        private readonly CanvasGroup group;
        private readonly RectTransform fill;
        private readonly Text title, progress;
        private readonly Image badge, bar;
        private readonly Image[] ticks = new Image[3];
        private int start, end, last;
        private float elapsed;

        internal bool Visible => group.gameObject.activeSelf;

        internal LegacyPlayerCareerTraitResult(Transform panel)
        {
            if (!panel.TryGetComponent(out group))
                group = panel.gameObject.AddComponent<CanvasGroup>();
            bar = panel.Find("ProgressBar/Progress").GetComponent<Image>();
            fill = bar.rectTransform;
            progress = panel.Find("ProgressText").GetComponent<Text>();
            badge = panel.Find("Image (1)").GetComponent<Image>();
            title = panel.Find("Text").GetComponent<Text>();
            var front = panel.Find("Front");
            var back = panel.Find("Back");
            for (int i = 0; i < front.childCount; i++)
            {
                back.GetChild(i).gameObject.SetActive(i < ticks.Length);
                front.GetChild(i).gameObject.SetActive(false);
                if (i < ticks.Length)
                    ticks[i] = front.GetChild(i).GetComponent<Image>();
            }
            Hide();
        }

        internal void Hide() => group.gameObject.SetActive(false);

        internal string Show(LegacyPlayerCareer state, int trait, int gain)
        {
            end = state.OutingTrait(trait);
            start = Mathf.Max(0, end - gain);
            elapsed = 0f;
            last = -1;
            title.text = (LegacyTitleGameSettings.English ? EnglishBadges : Badges)[trait];
            title.fontSize = LegacyTitleGameSettings.English ? 18 : 26;
            badge.color = bar.color = Colors[trait];
            foreach (var tick in ticks)
                tick.color = Colors[trait];
            group.gameObject.SetActive(true);
            Tick(0f);
            string name = $"<color=#FFCC00>{state.StatusTrait(trait).Name}</color>";
            if (gain < 0)
                return LegacyTitleGameSettings.Localize($"社会属性【{name}】下降 {-gain} 点。", $"{name} decreased by {-gain}.");
            return gain == 0
                ? LegacyTitleGameSettings.Localize($"{name}已达上限。", $"{name} is at its maximum.")
                : LegacyTitleGameSettings.Localize($"社会属性【{name}】提升 {gain} 点。", $"{name} increased by {gain}.");
        }

        internal bool Tick(float delta)
        {
            elapsed += delta;
            int total = Mathf.FloorToInt(Mathf.Lerp(start, end, elapsed / 2f));
            if (last != total)
            {
                last = total;
                var value = LegacyPlayerCareer.TraitBar(total);
                progress.text = $"{value.Available}/{value.Span}";
                fill.sizeDelta = new Vector2(((RectTransform)fill.parent).rect.width * value.Available / value.Span,
                    fill.sizeDelta.y);
                for (int i = 0; i < ticks.Length; i++)
                    ticks[i].gameObject.SetActive(i < value.Level);
            }
            group.alpha = 1f - Mathf.Clamp01((elapsed - 3f) / .5f);
            return elapsed >= 3.5f;
        }
    }
}
