using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    // The original report attaches UIHintCustom to the name, not to the progress bar.
    internal sealed class LegacyOpeningTrainingHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        private RectTransform panel;
        private string description;
        private System.Func<string> describe;
        private bool showing, preferAbove;
        private Button forwardClick;
        private System.Action fillPlan;

        internal static RectTransform Create(Transform parent, Font font, string name = "Training Ability Hint")
        {
            var panel = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/SponsorMail/UIHint",
                parent, name, font).transform;
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one * .5f;
            foreach (var graphic in panel.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            panel.gameObject.SetActive(false);
            return panel;
        }

        internal void Bind(RectTransform popup, bool fps, int index) =>
            BindText(popup, fps ? Fps(index) : Moba(index), null);

        internal void BindText(RectTransform popup, string text, Button click, System.Func<string> onHover = null,
            bool preferAbove = false)
        {
            panel = popup;
            description = text;
            describe = onHover;
            this.preferAbove = preferAbove;
            forwardClick = click;
            if (showing) Show();
        }

        internal void BindPlan(RectTransform popup, Button inspect, System.Action fill)
        {
            panel = popup;
            forwardClick = inspect;
            fillPlan = fill;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (forwardClick != null && forwardClick.isActiveAndEnabled)
                forwardClick.OnPointerClick(eventData);
        }

        private static string Moba(int index) => index switch
        {
            0 => Localize("影响一对一和小规模战斗的表现。", "Affects duels and small skirmishes."),
            1 => Localize("影响多人团战的表现。", "Affects performance in large teamfights."),
            2 => Localize("影响对线时赚取金币的能力。", "Affects how much gold the player earns in lane."),
            3 => Localize("影响游走时的首波伤害和撤退成功率。", "Affects opening damage in ganks and the chance of retreating successfully."),
            4 => Localize("影响出手时机和辅助选手支援队友的效果。", "Affects attack order and how effectively supports help teammates."),
            _ => throw new System.ArgumentOutOfRangeException(nameof(index))
        };

        private static string Fps(int index) => index switch
        {
            0 => Localize("提高射击命中率和爆头几率。", "Improves accuracy and the chance of landing a headshot."),
            1 => Localize("降低被命中和被爆头的几率。", "Reduces the chance of being hit or taking a headshot."),
            2 => Localize("计入选手综合评分，影响队伍的回合实力。", "Contributes to the player's rating and the team's strength each round."),
            3 => Localize("影响交火时谁先开枪。", "Helps determine who fires first in a firefight."),
            4 => Localize("通过综合评分影响队伍的初始战术强度。", "Contributes to the team's starting tactic strength through player ratings."),
            _ => throw new System.ArgumentOutOfRangeException(nameof(index))
        };

        public void OnPointerEnter(PointerEventData eventData)
        {
            showing = true;
            Show();
        }

        private void Show()
        {
            panel.SetAsLastSibling();
            panel.gameObject.SetActive(true);
            var parent = (RectTransform)panel.parent;
            if (fillPlan != null)
            {
                fillPlan();
                // The first and last rows can be near a viewport edge, even after the roster scrolls.
                var icon = (RectTransform)transform;
                Vector2 edge = parent.InverseTransformPoint(icon.TransformPoint(icon.rect.max));
                Vector2 half = panel.rect.size * .5f;
                panel.localPosition = new Vector2(
                    Mathf.Clamp(edge.x + half.x + 10, parent.rect.xMin + half.x + 8, parent.rect.xMax - half.x - 8),
                    Mathf.Clamp(edge.y - half.y, parent.rect.yMin + half.y + 8, parent.rect.yMax - half.y - 8));
                return;
            }
            DisplayText(panel, (RectTransform)transform, describe?.Invoke() ?? description,
                describe != null || transform.TryGetComponent<Image>(out _), preferAbove);
        }

        internal static void DisplayText(RectTransform panel, RectTransform source, string message, bool clearSource = true,
            bool preferAbove = false)
        {
            var parent = (RectTransform)panel.parent;
            var content = (RectTransform)panel.Find("content");
            var text = content.Find("content").GetComponent<Text>();
            text.text = message;
            text.rectTransform.sizeDelta = new Vector2(-50, -8);
            float width = Mathf.Min(Mathf.Ceil(text.preferredWidth) + 50, 540, parent.rect.width - 16);
            content.sizeDelta = new Vector2(width, 0);
            var size = new Vector2(width, Mathf.Ceil(text.preferredHeight) + 50);
            content.sizeDelta = panel.sizeDelta = size;
            Vector2 position = parent.InverseTransformPoint(source.TransformPoint(source.rect.center));
            position.x = Mathf.Clamp(position.x, parent.rect.xMin + 8, parent.rect.xMax - 8 - size.x);
            position.x += size.x * .5f;
            float gap = clearSource ? source.rect.height * .5f + 4 : 0;
            bool above = position.y - size.y - gap < parent.rect.yMin ||
                (preferAbove && position.y + size.y + gap <= parent.rect.yMax);
            position.y += (above ? 1 : -1) * (size.y * .5f + gap);
            panel.localPosition = position;
        }

        public void OnPointerExit(PointerEventData eventData) => Hide();
        private void OnDisable() => Hide();

        private void Hide()
        {
            if (showing && panel != null) panel.gameObject.SetActive(false);
            showing = false;
        }
    }
}
