using System;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.UI;
using EmotionState = ESportsClub.Club.LegacyOpeningTeamRelations.EmotionState;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningSalaryEmotionView
    {
        private sealed class EventRow
        {
            private readonly RectTransform row;
            private readonly Text status, caption, remaining;
            private readonly Image tint;
            private readonly Button discuss, choose;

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
                if (open == null)
                    return;
                // The original speech bubble is small. The whole item opens the same event,
                // including its status and countdown, without rebinding by sibling index.
                choose = row.gameObject.AddComponent<Button>();
                choose.targetGraphic = row.GetComponent<Image>();
                choose.transition = Selectable.Transition.None;
                choose.onClick.AddListener(() =>
                {
                    if (discuss.isActiveAndEnabled && discuss.IsInteractable())
                        discuss.onClick.Invoke();
                });
            }

            private static string Days(int days) => Localize(days + " 天", days == 1 ? "1 day" : days + " days");

            internal void Show(string message, bool angry, bool waiting, int days, bool canDiscuss)
            {
                bool visible = !string.IsNullOrEmpty(message);
                choose.interactable = discuss.interactable = visible && canDiscuss;
                row.gameObject.SetActive(visible);
                if (!visible)
                    return;
                status.text = LegacyOpeningTeamRelations.ConcernStatus(angry, waiting);
                tint.color = angry ? new Color32(143, 45, 46, 255) : waiting ? new Color32(155, 115, 46, 255) :
                    new Color32(155, 78, 46, 255);
                caption.text = message;
                remaining.text = angry ? Localize("∞ 天", "∞ days") : Days(days);
            }

            // UITeamMemberEmotionItem.Show lists ordinary emotions after the dialogue events.
            internal void ShowEffect(EmotionState mood, string reason, int days)
            {
                bool visible = days > 0 && !string.IsNullOrEmpty(reason);
                row.gameObject.SetActive(visible);
                if (!visible)
                    return;
                status.text = LegacyOpeningTeamRelations.MoodName(mood);
                tint.color = mood == EmotionState.Excited ? new Color32(89, 141, 48, 255) : new Color32(155, 78, 46, 255);
                caption.text = reason;
                remaining.text = Days(days);
            }
        }

        private readonly RectTransform root, items, foldArrow, lineupRow;
        private readonly ScrollRect scroll;
        private readonly Text headerStatus;
        private readonly Image headerIcon;
        private readonly EventRow salary, lineup, promotion, match, personal;
        private readonly bool preview;
        private int current;

        internal LegacyOpeningSalaryEmotionView(Transform parent, Font font, Action<int> openSalary, Action<int> openLineup,
            Action refresh)
        {
            root = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/salary_emotion", parent, "Original Salary Emotion", font).transform;
            root.anchorMin = root.anchorMax = root.pivot = Vector2.one;
            preview = openSalary == null && openLineup == null;
            root.anchoredPosition = new Vector2(-6, preview ? 0 : -40);
            root.Find("Button/Text").GetComponent<Text>().text = Localize("情绪", "Mood");
            foldArrow = (RectTransform)root.Find("Button/Image (1)");
            items = (RectTransform)root.Find("Items");
            items.name = "Emotion Rows";
            var viewport = LegacyOpeningScheduleView.Rect("Items", root, Vector2.up, Vector2.one);
            viewport.pivot = Vector2.up;
            viewport.anchoredPosition = new Vector2(0, -40);
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            items.SetParent(viewport, false);
            items.anchoredPosition = Vector2.zero;
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = items;
            scroll.horizontal = scroll.inertia = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 45;
            // UITeamRelation.ResetEmotion clones the original item before binding each event.
            var row = (RectTransform)items.Find("EmotionItem");
            lineupRow = UnityEngine.Object.Instantiate(row, items, false);
            lineupRow.name = "Lineup Emotion Item";
            EventRow Effect(string source)
            {
                var copy = UnityEngine.Object.Instantiate(row, items, false);
                copy.name = source + " Emotion Item";
                return new EventRow(copy, source + " Emotion Info", null);
            }
            promotion = Effect("Promotion");
            match = Effect("Match");
            personal = Effect("Personal");
            salary = new EventRow(row, "Discuss Player Salary Again", () => openSalary?.Invoke(current));
            lineup = new EventRow(lineupRow, "Discuss Player Lineup Again", () => openLineup?.Invoke(current));
            var title = root.Find("Button/Title");
            headerStatus = title.Find("Text").GetComponent<Text>();
            headerIcon = title.Find("Image").GetComponent<Image>();
            LegacyOpeningCareerMenu.Bind(root, "Button", preview ? "Toggle Relationship Mood" : "Toggle Player Salary Emotion", () =>
            {
                scroll.gameObject.SetActive(!scroll.gameObject.activeSelf);
                refresh();
            });
        }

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
            if (current != member)
            {
                scroll.gameObject.SetActive(true);
                items.anchoredPosition = Vector2.zero;
            }
            items.gameObject.SetActive(true);
            current = member;
            // UITeamRelation shows the overall mood in the header, the state of each event below.
            // The prefab's placeholder is face_10 (angry), even when the player is calm.
            var state = model.GetPlayerCardEmotion(member);
            headerStatus.text = state.Angry || state.Discontent ? LegacyOpeningTeamRelations.ConcernStatus(state.Angry, false) :
                LegacyOpeningTeamRelations.MoodName(state.Mood);
            headerIcon.sprite = LegacyOpeningPlayerCardArt.EmotionIcon(state.Mood, state.Discontent, state.Angry);
            int index = model.LineupPrecedesSalary(member) ? 0 : 1;
            if (lineupRow.GetSiblingIndex() != index)
                lineupRow.SetSiblingIndex(index);
            string message = Localize("我的工资有点太少了", "My salary is too low");
            if (pay.Waiting && !pay.Angry)
            {
                string topic = model.MediationTopic(member);
                message = squad.Waiting
                    ? Localize($"薪资仍可再谈。当前优先调解{topic}。", $"Pay talks can resume. Mediation priority · {topic}")
                    : Localize("团建调解有机会降低薪资要求或消除不满。", "Mediation may lower the salary demand or resolve the concern.");
            }
            salary.Show(pay.Active ? message : null, pay.Angry, pay.Waiting, pay.Days, !preview && !pay.Angry);
            lineup.Show(squad.Caption, squad.Angry, squad.Waiting, squad.Days, !preview && model.LineupDialogueFor(member).HasValue);
            var effect = model.MoodEffects(member);
            promotion.ShowEffect(EmotionState.Excited, Localize("联赛成功晋级，非常兴奋。", "Team promoted. Very excited."),
                effect.PromotionDays);
            match.ShowEffect(effect.Match, effect.Match switch
            {
                EmotionState.Excited => Localize("赢得比赛，非常兴奋。", "Won the match. Very excited."),
                EmotionState.Low => Localize("输掉比赛，感到失落。", "Lost the match. Feeling low."),
                EmotionState.Sad => Localize("好友离队，有些难过。", "A good friend left the team. Feeling sad."),
                _ => null
            }, effect.MatchDays);
            // The existing personal effect is set by a pay rise or an endorsement, never both at once.
            personal.ShowEffect(effect.Personal, effect.Personal switch
            {
                EmotionState.Excited => Localize("涨工资了，非常兴奋。", "Salary raised. Very excited."),
                EmotionState.Low => Localize("代言让我心情不佳。", "Feeling low after an endorsement."),
                _ => null
            }, effect.PersonalDays);
            return Resize();
        }

        internal float ShowCandidate()
        {
            // Non-club profiles use the same calm default as LegacyOpeningPlayerCardState.
            // Do not look up a free agent's local market ID in the club's concern tables.
            if (current != 0) scroll.gameObject.SetActive(true);
            current = 0;
            const EmotionState calm = EmotionState.Calm;
            headerStatus.text = LegacyOpeningTeamRelations.MoodName(calm);
            headerIcon.sprite = LegacyOpeningPlayerCardArt.EmotionIcon(calm, false, false);
            items.gameObject.SetActive(false);
            return Resize();
        }

        private float Resize()
        {
            // Let the original vertical layout measure wrapped captions at their authored width.
            bool expanded = scroll.gameObject.activeSelf;
            foldArrow.localEulerAngles = new Vector3(0, 0, expanded ? -90 : 0);
            float contentHeight = 0;
            if (expanded && items.gameObject.activeSelf)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(items);
                contentHeight = LayoutUtility.GetPreferredHeight(items);
            }
            var viewport = ((RectTransform)root.parent).rect;
            float scale = Mathf.Clamp(Mathf.Min(viewport.width / 520, viewport.height / 465), 0.1f, 1);
            // Keep the authored row size and scroll long lists below the fixed mood strip.
            float visible = Mathf.Min(contentHeight, Mathf.Max(45, viewport.height * 0.34f / scale - 40));
            float height = visible + 40;
            scroll.viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, visible);
            scroll.enabled = contentHeight > visible;
            items.anchoredPosition = new Vector2(0, Mathf.Clamp(items.anchoredPosition.y, 0, contentHeight - visible));
            root.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            root.localScale = new Vector3(scale, scale, 1);
            // The top 40 units of the graph's header are already allocated to the mood strip.
            return Mathf.Min(0.39f, Mathf.Max(0, height * scale - 40) / Mathf.Max(1, viewport.height));
        }
    }
}
