using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Catalog = ESportsClub.Club.LegacyStarterDevelopmentRules.Catalog;

namespace ESportsClub.Club
{
    // UIHeroDetailHint handles hover only. Leave clicks and drag events with the original BP controls.
    internal sealed class LegacyOpeningMobaDraftHeroHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private LegacyOpeningMobaDraftBoard board;
        private Panel summary;
        private Catalog rules;
        private int hero;

        internal static void BindCard(Transform card, LegacyOpeningMobaDraftBoard board, int hero)
        {
            // Swap choices retain Hint. Lineup cards can use the portrait and mastery bar's common parent.
            var source = card.Find("Hint");
            if (source == null && card.Find("BP") is RectTransform actions)
            {
                // Original Dialog/Select/PanelHero/HeroIcon/Hint covers the name through the mastery bar,
                // leaving the adjacent Ban and Pick buttons outside the hover target.
                var hit = new GameObject("Hint", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                hit.color = Color.clear;
                hit.transform.SetParent(card, false);
                hit.transform.SetSiblingIndex(actions.GetSiblingIndex());
                hit.rectTransform.sizeDelta = new Vector2(80.1f, 130.75f);
                hit.rectTransform.anchoredPosition = new Vector2(0, -11.874f);
                source = hit.transform;
            }
            Bind(source ?? card, board, hero);
        }

        internal static void Bind(Transform source, LegacyOpeningMobaDraftBoard board, int hero)
        {
            if (!source.TryGetComponent<LegacyOpeningMobaDraftHeroHint>(out var hint))
                hint = source.gameObject.AddComponent<LegacyOpeningMobaDraftHeroHint>();
            hint.board = board;
            hint.summary = null;
            hint.hero = hero;
        }

        // UIHeroPoolItem also opens UIHeroDetail with no member outside of a match.
        internal static void BindSummary(Transform source, Panel panel, Catalog catalog, int hero)
        {
            if (!source.TryGetComponent<LegacyOpeningMobaDraftHeroHint>(out var hint))
                hint = source.gameObject.AddComponent<LegacyOpeningMobaDraftHeroHint>();
            hint.Hide();
            hint.board = null;
            hint.summary = panel;
            hint.rules = catalog;
            hint.hero = hero;
        }

        public void OnPointerEnter(PointerEventData pointer)
        {
            if (pointer.dragging || !isActiveAndEnabled)
                return;
            var source = (RectTransform)transform;
            if (board != null)
                board.ShowHeroHint(source, hero);
            else
                summary?.Show(source, source, rules, hero);
        }

        public void OnPointerExit(PointerEventData pointer) => Hide();
        private void OnDisable() => Hide();

        private void Hide()
        {
            if (board != null)
                board.HideHeroHint((RectTransform)transform);
            else
                summary?.Hide((RectTransform)transform);
        }

        internal sealed class Panel
        {
            private readonly RectTransform parent, root;
            private readonly LegacyOpeningMobaDraftProfile.Summary summary;
            private readonly Vector3[] corners = new Vector3[4];
            private RectTransform owner, anchor;

            internal Panel(RectTransform parent, Font font, string windowName = "BP Hero Detail")
            {
                this.parent = parent;
                root = (RectTransform)new GameObject(windowName, typeof(RectTransform), typeof(Image)).transform;
                root.SetParent(parent, false);
                root.anchorMin = root.anchorMax = parent.pivot;
                root.sizeDelta = new Vector2(359, 736);
                root.GetComponent<Image>().color = new Color32(22, 25, 39, 250);
                root.gameObject.SetActive(false);

                // UIBanPickNew passes no member to UIHeroDetail. Reuse only the two public sections.
                var template = Resources.Load<RectTransform>("UI/Club/manager_draft_detail")
                    .Find("PlayerHeroMember/Viewport/Content");
                foreach (string name in new[] { "BaseInfo", "Collocation" })
                {
                    var section = (RectTransform)Object.Instantiate(template.Find(name), root, false);
                    section.name = name;
                    section.anchoredPosition += new Vector2(3.5f, -4);
                }
                root.Find("Collocation/Title/Button").gameObject.SetActive(false);
                foreach (var label in root.GetComponentsInChildren<Text>(true))
                    label.font = font;
                foreach (var control in root.GetComponentsInChildren<Selectable>(true))
                    control.enabled = false;
                foreach (var graphic in root.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                summary = new LegacyOpeningMobaDraftProfile.Summary(root);
            }

            internal void Show(RectTransform source, RectTransform placement, Catalog catalog, int hero)
            {
                owner = source;
                anchor = placement;
                summary.Show(catalog, hero);
                root.SetAsLastSibling();
                root.gameObject.SetActive(true);
                Follow();
            }

            internal void Hide(RectTransform source = null)
            {
                if (root == null || source != null && source != owner)
                    return;
                root.gameObject.SetActive(false);
                owner = anchor = null;
            }

            internal void Follow()
            {
                if (!root.gameObject.activeSelf)
                    return;
                if (owner == null || !owner.gameObject.activeInHierarchy)
                {
                    Hide();
                    return;
                }

                // The advice dialog animates in. Keep the popover beside it, clear of both action buttons.
                anchor.GetWorldCorners(corners);
                Vector2 low = parent.InverseTransformPoint(corners[0]);
                Vector2 high = parent.InverseTransformPoint(corners[2]);
                Rect area = parent.rect;
                const float gap = 8;
                Vector2 size = root.rect.size;
                float scale = Mathf.Clamp01(Mathf.Min((area.width - 2 * gap) / size.x, (area.height - 2 * gap) / size.y));
                root.localScale = Vector3.one * scale;
                Vector2 half = size * (.5f * scale);
                Vector2 center = (low + high) * .5f;
                float x = center.x < area.center.x ? high.x + half.x + gap : low.x - half.x - gap;
                float y = center.y;
                if (center.y > area.yMax - area.height / 3) y = high.y - half.y;
                if (center.y < area.yMin + area.height / 3) y = low.y + half.y;
                root.anchoredPosition = new Vector2(
                    Mathf.Clamp(x, area.xMin + half.x + gap, area.xMax - half.x - gap),
                    Mathf.Clamp(y, area.yMin + half.y + gap, area.yMax - half.y - gap));
            }
        }
    }
}
