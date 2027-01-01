using System;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Catalog = ESportsClub.Club.LegacyStarterDevelopmentRules.Catalog;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    // One UIBanPickDetail side rail. Keep the original hero, relationship and skill artwork.
    internal sealed class LegacyOpeningMobaDraftProfile
    {
        private readonly RectTransform panel, item;
        private readonly LegacyOpeningMobaDraftBoard board;
        private readonly Summary summary;
        internal readonly RectTransform Skills;
        internal Text HeroName => summary.HeroName;

        internal LegacyOpeningMobaDraftProfile(RectTransform panel, LegacyOpeningMobaDraftBoard board)
        {
            this.panel = panel;
            this.board = board;
            var content = (RectTransform)panel.Find("Viewport/Content");
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 1068);
            Skills = (RectTransform)content.Find("Skill");
            Skills.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 339);
            item = (RectTransform)Skills.Find("Item");
            item.gameObject.SetActive(false);
            summary = new Summary(content, board.transform);
            foreach (var button in content.GetComponentsInChildren<Button>(true))
                button.interactable = false;
            BindHeading("Collocation", true);
            BindHeading("Skill", false);
            panel.gameObject.SetActive(false);
        }

        private void BindHeading(string name, bool matchup)
        {
            var section = Skills.parent.Find(name);
            var header = (RectTransform)section.Find("Title/Button");
            header.anchorMin = Vector2.zero;
            header.anchorMax = Vector2.one;
            header.offsetMin = header.offsetMax = Vector2.zero;
            var button = header.GetComponent<Button>();
            var face = header.GetComponent<Image>();
            face.enabled = face.raycastTarget = true;
            face.color = Color.clear;
            button.interactable = true;
            button.transition = Selectable.Transition.None;
            var arrow = (RectTransform)header.Find("Image (1)");
            arrow.anchorMin = arrow.anchorMax = new Vector2(1, .5f);
            arrow.sizeDelta = new Vector2(19, 17);
            arrow.anchoredPosition = new Vector2(-18, 0);
            bool open = true;
            button.onClick.AddListener(() =>
            {
                open = !open;
                arrow.localRotation = Quaternion.Euler(0, 0, open ? -90 : 0);
                foreach (Transform row in section)
                {
                    if (row.name is "Title" or "Image")
                        continue;
                    if (!row.TryGetComponent(out CanvasGroup group))
                        group = row.gameObject.AddComponent<CanvasGroup>();
                    group.alpha = open ? 1 : 0;
                    group.interactable = group.blocksRaycasts = open;
                }
                if (matchup)
                    Skills.anchoredPosition = new Vector2(0, open ? -728.5f : -327);
            });
            arrow.localRotation = Quaternion.Euler(0, 0, -90);
        }

        internal void Show(Catalog catalog, int id)
        {
            panel.gameObject.SetActive(id != 0);
            if (id == 0) return;
            Skills.Find("Title").GetComponent<Text>().text = Localize("英雄技巧", "Hero skills");
            summary.Show(catalog, id);
        }

        // UIHeroDetail and the BP side rails share UIHeroMember. Only the rails have a player skill list.
        internal sealed class Summary
        {
            private readonly Transform content;
            private readonly LegacyOpeningMobaHeroDetail detail;
            private readonly LegacyOpeningMobaPickSelector heroText;
            internal readonly Text HeroName;

            internal Summary(Transform content, Transform hintOwner = null)
            {
                this.content = content;
                heroText = Resources.Load<LegacyOpeningMobaPickSelector>("UI/Club/moba_pick_preferences");
                detail = LegacyOpeningMobaHeroDetail.BindDraftProfile(content);
                if (hintOwner != null) detail.EnableHints(hintOwner);
                HeroName = content.Find("BaseInfo/HeroIcon/productname").GetComponent<Text>();
                HeroName.rectTransform.SetInsetAndSizeFromParentEdge(RectTransform.Edge.Left, 119, 220);
                content.Find("BaseInfo/HeroIcon/Proficiency").gameObject.SetActive(false);
                content.Find("BaseInfo/HeroIcon/select").gameObject.SetActive(false);
                foreach (var label in content.GetComponentsInChildren<Text>(true))
                {
                    label.supportRichText = false;
                    label.resizeTextForBestFit = true;
                    label.resizeTextMinSize = 11;
                    label.resizeTextMaxSize = Math.Max(14, label.fontSize);
                }
            }

            internal void Show(Catalog catalog, int id)
            {
                void Label(string path, string chinese, string english) =>
                    content.Find(path).GetComponent<Text>().text = Localize(chinese, english);
                Label("BaseInfo/ATT1", "生存能力", "Survival");
                Label("BaseInfo/ATT2", "输出能力", "Damage");
                Label("BaseInfo/ATT3", "难度", "Difficulty");
                Label("BaseInfo/StrongTime", "强势期", "Power spike");
                Label("BaseInfo/EquipmentReq", "装备需求", "Gear needs");
                Label("Collocation/Title", "搭配", "Matchups");
                Label("Collocation/Collocation/text", "推荐搭配英雄", "Recommended partners");
                Label("Collocation/Restraint/text", "优势英雄", "Strong against");
                Label("Collocation/BeRestraint/text", "劣势英雄", "Weak against");
                detail.Show(catalog, catalog.GetChampion(id), heroText.Localize);
            }
        }

        internal (Button control, Text label) CreateSkill(int slot, Action select)
        {
            var row = Object.Instantiate(item, Skills, false);
            row.name = "Hero Skill " + (slot + 1);
            row.anchorMin = row.anchorMax = row.pivot = new Vector2(.5f, .5f);
            row.sizeDelta = new Vector2(337, 48);
            row.anchoredPosition = new Vector2(0, 70 - 50 * slot);
            foreach (Transform child in row)
                child.gameObject.SetActive(child.name is "Name" or "Icon (1)" or "Icon");
            foreach (var graphic in row.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            if (!row.TryGetComponent(out Image image))
                image = row.gameObject.AddComponent<Image>();
            image.raycastTarget = true;
            if (!row.TryGetComponent(out Button button))
                button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => select());
            var label = row.Find("Name").GetComponent<Text>();
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextMaxSize = 16;
            void Place(RectTransform node, float x, float width)
            {
                node.anchorMin = node.anchorMax = node.pivot = new Vector2(.5f, .5f);
                node.sizeDelta = new Vector2(width, 42);
                node.anchoredPosition = new Vector2(x, 0);
            }
            Place(label.rectTransform, 0, 239);
            Place((RectTransform)row.Find("Icon (1)"), -144, 40);
            Place((RectTransform)row.Find("Icon"), 144, 40);
            return (button, label);
        }

        internal void ShowSkill(Button control, Catalog catalog, LegacyStarterRoster.HeroSkill skill)
        {
            var type = control.transform.Find("Icon (1)").GetComponent<Image>();
            type.sprite = board.SkillTypeIcon(catalog.LaneSkill(skill.EffectId).Type);
            type.preserveAspect = true;
            var target = control.transform.Find("Icon").GetComponent<Image>();
            target.sprite = board.SkillTarget(skill);
            target.enabled = target.sprite != null;
            target.preserveAspect = true;
        }
    }
}
