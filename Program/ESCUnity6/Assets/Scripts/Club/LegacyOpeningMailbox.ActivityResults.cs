using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using ActivityResult = ESportsClub.Club.LegacyOpeningTeamRelations.Result;
using ActivityType = ESportsClub.Club.LegacyOpeningCoachOptions.ActivityType;
using Relations = ESportsClub.Club.LegacyOpeningTeamRelations;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private RectTransform activityPaper;

        private void HideActivityLetter()
        {
            if (activityPaper == null) return;
            CloseLetterMember();
            activityPaper.gameObject.SetActive(false);
            Destroy(activityPaper.gameObject);
            activityPaper = null;
        }

        private void ShowActivityLetter(ActivityResult result)
        {
            var type = result.Activity.Type;
            string key = type switch
            {
                ActivityType.Normal => "team_relations",
                ActivityType.Morale => "team_morale",
                ActivityType.Emotion => "team_mood",
                _ => throw new ArgumentOutOfRangeException(nameof(type))
            };
            activityPaper = CreateMailPaper("Team Building Letter");
            var scroll = CreateClubLetterScroll(activityPaper, key, "Content_" + result.EmailType);
            var content = scroll.content;
            Button confirm = null;
            confirm = CreateFinanceMailConfirmation(activityPaper, "Acknowledge Social Mail", Confirm);
            SetReceipt();
            void SetReceipt()
            {
                SetFinanceMailConfirmation(confirm, !result.IsAcknowledged);
                confirm.name = result.IsAcknowledged ? "Acknowledged Activity Mail" : "Acknowledge Social Mail";
                socialGroups[showingSocial.Key].SetReadState(result.IsRead, selected: true);
                RefreshUnreadCount();
            }
            void Confirm()
            {
                if (showingSocial?.Activity != result || !league.TeamRelations.TryAcknowledge(result)) return;
                SetReceipt();
                SocialNoticeChanged?.Invoke();
            }

            foreach (var child in content.GetComponentsInChildren<ContentSizeFitter>(true))
                child.enabled = false;
            // The original mood prefab has a trailing space in the body object's name.
            var text = ClubLetterText(content, type == ActivityType.Emotion ? "content " : "content",
                ActivityIntro(result), 16);
            PlaceLetterRow(text.rectTransform, 10, 58);
            text.alignment = TextAnchor.UpperLeft;
            float y = 89;
            if (type != ActivityType.Morale)
            {
                var trend = (RectTransform)content.Find("Trend");
                PlaceLetterRow(trend, y, 130);
                if (type == ActivityType.Normal) ShowRelationshipTrend(trend, result);
                else ShowMediationTrend(trend, result);
                y += 134;
            }

            var activity = (RectTransform)content.Find("Activity");
            PlaceLetterRow(activity, y, 144);
            ClubLetterText(activity, "title", Localize("团建活动", "Team-building activity"));
            activity.Find("activity").GetComponent<Image>().sprite = LegacyOpeningTeamActivityCard.Icon(result.Activity);
            ClubLetterText(activity, "activity/name", LegacyOpeningCoachView.TeamActivityLabel(result.Activity.NameKey));
            y += 153;
            y += ShowActivityMembers((RectTransform)content.Find("Initiator"), result, 0, 1, y);
            y += ShowActivityMembers((RectTransform)content.Find("Joiner"), result, 1, result.MemberIds.Count - 1, y);
            content.sizeDelta = new Vector2(1055, y + 12);
            ResetFinanceMailScroll(scroll);
        }

        private static string ActivityIntro(ActivityResult result)
        {
            if (result.Activity.Type == ActivityType.Normal)
            {
                int closer = result.RelationChanges.Count(c => c.After < c.Before);
                int apart = result.RelationChanges.Count(c => c.After > c.Before);
                int pairs = result.RelationChanges.Count;
                if (pairs == 1 && closer == 1) return Localize("团建结束，两人的关系更亲近了。", "The two players grew closer.");
                if (pairs == 1 && apart == 1) return Localize("活动未达预期，两人的关系变疏远了。", "The two players grew further apart.");
                if (closer > 0)
                    return Localize($"团建结束，{pairs} 组队员中有 {closer} 组关系更亲近了。",
                        $"{closer} of {pairs} pairs grew closer during the activity.");
                if (apart > 0)
                    return Localize($"活动未达预期，{pairs} 组队员中有 {apart} 组关系变疏远了。",
                        $"The activity went poorly. {apart} of {pairs} pairs grew further apart.");
                return Localize("团建结束，队员之间的关系没有变化。", "The activity ended with no change in relationships.");
            }
            if (result.Activity.Type == ActivityType.Morale)
                return result.Success
                    ? Localize("团建顺利结束。以下是每位参与者的士气变化。", "The activity went well. See each participant’s morale change below.")
                    : Localize("团建未达预期。以下是每位参与者的士气变化。", "The activity went poorly. See each participant’s morale change below.");
            return result.Success
                ? Localize($"{result.MemberNames[0]} 与 {result.MemberNames[1]} 的谈话取得了进展。",
                    $"{result.MemberNames[0]} made progress in talks with {result.MemberNames[1]}.")
                : Localize($"{result.MemberNames[0]} 未能说服 {result.MemberNames[1]}。",
                    $"{result.MemberNames[0]} was unable to persuade {result.MemberNames[1]}.");
        }

        private static string MediationOutcome(ActivityResult result)
        {
            var outcome = result.Mediation;
            if (outcome.GreatSuccess) return Localize("心结已解", "Concern resolved");
            if (outcome.MadeAngry) return Localize("对方被激怒了", "Player angered");
            if (!result.Success) return Localize("调解未成功", "Mediation failed");
            if (outcome.SalaryReduced > 0)
                return Localize($"期望薪资降低 {outcome.SalaryReduced:N0}", $"Salary request down by {outcome.SalaryReduced:N0}");
            if (outcome.DaysRemaining > 0)
                return Localize($"还愿意等待 {outcome.DaysRemaining} 天",
                    outcome.DaysRemaining == 1 ? "Willing to wait 1 day" : $"Willing to wait {outcome.DaysRemaining} days");
            return Localize("谈话有进展，问题尚未解决", "Progress made, concern remains");
        }

        private static void ShowMediationTrend(RectTransform panel, ActivityResult result)
        {
            PlaceLetterRow(ClubLetterText(panel, "wish", Localize("调解结果", "Mediation result")).rectTransform, 0, 28);
            var row = (RectTransform)panel.Find("Trend");
            PlaceLetterRow(row, 36, 72);
            row.sizeDelta = new Vector2(700, 72);
            row.Find("towards/UISizeBar").gameObject.SetActive(false);
            var outcome = result.Mediation;
            ClubLetterText(row, "towards/Text", outcome.GreatSuccess ? Localize("圆满解决", "Resolved")
                : result.Success ? Localize("有进展", "Progress") : Localize("未成功", "Failed"));
            var face = row.Find("face").GetComponent<Image>();
            face.sprite = LegacyOpeningPlayerCardArt.EmotionIcon(result.Success ? Relations.EmotionState.Calm : Relations.EmotionState.Low,
                false, outcome.MadeAngry);
            var stats = ClubLetterText(row, "stats", MediationOutcome(result), 15);
            PlaceLetterRow(stats.rectTransform, 4, 64);
            stats.rectTransform.sizeDelta = new Vector2(252, 64);
            stats.rectTransform.anchoredPosition = new Vector2(44, -4);
            stats.alignment = TextAnchor.MiddleCenter;
            ClubLetterText(row, "days/Text", outcome.GreatSuccess ? Localize("已解决", "Closed")
                : outcome.SalaryReduced > 0 ? Localize("薪资要求", "Salary request")
                : outcome.DaysRemaining > 0 ? Localize("观察期", "Waiting period") : Localize("待跟进", "Follow up"));
        }

        private static void ShowRelationshipTrend(RectTransform panel, ActivityResult result)
        {
            PlaceLetterRow(ClubLetterText(panel, "wish", Localize("队员关系变化", "Relationship change")).rectTransform, 0, 28);
            float improvement = result.RelationChanges.Count == 0 ? 0 :
                result.RelationChanges.Average(c => c.Before - c.After);
            var background = (RectTransform)panel.Find("bg");
            PlaceLetterRow(background, 30, 98);
            background.sizeDelta = new Vector2(502, 98);
            var trend = panel.Find("towards");
            var caption = improvement > 0 ? Localize("更亲近", "Closer") :
                improvement < 0 ? Localize("更疏远", "Further apart") : Localize("无变化", "Unchanged");
            ClubLetterText(trend, "Text", caption);
            var bar = trend.Find("UISizeBar");
            bar.gameObject.SetActive(true);
            // Both original grids have 25 divisions, but use different template widths.
            var track = bar.Find("UIbarBG").GetComponent<GridLayoutGroup>();
            var fill = bar.Find("UIbarFront").GetComponent<GridLayoutGroup>();
            fill.cellSize = track.cellSize;
            fill.spacing = track.spacing;
            LegacyRosterExperienceBar.BindOriginal(bar).Show(Mathf.Min(25, Mathf.Abs(improvement)), 25);
            if (improvement < 0)
                foreach (var cell in bar.Find("UIbarFront").GetComponentsInChildren<Image>())
                    cell.color = new Color32(219, 91, 100, 255);
            var detail = LegacyOpeningScheduleView.Label("Mean relationship change", panel,
                panel.Find("wish").GetComponent<Text>().font,
                Localize($"平均亲近度 {improvement:+0.##;-0.##;0}", $"Mean closeness {improvement:+0.##;-0.##;0}"),
                17, new Vector2(.1f, 0), new Vector2(.9f, .23f), TextAnchor.MiddleCenter);
            detail.raycastTarget = false;
        }

        private float ShowActivityMembers(RectTransform section, ActivityResult result, int start, int count, float y)
        {
            bool morale = result.Activity.Type == ActivityType.Morale;
            if (count <= 0)
            {
                section.gameObject.SetActive(false);
                return 0;
            }

            // Layout groups in the original letter expected a fixed roster. Wrap each additional line inside the scroll area.
            int perLine = morale ? 2 : 6;
            int lineHeight = morale ? 154 : 146;
            int rows = (count + perLine - 1) / perLine;
            int height = 42 + rows * lineHeight;
            foreach (var layout in section.GetComponentsInChildren<LayoutGroup>(true))
                layout.enabled = false;
            PlaceLetterRow(section, y, height);
            section.sizeDelta = new Vector2(Mathf.Max(480, Mathf.Min(perLine, count) * (morale ? 430 : 157)), height);
            var title = ClubLetterText(section, "title", start == 0 ? Localize("发起人", "Organizer") :
                Localize("参与者", "Participants"));
            PlaceLetterRow(title.rectTransform, 0, 30);
            title.alignment = TextAnchor.MiddleCenter;
            var people = (RectTransform)section.Find("Person");
            PlaceLetterRow(people, 37, rows * lineHeight);
            var template = (RectTransform)people.Find(morale ? "Member" : "member");
            for (int i = count - 1; i >= 0; --i)
            {
                int index = start + i;
                var item = i == 0 ? template : Instantiate(template, people, false);
                item.name = "Activity Member " + index;
                int inLine = Math.Min(perLine, count - i / perLine * perLine);
                float x = (i % perLine - (inLine - 1) * .5f) * (morale ? 430 : 157);
                item.anchorMin = item.anchorMax = new Vector2(.5f, 1);
                item.pivot = new Vector2(.5f, .5f);
                item.sizeDelta = morale ? new Vector2(410, 134) : new Vector2(63, 76);
                item.anchoredPosition = new Vector2(x, -(i / perLine * lineHeight + (morale ? 68 : 50)));
                item.gameObject.SetActive(true);
                int id = result.MemberIds[index];
                var card = morale ? item.Find("member") : item;
                var member = league.AllPlayerMembers.FirstOrDefault(m => m.Id == id);
                if (member != null)
                    LegacyOpeningTeamBuildingView.ShowPortrait(card, member);
                else
                    foreach (string layer in new[] { "head", "hair", "glass", "bread" })
                        card.Find(layer).gameObject.SetActive(false);

                // The morale item wraps the original head. The other two mail types put the button on the item.
                var retired = member == null ? league.RetiredPlayers.FirstOrDefault(r =>
                    r.Member.Id == id && r.Day <= currentDate.Date) : null;
                var inspect = LegacyOpeningSocialPanel.Wire(card, card.name, () =>
                {
                    if (showingSocial?.Activity != result) return;
                    if (member != null) ShowLetterMember(member);
                    else if (retired != null) RetiredProfileRequested?.Invoke(retired);
                });
                inspect.interactable = member != null || retired != null;
                inspect.targetGraphic.raycastTarget = inspect.interactable;

                var names = card.GetComponentsInChildren<Text>(true).Where(label => label.name == "name").ToArray();
                for (int j = 0; j < names.Length; j++)
                {
                    names[j].gameObject.SetActive(j == 0);
                    names[j].supportRichText = false;
                    names[j].text = result.MemberNames[index];
                    names[j].resizeTextMaxSize = 18;
                    names[j].resizeTextMinSize = 11;
                    names[j].resizeTextForBestFit = true;
                }
                if (morale) ShowActivityMorale(item, result.MoraleChanges.Single(change => change.MemberId == id));
            }
            return height + 6;
        }

        private static void ShowActivityMorale(RectTransform item, Relations.MoraleChange change)
        {
            ShowState("Text", "m1", change.Before);
            ShowState("Text (1)", "m2", change.After);
            void ShowState(string label, string icon, Relations.MoraleState state)
            {
                ClubLetterText(item, label, Relations.MoraleName(state));
                var arrow = item.Find(icon).GetComponent<Image>();
                arrow.color = (int)state > 0 ? new Color32(95, 214, 60, 255)
                    : (int)state < 0 ? new Color32(246, 95, 76, 255) : new Color32(246, 188, 51, 255);
                arrow.rectTransform.localRotation = Quaternion.Euler(0, 0, (int)state * 45 - 90);
            }
            var amount = LegacyOpeningScheduleView.Label("Morale change", item,
                item.Find("Text").GetComponent<Text>().font,
                change.Amount.ToString("+0.##;-0.##;0") + (change.Diminished ? Localize("（效果递减）", " (reduced)") : ""),
                16, new Vector2(.43f, 0), new Vector2(1, .2f), TextAnchor.MiddleCenter);
            amount.raycastTarget = false;
        }
    }
}
