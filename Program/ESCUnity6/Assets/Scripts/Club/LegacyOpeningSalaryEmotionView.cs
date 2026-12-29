using System;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningSalaryEmotionView
    {
        private sealed class EventRow
        {
            private readonly RectTransform row;
            private readonly Text status, caption, remaining;
            private readonly Image tint;
            private readonly Button discuss;

            internal EventRow(RectTransform template, string name, UnityEngine.Events.UnityAction open)
            {
                row = template;
                var body = row.Find("Content");
                caption = body.GetComponent<Text>();
                status = body.Find("Status").GetComponent<Text>();
                tint = body.Find("Bg").GetComponent<Image>();
                remaining = body.Find("Time").GetComponent<Text>();
                foreach (var text in new[] { status, remaining })
                {
                    text.resizeTextMaxSize = text.fontSize;
                    text.resizeTextMinSize = 12;
                    text.resizeTextForBestFit = true;
                }
                discuss = LegacyOpeningCareerMenu.Bind(body, "Button", name, open);
            }

            internal void Show(string message, bool angry, bool waiting, int days, bool canDiscuss)
            {
                row.gameObject.SetActive(!string.IsNullOrEmpty(message));
                if (!row.gameObject.activeSelf)
                    return;
                status.text = Status(angry, waiting);
                tint.color = angry ? new Color32(143, 45, 46, 255) : waiting ? new Color32(155, 115, 46, 255) :
                    new Color32(155, 78, 46, 255);
                caption.text = message;
                remaining.text = angry ? Localize("∞ 天", "∞ days") : Localize(days + " 天", days == 1 ? "1 day" : days + " days");
                discuss.interactable = canDiscuss;
            }
        }

        private readonly RectTransform root, items, foldArrow;
        private readonly Text headerStatus;
        private readonly Image headerIcon;
        private readonly EventRow salary, lineup;
        private int current;

        internal LegacyOpeningSalaryEmotionView(Transform parent, Font font, Action<int> openSalary, Action<int> openLineup,
            Action refresh)
        {
            root = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/salary_emotion", parent, "Original Salary Emotion", font).transform;
            root.anchorMin = root.anchorMax = root.pivot = Vector2.one;
            root.anchoredPosition = new Vector2(-6, -40);
            foldArrow = (RectTransform)root.Find("Button/Image (1)");
            items = (RectTransform)root.Find("Items");
            // UITeamRelation.ResetEmotion clones the original item before binding each event.
            var row = (RectTransform)items.Find("EmotionItem");
            var other = UnityEngine.Object.Instantiate(row, items, false);
            other.name = "Lineup Emotion Item";
            salary = new EventRow(row, "Discuss Player Salary Again", () => openSalary?.Invoke(current));
            lineup = new EventRow(other, "Discuss Player Lineup Again", () => openLineup?.Invoke(current));
            var title = root.Find("Button/Title");
            headerStatus = title.Find("Text").GetComponent<Text>();
            headerIcon = title.Find("Image").GetComponent<Image>();
            LegacyOpeningCareerMenu.Bind(root, "Button", "Toggle Player Salary Emotion", () =>
            {
                items.gameObject.SetActive(!items.gameObject.activeSelf);
                refresh();
            });
        }

        private static string Status(bool angry, bool waiting) => angry ? Localize("愤怒", "Angry") :
            waiting ? Localize("观望", "Reconsidering") : Localize("不满", "Unhappy");

        internal float Show(LegacyOpeningTeamRelations model, int member)
        {
            root.gameObject.SetActive(member != 0);
            if (member == 0)
            {
                current = 0;
                return 0;
            }
            var pay = model.SalaryConcernOn(member);
            var squad = model.LineupConcernOn(member);
            if (current != member) items.gameObject.SetActive(true);
            current = member;
            foldArrow.localEulerAngles = new Vector3(0, 0, items.gameObject.activeSelf ? -90 : 0);
            // UITeamRelation shows the overall mood in the header, the state of each event below.
            // The prefab's placeholder is face_10 (angry), even when the player is calm.
            var state = model.GetPlayerCardEmotion(member);
            headerStatus.text = state.Angry || state.Discontent ? Status(state.Angry, false) :
                LegacyOpeningTeamRelations.MoodName(state.Mood);
            headerIcon.sprite = LegacyOpeningPlayerCardArt.EmotionIcon(state.Mood, state.Discontent, state.Angry);
            string message = pay.Waiting && !pay.Angry
                ? Localize("团建调解有机会降低薪资要求或消除不满。", "Mediation may lower the salary demand or resolve the concern.")
                : Localize("我的工资有点太少了", "My salary is too low");
            salary.Show(pay.Active ? message : null, pay.Angry, pay.Waiting, pay.Days, !pay.Angry);
            lineup.Show(squad.Caption, squad.Angry, squad.Waiting, squad.Days, model.LineupDialogueFor(member).HasValue);
            return Resize();
        }

        private float Resize()
        {
            // Let the original vertical layout measure wrapped captions at their authored width.
            float height = 40;
            if (items.gameObject.activeSelf)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(items);
                height += LayoutUtility.GetPreferredHeight(items);
            }
            root.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            var viewport = ((RectTransform)root.parent).rect;
            float scale = Mathf.Clamp(Mathf.Min(viewport.width / 520, viewport.height / 465,
                viewport.height * 0.34f / height), 0.1f, 1);
            root.localScale = new Vector3(scale, scale, 1);
            // The top 40 units of the graph's header are already allocated to the mood strip.
            return Mathf.Min(0.39f, Mathf.Max(0, height * scale - 40) / Mathf.Max(1, viewport.height));
        }
    }
}
