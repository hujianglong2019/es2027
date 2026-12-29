using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Talent = ESportsClub.Club.LegacyPlayerCareerDraftRules.Talent;

namespace ESportsClub.Club
{
    // Interactive previews stay open while moving to their controls. Read-only tips may close on exit.
    internal sealed class LegacyCareerTalentHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal Action Preview, Dismiss;
        public void OnPointerEnter(PointerEventData eventData) => Preview?.Invoke();
        public void OnPointerExit(PointerEventData eventData) => Dismiss?.Invoke();
    }

    // Original UICareerSkillWindow talent nodes, docked so a long description never covers the next row.
    internal sealed class LegacyCareerTalentWindow
    {
        internal readonly RectTransform Root;
        private readonly Text title, description;
        private int level = 1;

        internal LegacyCareerTalentWindow(Transform parent, Font font, string name)
        {
            Root = (RectTransform)LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Practice/talent_hint",
                parent, name, font).transform;
            Fit(Root, 0, 1);
            Fit((RectTransform)Root.Find("ContentName"), .84f, 1);
            Fit((RectTransform)Root.Find("ContentDesc"), 0, .84f);
            title = Root.Find("ContentName/Name").GetComponent<Text>();
            description = Root.Find("ContentDesc/Desc").GetComponent<Text>();
            Fit(description.rectTransform, 0, 1);
            description.rectTransform.offsetMin = new Vector2(12, 5);
            description.rectTransform.offsetMax = new Vector2(-12, -5);
            foreach (var text in new[] { title, description })
            {
                text.fontSize = text == title ? 24 : 21;
                text.alignment = text == title ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
                text.supportRichText = false;
                LegacyPlayerCareerHeroCatalogView.Fit(text);
            }

            static void Fit(RectTransform node, float bottom, float top)
            {
                node.pivot = Vector2.one * .5f;
                node.anchorMin = new Vector2(0, bottom);
                node.anchorMax = new Vector2(1, top);
                node.offsetMin = node.offsetMax = Vector2.zero;
            }
        }

        internal static void FrameButtons(params Button[] buttons)
        {
            var border = Resources.LoadAll<Sprite>("PlayerCareer/CareerUI").First(sprite => sprite.name == "kuang_fangjiao3");
            foreach (var button in buttons)
            {
                var frame = LegacyOpeningScheduleView.Rect("Kuang", button.transform, Vector2.zero, Vector2.one)
                    .gameObject.AddComponent<Image>();
                frame.sprite = border;
                frame.type = Image.Type.Sliced;
                frame.raycastTarget = false;
                frame.transform.SetAsFirstSibling();
            }
        }

        internal void ResetLevel() => level = 1;
        internal void CycleLevel() => level = level switch { 1 => 6, 6 => 12, 12 => 18, _ => 1 };
        internal string LevelCaption => Localize($"预览等级 {level} · 切换", $"Preview Lv. {level} · Change");

        internal void ShowSkillEffect(string name, string detail)
        {
            title.rectTransform.anchorMin = Vector2.zero;
            title.rectTransform.anchorMax = Vector2.one;
            title.rectTransform.offsetMin = title.rectTransform.offsetMax = Vector2.zero;
            title.text = name;
            description.text = detail;
        }

        internal void Show(Talent talent, int hero)
        {
            title.text = talent.DisplayName;
            description.text = LegacyPlayerCareerRelationView.TalentDetails(talent);
            if (hero == 0)
            {
                description.text += Localize("\n本队已选英雄均不符合要求。", "\nNone of your team's picks meet the requirements.");
                return;
            }
            var lines = LegacyCareerChessView.HeroTalentLines(hero, level, (uint)talent.id);
            description.text += lines.Length == 0
                ? Localize("\n暂无战棋效果预览。", "\nNo chess preview available.")
                : Localize($"\n英雄 {level} 级 · 不含金币和技巧加成\n", $"\nHero Lv. {level} · No gold or skill bonuses\n") +
                    string.Join("\n", lines);
        }
    }
}
