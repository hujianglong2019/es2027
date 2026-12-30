using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Catalog = ESportsClub.Club.LegacyStarterDevelopmentRules.Catalog;

namespace ESportsClub.Club
{
    // UIHeroUnderstandItem links a specific hero to UIHeroSimpleDetail. Class
    // knowledge has no single hero and must not inherit a recycled row's hint.
    internal sealed class LegacyOpeningHeroUnderstandingHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Popup popup;
        private Catalog rules;
        private int hero;

        internal sealed class Popup
        {
            private readonly Vector3[] corners = new Vector3[4];
            private LegacyOpeningHeroUnderstandingHint source;
            private RectTransform panel, parent;
            private LegacyOpeningMobaHeroDetail info;
            private LegacyOpeningMobaPickSelector copy;

            internal void Bind(Transform item, RectTransform layer, Catalog catalog, int target)
            {
                var area = item.Find("Hint");
                if (area.TryGetComponent<LegacyOpeningHeroUnderstandingHint>(out var hint))
                    hint.popup?.Hide(hint);
                if (target <= 0 || !catalog.ContainsChampion(target))
                {
                    area.gameObject.SetActive(false);
                    return;
                }
                parent = layer;
                if (hint == null)
                    hint = area.gameObject.AddComponent<LegacyOpeningHeroUnderstandingHint>();
                hint.popup = this;
                hint.rules = catalog;
                hint.hero = target;
                var hit = area.GetComponent<Image>() ?? area.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                hit.enabled = hit.raycastTarget = true;
                area.gameObject.SetActive(true);
            }

            private void Create(Font font)
            {
                var prefab = Resources.Load<RectTransform>("UI/Club/hero_understanding");
                panel = Instantiate(prefab, parent, false);
                panel.name = "Hero Understanding Detail";
                panel.anchorMin = panel.anchorMax = parent.pivot;
                panel.pivot = new Vector2(.5f, .5f);
                panel.anchoredPosition3D = Vector3.zero;
                foreach (var graphic in panel.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                foreach (var button in panel.GetComponentsInChildren<Selectable>(true))
                    button.enabled = false;
                foreach (var text in panel.GetComponentsInChildren<Text>(true))
                {
                    text.font = font;
                    text.supportRichText = false;
                    text.resizeTextForBestFit = true;
                    text.resizeTextMinSize = 12;
                    text.resizeTextMaxSize = Mathf.Clamp(text.fontSize, 16, 24);
                    text.horizontalOverflow = HorizontalWrapMode.Wrap;
                    text.verticalOverflow = VerticalWrapMode.Truncate;
                }
                info = LegacyOpeningMobaHeroDetail.BindBaseInfo(panel);
                copy = Resources.Load<LegacyOpeningMobaPickSelector>("UI/Club/moba_pick_preferences");
                TextAt("BaseInfo/HeroIcon/productname").rectTransform
                    .SetInsetAndSizeFromParentEdge(RectTransform.Edge.Left, 119, 214);
                TextAt("Understand/Hero/Text").rectTransform.sizeDelta = new Vector2(74, 32);
                var explanation = TextAt("Understand/Content");
                explanation.rectTransform.sizeDelta = new Vector2(320, 79);
                explanation.resizeTextForBestFit = false;
            }

            private Text TextAt(string path) => panel.Find(path).GetComponent<Text>();

            internal void Show(LegacyOpeningHeroUnderstandingHint owner)
            {
                if (panel == null)
                    Create(owner.transform.parent.GetComponentInChildren<Text>(true).font);
                source = owner;
                var hero = owner.rules.GetChampion(owner.hero);
                info.ShowBaseInfo(owner.rules, hero, copy.Localize);
                string name = copy.Localize(hero.NameKey);
                TextAt("Understand/Title").text = Localize(name + " 英雄理解", name + " Hero Knowledge");
                panel.Find("Understand/Hero/Hero").GetComponent<Image>().sprite = LegacyRosterPortraits.ResolveHero(hero.Image);
                TextAt("Understand/Hero/Text").text = Localize("英雄理解", "Knowledge");
                var explanation = TextAt("Understand/Content");
                explanation.fontSize = English ? 18 : 20;
                explanation.text = Localize("用这名英雄参赛可获得英雄理解，\n消耗理解可研发其专用技巧。",
                    "Play this hero to gain knowledge.\nSpend it to research this hero's skills.");
                TextAt("BaseInfo/ATT1").text = Localize("生存能力", "Defense");
                TextAt("BaseInfo/ATT2").text = Localize("输出能力", "Damage");
                TextAt("BaseInfo/StrongTime").text = Localize("强势期", "Power spike");
                TextAt("BaseInfo/EquipmentReq").text = Localize("装备需求", "Gear needs");
                panel.SetAsLastSibling();
                panel.gameObject.SetActive(true);
                Follow(owner);
            }

            internal void Follow(LegacyOpeningHeroUnderstandingHint owner)
            {
                if (source != owner || panel == null)
                    return;
                var target = (RectTransform)owner.transform;
                target.GetWorldCorners(corners);
                Vector2 min = parent.InverseTransformPoint(corners[0]);
                Vector2 max = parent.InverseTransformPoint(corners[2]);
                Vector2 center = (min + max) * .5f;
                Rect bounds = parent.rect;
                var size = panel.rect.size;
                float scale = Mathf.Clamp01(Mathf.Min(bounds.width / size.x, bounds.height / size.y));
                panel.localScale = Vector3.one * scale;
                var half = size * (.5f * scale);
                float x = center.x < bounds.center.x ? max.x + half.x : min.x - half.x;
                float y = center.y;
                if (y > bounds.yMax - bounds.height / 3) y = max.y - half.y;
                else if (y < bounds.yMin + bounds.height / 3) y = min.y + half.y;
                panel.anchoredPosition = new Vector2(
                    Mathf.Clamp(x, bounds.xMin + half.x, bounds.xMax - half.x),
                    Mathf.Clamp(y, bounds.yMin + half.y, bounds.yMax - half.y));
            }

            internal void Hide(LegacyOpeningHeroUnderstandingHint owner)
            {
                if (source != owner)
                    return;
                if (panel != null)
                    panel.gameObject.SetActive(false);
                source = null;
            }
        }

        public void OnPointerEnter(PointerEventData pointer)
        {
            if (!pointer.dragging && isActiveAndEnabled)
                popup.Show(this);
        }

        public void OnPointerExit(PointerEventData pointer) => popup.Hide(this);
        private void OnDisable() => popup?.Hide(this);
        private void LateUpdate() => popup.Follow(this);
    }
}
