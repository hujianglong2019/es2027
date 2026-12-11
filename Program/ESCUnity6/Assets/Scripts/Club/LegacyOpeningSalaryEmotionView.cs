using System;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningSalaryEmotionView
    {
        private readonly RectTransform root, items, body;
        private readonly Text headerStatus, itemStatus, caption, remaining;
        private readonly Image headerIcon, statusTint;
        private readonly Sprite calmIcon, discontentIcon, angryIcon;
        private readonly Button speak;
        private int current;

        internal LegacyOpeningSalaryEmotionView(Transform parent, Font font, Action<int> open)
        {
            root = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/salary_emotion", parent, "Original Salary Emotion", font).transform;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0f);
            root.anchoredPosition = new Vector2(0, 12);
            items = (RectTransform)root.Find("Items");
            var row = (RectTransform)items.Find("EmotionItem");
            row.anchorMin = new Vector2(0, 1);
            row.anchorMax = new Vector2(1, 1);
            row.pivot = new Vector2(0.5f, 1);
            row.anchoredPosition = Vector2.zero;
            body = (RectTransform)row.Find("Content");
            headerStatus = root.Find("Button/Title/Text").GetComponent<Text>();
            var title = root.Find("Button/Title");
            headerIcon = title.Find("Image").GetComponent<Image>();
            calmIcon = headerIcon.sprite;
            discontentIcon = title.Find("Discontent Art").GetComponent<Image>().sprite;
            angryIcon = title.Find("Angry Art").GetComponent<Image>().sprite;
            itemStatus = body.Find("Status").GetComponent<Text>();
            caption = body.GetComponent<Text>();
            remaining = body.Find("Time").GetComponent<Text>();
            statusTint = body.Find("Bg").GetComponent<Image>();
            speak = LegacyOpeningCareerMenu.Bind(body, "Button", "Discuss Player Salary Again", () => open(current));
            LegacyOpeningCareerMenu.Bind(root, "Button", "Toggle Player Salary Emotion", () => items.gameObject.SetActive(!items.gameObject.activeSelf));
        }

        internal void Show(LegacyOpeningTeamRelations model, int member)
        {
            current = member;
            var (active, angry, waiting, days) = model.SalaryConcernOn(member);
            root.gameObject.SetActive(active);
            if (!active)
                return;
            string status = angry ? "愤怒" : waiting ? "观望" : "不满";
            headerStatus.text = itemStatus.text = status;
            headerIcon.sprite = angry ? angryIcon : waiting ? calmIcon : discontentIcon;
            statusTint.color = angry ? new Color32(143, 45, 46, 255) : waiting ? new Color32(155, 115, 46, 255) :
                new Color32(155, 78, 46, 255);
            caption.text = "我的工资有点太少了";
            if (waiting)
                caption.text += "\n可以尝试通过团建活动有机会消除不满，减低涨薪幅度.";
            remaining.text = angry ? "∞ 天" : days + " 天";
            speak.interactable = !angry;
            var viewport = ((RectTransform)root.parent).rect;
            float scale = Mathf.Clamp(Mathf.Min(viewport.width / 520, viewport.height / 465), 0.1f, 1);
            root.localScale = new Vector3(scale, scale, 1);
            float height = Mathf.Max(42, caption.preferredHeight + 5);
            var row = (RectTransform)items.Find("EmotionItem");
            row.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            items.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            root.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 40 + height);
        }
    }
}
