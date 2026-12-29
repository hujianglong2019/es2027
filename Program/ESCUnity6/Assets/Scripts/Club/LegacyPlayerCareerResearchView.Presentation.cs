using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyPlayerCareer;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerResearchView
    {
        private static readonly string[] MasteryNames = { "路人", "普通职业", "职业高手", "职业顶级", "王者级", "传奇级" };
        private static readonly string[] OriginalRoleNames = { "NONE", "Fighters", "Master", "Assassin", "Tank", "Shooter", "Support" };

        private void BindTarget(Transform card, int heroId, int roleId, int? stars, int? understanding, string levelPath = "Level")
        {
            string displayName;
            Sprite art;
            int mastered;
            if (heroId > 0)
            {
                var item = Array.Find(Training.heroes, candidate => candidate.id == heroId);
                displayName = item.DisplayName;
                art = Resources.Load<Sprite>(item.portrait);
                mastered = career.ResearchHeroSkillLevel(heroId);
            }
            else
            {
                displayName = Array.Find(ResearchRules.roles, role => role.character == roleId).DisplayName;
                art = roleIcons[roleId];
                mastered = career.ResearchDraftSkills.Where(skill => skill.hero == 0 && skill.character == roleId)
                    .Select(skill => skill.level).DefaultIfEmpty().Max();
            }
            Label(card, "Name", displayName);
            if (understanding.HasValue && !stars.HasValue)
            {
                int tier = Mathf.Clamp(mastered, 0, MasteryNames.Length - 1);
                Label(card, levelPath, LegacyMobaEnglish.LevelNames(MasteryNames)[tier]);
                var background = Child(card, "Bg").GetComponent<Image>();
                Color color = LegacyOpeningMobaPickSelector.MasteryColor(tier);
                color.a = background.color.a;
                background.color = color;
                foreach (string field in new[] { "Name", levelPath })
                {
                    var caption = Child(card, field).GetComponent<Text>();
                    caption.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 114);
                    LegacyPlayerCareerHeroCatalogView.Fit(caption);
                }
            }
            else
                Label(card, levelPath, $"{stars ?? mastered} ★");
            if (understanding.HasValue)
                Label(card, "UnderstandCount", understanding.Value.ToString());
            var icon = Child(card, "Icon").GetComponent<Image>();
            icon.sprite = art;
            icon.enabled = art != null;
            icon.preserveAspect = true;
            Set(card, "Hint", false);
        }

        private void BindSkill(Transform card, int attack, int effect, int stars, int heroId, int character, string fallback)
        {
            var type = Array.Find(ResearchRules.attacks, item => item.id == attack);
            var bonus = Array.Find(ResearchRules.effects, item => item.id == effect);
            string name = type?.DisplayName ?? fallback;
            Label(card, "Name", FullName(name, bonus?.DisplayName));
            Label(card, "Level", $"{stars} ★");
            Set(card, "Effect", false);
            Set(card, "Hint", false);
            Icon(card, "Type", type?.icon);
            if (heroId > 0)
                Icon(card, "Icon", Array.Find(Training.heroes, hero => hero.id == heroId)?.portrait);
            else
            {
                var icon = Child(card, "Icon").GetComponent<Image>();
                icon.sprite = roleIcons[character];
                icon.enabled = icon.sprite != null;
                icon.raycastTarget = false;
            }
        }

        private static LegacyPlayerCareerDraftRules.Champion Champion(int id) =>
            Array.Find(LegacyPlayerCareerDraftRules.Original.champions, candidate => candidate.id == id);

        private static int EffectOrder(ResearchEffect item, int type) =>
            item.types is not { Length: > 0 } ? 1 : Array.IndexOf(item.types, type) >= 0 ? 0 : 2;

        private static string EffectDescription(ResearchEffect option, int type)
        {
            if (option.types is not { Length: > 0 })
                return option.DisplayDescription;
            string Requirement(int required)
            {
                string name = required switch
                {
                    1 => LegacyTitleGameSettings.Localize("近身", "Melee"),
                    2 => LegacyTitleGameSettings.Localize("爆发", "Burst"),
                    3 => LegacyTitleGameSettings.Localize("远程", "Ranged"),
                    4 => LegacyTitleGameSettings.Localize("支援", "Support"),
                    _ => LegacyTitleGameSettings.Localize("普通", "Basic")
                };
                return required == type ? $"<color=#73D617>[{name}]</color>" : $"<color=#FF3333>[{name}]</color>";
            }
            string choices = string.Join(" ", option.types.Select(Requirement));
            string prefix = EffectOrder(option, type) == 0
                ? LegacyTitleGameSettings.Localize("适用类型 ", "Compatible with ")
                : LegacyTitleGameSettings.Localize("类型不符，需 ", "Incompatible. Requires ");
            return option.DisplayDescription + "\n" + prefix + choices;
        }

        private static void ShowDetail(Transform panel, string name, string description)
        {
            var detail = Child(panel, "Deail");
            detail.gameObject.SetActive(name != null);
            if (name == null)
                return;
            detail.SetAsLastSibling();
            Label(detail, "Content/ContentName/Name", name);
            Label(detail, "Content/ContentDesc/Desc", description);
            LegacyPlayerCareerHeroCatalogView.Fit(Child(detail, "Content/ContentDesc/Desc").GetComponent<Text>());
            LegacyPlayerCareerHeroCatalogView.Fit(Child(detail, "Content/ContentName/Name").GetComponent<Text>());
            foreach (var graphic in detail.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)detail.Find("Content"));
        }

        private static string FullName(string name, string effect) =>
            string.IsNullOrWhiteSpace(effect) ? name : $"{name}·{effect}";

        private static Transform Load(string name, string objectName, Transform parent, Font font)
        {
            var instance = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Research/" + name, parent, objectName, font);
            var canvas = instance.GetComponent<CanvasGroup>();
            if (canvas != null)
            {
                canvas.alpha = 1;
                canvas.interactable = true;
                canvas.blocksRaycasts = true;
            }
            return instance.transform;
        }

        private static Transform Child(Transform parent, string path) =>
            parent.Find(path) ?? throw new InvalidOperationException($"Missing original research resource {parent.name}/{path}.");

        private static void Set(Transform panel, string path, bool shown)
        {
            var child = panel.Find(path);
            if (child != null)
                child.gameObject.SetActive(shown);
        }

        private static void Label(Transform panel, string path, string value)
        {
            var label = panel.Find(path)?.GetComponent<Text>();
            if (label is null)
                return;
            label.text = value;
            label.raycastTarget = false;
        }

        private static void Icon(Transform panel, string path, string spritePath)
        {
            var image = Child(panel, path).GetComponent<Image>();
            image.sprite = string.IsNullOrEmpty(spritePath) ? null : Resources.Load<Sprite>(spritePath);
            image.enabled = image.sprite != null;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        private static Button Bind(Transform panel, string path, string name, string label, UnityAction action)
        {
            var button = (path.Length == 0 ? panel : Child(panel, path)).GetComponent<Button>();
            if (button == null)
                throw new InvalidOperationException($"Missing original research button {panel.name}/{path}.");
            button.name = name;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() =>
            {
                LegacyTitleSettingsView.PlayClick();
                action();
            });
            if (button.targetGraphic != null)
                button.targetGraphic.raycastTarget = true;
            var hitArea = button.GetComponent<Graphic>();
            if (hitArea == null)
            {
                hitArea = button.gameObject.AddComponent<Image>();
                hitArea.color = Color.clear;
                hitArea.canvasRenderer.cullTransparentMesh = false;
            }
            hitArea.raycastTarget = true;
            if (label != null && button.GetComponentInChildren<Text>(true) is { } caption)
            {
                caption.text = label;
                caption.raycastTarget = false;
            }
            return button;
        }

        private static Button CopyControl(Button original, string name, string label, float moveX, UnityAction action)
        {
            var clone = Object.Instantiate(original, original.transform.parent, false);
            var rect = (RectTransform)clone.transform;
            rect.anchoredPosition += new Vector2(moveX, 0);
            clone.gameObject.SetActive(true);
            return Bind(clone.transform, "", name, label, action);
        }

        private static Text MakeNotice(Font font, Transform parent)
        {
            var item = new GameObject("Player Career Research Requirements", typeof(RectTransform), typeof(Text));
            item.transform.SetParent(parent, false);
            var rect = (RectTransform)item.transform;
            rect.anchorMin = Vector2.one;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.one;
            rect.sizeDelta = new Vector2(460, 30);
            rect.anchoredPosition = new Vector2(-16, 4);
            var label = item.GetComponent<Text>();
            label.font = font;
            label.fontSize = 17;
            label.alignment = TextAnchor.MiddleRight;
            label.color = new Color32(249, 192, 119, 255);
            label.raycastTarget = false;
            return label;
        }

        private static ScrollRect ConfigureScroll(Transform parent, RectTransform content)
        {
            var scroll = parent.GetComponent<ScrollRect>() ?? parent.gameObject.AddComponent<ScrollRect>();
            var viewport = (RectTransform)Child(parent, "Viewport");
            if (viewport.rect.width <= 1f || viewport.rect.height <= 1f)
            {
                viewport.anchorMin = Vector2.zero;
                viewport.anchorMax = Vector2.one;
                viewport.offsetMin = Vector2.zero;
                viewport.offsetMax = Vector2.zero;
            }
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 35f;
            if (viewport.GetComponent<Mask>() == null && viewport.GetComponent<RectMask2D>() == null)
                viewport.gameObject.AddComponent<RectMask2D>();
            return scroll;
        }

        private static void ConfigureHeroGrid(Transform scroll, RectTransform content)
        {
            var grid = content.GetComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            float width = ((RectTransform)Child(scroll, "Viewport")).rect.width;
            grid.constraintCount = Mathf.Max(1, Mathf.FloorToInt((width + grid.spacing.x) / (grid.cellSize.x + grid.spacing.x)));
            var fitter = content.GetComponent<ContentSizeFitter>() ?? content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        private sealed class RowList
        {
            private readonly RectTransform template;
            private readonly Vector2 offset;
            private readonly float minHeight;
            private readonly List<RectTransform> rows = new();

            internal RowList(Transform template, Vector2 offset = default)
            {
                this.template = (RectTransform)template;
                this.offset = offset;
                Parent = (RectTransform)template.parent;
                minHeight = Parent.sizeDelta.y;
                template.gameObject.SetActive(false);
            }

            internal RectTransform Parent { get; }

            internal void MarkSelection(RectTransform selected, string path)
            {
                foreach (var row in rows)
                    Set(row, path, row == selected);
            }

            internal void Clear()
            {
                foreach (var row in rows)
                {
                    row.gameObject.SetActive(false);
                    Object.Destroy(row.gameObject);
                }
                rows.Clear();
            }

            internal RectTransform Add()
            {
                var item = Object.Instantiate(template, Parent, false);
                item.name = "Research Entry";
                item.anchoredPosition = template.anchoredPosition + rows.Count * offset;
                item.gameObject.SetActive(true);
                rows.Add(item);
                return item;
            }

            internal void Layout()
            {
                if (offset.y < 0)
                {
                    float height = Mathf.Max(minHeight, rows.Count * -offset.y + 12f);
                    Parent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                }
                if (offset.x > 0)
                {
                    float left = -((rows.Count - 1) * offset.x + template.rect.width) / 2f;
                    foreach (var row in rows)
                        row.anchoredPosition += new Vector2(left, 0);
                }
                LayoutRebuilder.ForceRebuildLayoutImmediate(Parent);
            }
        }
    }
}
