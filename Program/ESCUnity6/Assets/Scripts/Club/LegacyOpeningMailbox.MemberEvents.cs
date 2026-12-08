using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Notice = ESportsClub.Club.LegacyOpeningMemberEvents.Notice;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private readonly Dictionary<int, LegacyOpeningMailGroup> memberEventGroups = new();
        private RectTransform memberEventPaper;
        private ScrollRect memberEventScroll;
        private Text memberEventBody;
        private Button[] memberEventChoices;
        private GameObject memberEventCover;
        private Notice shownMemberEvent;

        internal event Action MemberEventChanged;

        private Notice RefreshMemberEventGroups()
        {
            foreach (var group in memberEventGroups.Values)
                group.gameObject.SetActive(false);
            if (category.value is not (0 or TeamCategory))
                return null;
            var notices = league.MemberEvents.Visible(currentDate).ToArray();
            foreach (var notice in notices)
            {
                if (!memberEventGroups.TryGetValue(notice.Id, out var group))
                {
                    int id = notice.Id;
                    group = Instantiate(groupTemplate, list.content, false);
                    var rect = (RectTransform)group.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                    group.Initialize("队伍", () => OpenMemberEvent(league.MemberEvents.Visible(currentDate)
                        .FirstOrDefault(item => item.Id == id)));
                    memberEventGroups.Add(notice.Id, group);
                }
                group.gameObject.SetActive(true);
                string date = notice.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - notice.Day).Days);
                group.Show(true, date, league.MemberEvents.Title(notice), LegacyOpeningLeague.WelcomeLetter.Sender);
                group.SetReadState(notice.IsRead, selected: false);
            }
            return notices.FirstOrDefault(notice => notice.Pending);
        }

        private void HideMemberEvent()
        {
            if (shownMemberEvent != null)
                memberEventGroups[shownMemberEvent.Id].SetReadState(shownMemberEvent.IsRead, selected: false);
            shownMemberEvent = null;
            if (memberEventPaper != null)
                memberEventPaper.gameObject.SetActive(false);
        }

        private void OpenMemberEvent(Notice notice)
        {
            if (notice == null)
                return;
            HidePlayerReports();
            HideSponsor();
            HideWinterTransfer();
            HideRegistration();
            HideCupReward();
            HidePayroll();
            HideMemberEvent();
            message.SetActive(false);
            showingFacility = false;
            if (facilityReceipt != null)
                facilityReceipt.transform.parent.gameObject.SetActive(false);
            if (facilityGroup != null && league.FacilityMail is { } facility)
                facilityGroup.SetReadState(facility.ReportRead, selected: false);
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(league.WelcomeMail.IsRead, selected: false);
            if (memberEventPaper == null)
                CreateMemberEventPaper();

            shownMemberEvent = notice;
            bool changes = !notice.IsRead;
            league.MemberEvents.MarkRead(notice);
            memberEventPaper.gameObject.SetActive(true);
            RenderMemberEvent();
            LayoutRebuilder.ForceRebuildLayoutImmediate(memberEventScroll.content);
            memberEventScroll.verticalNormalizedPosition = 1f;
            if (changes)
                MemberEventChanged?.Invoke();
        }

        private void RenderMemberEvent()
        {
            var notice = shownMemberEvent;
            var model = league.MemberEvents;
            memberEventBody.text = model.Body(notice);
            memberEventCover.SetActive(!notice.Pending);
            for (int index = 0; index < memberEventChoices.Length; index++)
            {
                var option = memberEventChoices[index];
                bool visible = index < model.ChoiceCount(notice);
                option.gameObject.SetActive(visible);
                if (!visible)
                    continue;
                Transform row = option.transform;
                row.Find("Title").GetComponent<Text>().text = model.ChoiceTitle(notice, index);
                row.Find("Content").GetComponent<Text>().text = model.ChoiceDetails(notice, index);
                row.Find("Select").gameObject.SetActive(notice.Selected == index);
                row.Find("ShineBG").gameObject.SetActive(notice.Pending);
                option.interactable = notice.Selected != index;
            }
            memberEventGroups[notice.Id].SetReadState(notice.IsRead, selected: true);
            RefreshUnreadCount();
        }

        private void CreateMemberEventPaper()
        {
            memberEventPaper = CreateMailPaper("Original Member Event Mail");
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            viewport.SetParent(memberEventPaper, false);
            FitBody(viewport);
            var prefab = Resources.Load<GameObject>("UI/Club/mail_content_event");
            var content = (RectTransform)Instantiate(prefab, viewport, false).transform;
            content.name = "Content_Event";
            memberEventBody = content.Find("Content").GetComponent<Text>();
            var choices = content.Find("Choices");
            memberEventChoices = Enumerable.Range(0, 3)
                .Select(index => choices.Find(index.ToString(CultureInfo.InvariantCulture)).GetComponent<Button>()).ToArray();
            memberEventCover = choices.Find("Cover").gameObject;
            for (int index = 0; index < memberEventChoices.Length; index++)
            {
                int selection = index;
                memberEventChoices[index].onClick.AddListener(() =>
                {
                    if (!league.MemberEvents.TryRespond(shownMemberEvent, selection))
                        return;
                    RenderMemberEvent();
                    MemberEventChanged?.Invoke();
                });
            }
            memberEventScroll = memberEventPaper.gameObject.AddComponent<ScrollRect>();
            memberEventScroll.viewport = viewport;
            memberEventScroll.content = content;
            memberEventScroll.horizontal = false;
            memberEventScroll.movementType = ScrollRect.MovementType.Clamped;
        }
    }
}
