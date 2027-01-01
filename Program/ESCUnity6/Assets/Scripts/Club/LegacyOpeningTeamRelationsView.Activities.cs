using System;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningSocialPanel;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Plan = ESportsClub.Club.LegacyOpeningTeamRelations.Plan;
using UnityEngine.EventSystems;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTeamRelationsView
    {
        private Text activeSummary;
        private RectTransform activityInfo;
        private ScrollRect activityScroll;
        private readonly RectTransform[] activityCards = new RectTransform[LegacyOpeningRecruitment.RosterLimit];

        private void BuildActivities()
        {
            var activity = relationsPage.Find("Activity");
            activeSummary = Copy(activity, "Text");
            activeSummary.name = "Active Team Activity Summary";
            activityInfo = (RectTransform)relationsPage.Find("TeamBuildingPanel");
            var group = activityInfo.gameObject.AddComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false;
            activityInfo.gameObject.SetActive(false);
            activityInfo.SetAsLastSibling();
            activityInfo.anchoredPosition = new Vector2(350, -32);
            var viewport = Rect("Team Activity Viewport", activity, Vector2.zero, Vector2.one);
            Place(viewport, 0, 38, 324, 755);
            viewport.gameObject.AddComponent<RectMask2D>();
            activityScroll = viewport.gameObject.AddComponent<ScrollRect>();
            activityScroll.horizontal = false;
            activityScroll.movementType = ScrollRect.MovementType.Clamped;
            activityScroll.scrollSensitivity = 36;
            activityScroll.viewport = viewport;
            var list = (RectTransform)activity.Find("Items");
            list.GetComponent<VerticalLayoutGroup>().enabled = false;
            list.SetParent(viewport, false);
            activityScroll.content = list;
            while (list.childCount < activityCards.Length)
                Clone(list.GetChild(0), list, "Extra activity");
            for (int i = 0; i < activityCards.Length; i++)
            {
                int index = i;
                var card = activityCards[i] = (RectTransform)list.GetChild(i);
                Place(card, 0, i * 187, 324, 178);
                Wire(card.Find("Empty/Add"), $"Add Team Activity {i}", () => SwitchPage(Page.Arrange));
                var row = card.Find("Doing");
                var description = Copy(row, "Text");
                description.name = $"Active Team Activity {i}";
                description.alignment = TextAnchor.MiddleCenter;
                description.resizeTextForBestFit = true;
                description.resizeTextMinSize = 12;
                description.resizeTextMaxSize = 16;
                Place(description.transform, 8, 29, 306, 77);
                activeRows[i] = description;
                var info = row.Find("i");
                info.GetComponent<Image>().raycastTarget = true;
                var trigger = info.gameObject.AddComponent<EventTrigger>();
                void On(EventTriggerType type, Action action)
                {
                    var entry = new EventTrigger.Entry { eventID = type };
                    entry.callback.AddListener(_ => action());
                    trigger.triggers.Add(entry);
                }
                On(EventTriggerType.PointerEnter, () => ShowActivityInfo(index));
                On(EventTriggerType.PointerExit, () => activityInfo.gameObject.SetActive(false));
                var portraits = row.GetComponentsInChildren<Button>(true);
                for (int j = 0; j < portraits.Length; j++)
                {
                    int slot = j;
                    var face = portraits[j].transform;
                    Wire(face, $"Activity {index} Member {j}", () =>
                    {
                        var plan = model.ActivePlans.ElementAtOrDefault(index);
                        if (!face.gameObject.activeInHierarchy || plan == null || slot >= plan.MemberIds.Count)
                            return;
                        // UITeamMemberHead.ShowUITeamMember opens this participant's profile.
                        // Keep the graph on the same player when the sheet closes.
                        Focus(plan.MemberIds[slot]);
                    });
                    var name = Copy(face, "nickname");
                    name.alignment = TextAnchor.MiddleCenter;
                    name.lineSpacing = .92f;
                    name.resizeTextMaxSize = 18;
                }
            }
        }

        private void RefreshActivities()
        {
            var plans = model.ActivePlans;
            activeSummary.text = plans.Count == 0 ? Localize("暂无进行中的团建", "No active events") :
                Localize($"进行中的团建 · {plans.Count} 项", $"Active events · {plans.Count}");
            int count = Math.Min(activityCards.Length, Math.Max(4, plans.Count + 1));
            // Selecting or editing a player refreshes every card, including those below the fold.
            float height = 187 * count;
            float offset = Mathf.Clamp(activityScroll.content.anchoredPosition.y, 0,
                Mathf.Max(0, height - activityScroll.viewport.rect.height));
            Place(activityScroll.content, 0, -offset, 324, height);
            activityScroll.StopMovement();
            activityInfo.gameObject.SetActive(false);
            for (int i = 0; i < activityCards.Length; i++)
            {
                var card = activityCards[i];
                card.gameObject.SetActive(i < count);
                var doing = card.Find("Doing");
                card.Find("Empty").gameObject.SetActive(i >= plans.Count);
                doing.gameObject.SetActive(i < plans.Count);
                if (i >= plans.Count)
                    continue;
                var plan = plans[i];
                var activity = plan.Activity;
                bool detail = page == Page.Active;
                var icon = doing.Find("i").GetComponent<Image>();
                icon.sprite = LegacyOpeningTeamActivityCard.Icon(activity);
                // The authored card has five portrait buttons. Put the activity icon beside
                // the title for a larger party so every guest has a separate hit target.
                int participants = plan.MemberIds.Count;
                bool fullRow = participants > 3;
                if (detail)
                    Place(icon.transform, 145, 104, 32, 30);
                else if (fullRow)
                    Place(icon.transform, 275, 1, 32, 30);
                else
                    Place(icon.transform, 247, 33, 58, 58);
                float stride = fullRow ? 320f / participants : 79;
                float left = fullRow ? 2 + (stride - 52) / 2 : 20;
                float labelWidth = Mathf.Min(76, stride - 3);
                var members = doing.GetComponentsInChildren<Button>(true);
                for (int j = 0; j < members.Length; j++)
                {
                    var person = members[j].transform;
                    var member = j >= plan.MemberIds.Count ? null : roster.FirstOrDefault(m => m.Id == plan.MemberIds[j]);
                    person.gameObject.SetActive(!detail && member != null);
                    if (member == null || detail)
                        continue;
                    Place(person, left + stride * j, 34, 52, 66);
                    LegacyOpeningTeamBuildingView.ShowPortrait(person, member);
                    var label = SetNickname(person, member);
                    Place(label.transform, (52 - labelWidth) / 2, 67, labelWidth, 30);
                    // The prefab's face layers are 65.5 units wide, wider than a five-person slot.
                    foreach (Transform layer in person)
                        if (layer != label.transform)
                            layer.localScale = Vector3.one * (participants == 5 ? .92f : 1f);
                }
                Copy(doing, "Name").text = ActivityName(activity);
                Copy(doing, "Bg/Text").text = Remaining(plan);
                Progress(doing.Find("Bg/Progress"), plan);
                var row = activeRows[i];
                row.gameObject.SetActive(detail);
                if (!detail)
                    continue;
                string organizer = MemberName(plan.MemberIds.First());
                string guests = string.Join(Localize("、", ", "), plan.MemberIds.Skip(1).Select(MemberName));
                string group = guests.Length > 0 ? Localize("  ·  参与者 ", "  ·  Guests: ") + guests : "";
                row.text = $"{ActivityName(activity)}  ·  {FormatShortDate(plan.Started)}–{FormatShortDate(plan.EndsOn)}  ·  {Remaining(plan)}\n" +
                    Localize($"组织者 {organizer}", $"Organizer: {organizer}") + group;
                if (activity.Type == LegacyOpeningCoachOptions.ActivityType.Emotion && plan.MemberIds.Count > 1)
                    row.text += Localize("\n当前调解 · ", "\nCurrent focus · ") + model.MediationTopic(plan.MemberIds[1]);
            }
        }

        private string Remaining(Plan plan)
        {
            int days = Math.Max(0, (plan.EndsOn - day).Days);
            return Localize($"剩余 {days} 天", $"Days left: {days}");
        }

        private void Progress(Transform bar, Plan plan)
        {
            float fraction = Mathf.Clamp01((float)(day - plan.Started).TotalDays / Mathf.Max(1, plan.Activity.Days));
            bar.localScale = new Vector3(fraction, 1, 1);
        }

        private void ShowActivityInfo(int index)
        {
            var plan = model.ActivePlans.ElementAtOrDefault(index);
            if (plan == null)
                return;
            var card = activityInfo.Find("Activity");
            LegacyOpeningTeamActivityCard.Show(card, plan.Activity);
            foreach (var title in new[] { ("Request", "关系要求", "Relationship"), ("Number", "人数", "Participants"),
                         ("Time", "时间", "Duration"), ("Cost", "花费", "Cost"), ("Effect", "效果", "Effect"),
                         ("Risk", "风险", "Risk") })
                Copy(card, title.Item1 + "Text").text = Localize(title.Item2, title.Item3);
            card.Find("TypeIcon").gameObject.SetActive(false);
            Copy(card, "Type").text = plan.Activity.Type switch
            {
                LegacyOpeningCoachOptions.ActivityType.Morale => Localize("士气", "Morale"),
                LegacyOpeningCoachOptions.ActivityType.Emotion => Localize("调解", "Mediation"),
                _ => Localize("关系", "Bonds")
            };
            Copy(activityInfo, "Progress/Progress/Text").text = Remaining(plan);
            Progress(activityInfo.Find("Progress/Progress/Progress"), plan);
            for (int i = 0; i < 10; i++)
            {
                var person = activityInfo.Find($"MemberRow{i / 5 + 1}/Member{i + 1}");
                var member = i >= plan.MemberIds.Count ? null : roster.FirstOrDefault(m => m.Id == plan.MemberIds[i]);
                person.gameObject.SetActive(member != null);
                if (member == null)
                    continue;
                LegacyOpeningTeamBuildingView.ShowPortrait(person, member);
                SetNickname(person, member);
            }
            activityInfo.Find("MemberRow2").gameObject.SetActive(plan.MemberIds.Count > 5);
            activityInfo.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(activityInfo);
        }
    }
}
