using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Notice = ESportsClub.Club.LegacyOpeningInjuries.Notice;
using NoticeType = ESportsClub.Club.LegacyOpeningInjuries.NoticeType;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private const int PlayerCategory = 3;
        private Action refreshInjuryCaptions;
        private readonly Dictionary<(DateTime Day, int MemberId, NoticeType Type), LegacyOpeningMailGroup> injuryGroups = new();
        private Notice showingInjury;
        private RectTransform injuryPanel;
        private Text injuryTitle, injuryBody;
        private Button acknowledgeInjury;
        internal event Action InjuryNoticeChanged;
        internal event Action InjuryHealthRequested;

        private Notice RefreshInjuryGroups()
        {
            foreach (var group in injuryGroups.Values)
                group.gameObject.SetActive(false);
            if (category.value != 0 && category.value != PlayerCategory)
                return null;

            var visible = league.Injuries.Visible(currentDate).ToArray();
            foreach (var notice in visible)
            {
                var key = notice.Id;
                if (!injuryGroups.TryGetValue(key, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = "Player Health Mail";
                    var rect = (RectTransform)group.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                    group.Initialize(Localize("选手", "Player"), () =>
                    {
                        var selected = league.Injuries.Visible(currentDate).FirstOrDefault(item => item.Id == key);
                        if (selected != null)
                            OpenInjuryNotice(selected);
                    });
                    injuryGroups.Add(key, group);
                }
                string date = notice.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - notice.Day).Days);
                group.gameObject.SetActive(true);
                group.SetCategoryLabel(Localize("选手", "Player"));
                group.Show(true, date, notice.Title, notice.MemberName);
                group.SetReadState(notice.IsRead, showingInjury == notice);
            }
            return visible.FirstOrDefault(notice => !notice.IsAcknowledged) ?? visible.FirstOrDefault();
        }

        private void LayoutInjuryGroups(ref float y, float gap, bool immediate)
        {
            foreach (var entry in injuryGroups.OrderByDescending(item => item.Key.Day).ThenBy(item => item.Key.MemberId))
            {
                var group = entry.Value;
                if (!group.gameObject.activeSelf)
                    continue;
                ((RectTransform)group.transform).anchoredPosition = new Vector2(0, -y);
                y += group.StepLayout(immediate) + gap;
            }
        }

        private void HidePlayerReports()
        {
            HideSocialMail();
            HideTrainingReport();
            HideMatchMail();
            if (showingInjury != null)
                injuryGroups[showingInjury.Id].SetReadState(showingInjury.IsRead, selected: false);
            showingInjury = null;
            if (injuryPanel != null)
                injuryPanel.gameObject.SetActive(false);
        }

        private void OpenInjuryNotice(Notice notice)
        {
            HidePlayerReports();
            HideSponsor();
            HideWinterTransfer();
            HideRegistration();
            HideCupReward();
            HidePayroll();
            message.SetActive(false);
            showingFacility = false;
            if (facilityReceipt != null)
                facilityReceipt.transform.parent.gameObject.SetActive(false);
            if (facilityGroup != null && league.FacilityMail is { } facility)
                facilityGroup.SetReadState(facility.ReportRead, selected: false);
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(league.WelcomeMail.IsRead, selected: false);

            showingInjury = notice;
            bool changed = !notice.IsRead;
            league.Injuries.MarkRead(notice);
            if (league.Settings.IsEmailAutoConfirmed(Email.PlayerInjury))
                changed |= league.Injuries.TryAcknowledge(notice);
            if (injuryPanel == null)
                CreateInjuryPanel();
            RefreshInjuryPanel();
            if (changed)
                InjuryNoticeChanged?.Invoke();
        }

        private void RefreshInjuryPanel()
        {
            refreshInjuryCaptions();
            injuryTitle.text = showingInjury.Title;
            injuryBody.text = showingInjury.Body;
            acknowledgeInjury.gameObject.SetActive(!showingInjury.IsAcknowledged);
            injuryGroups[showingInjury.Id].SetReadState(showingInjury.IsRead, selected: true);
            injuryPanel.gameObject.SetActive(true);
            RefreshUnreadCount();
        }

        private void CreateInjuryPanel()
        {
            var source = (RectTransform)message.transform;
            injuryPanel = Rect("Player Health Mail Panel", source.parent, source.anchorMin, source.anchorMax);
            injuryPanel.pivot = source.pivot;
            injuryPanel.sizeDelta = source.sizeDelta;
            injuryPanel.anchoredPosition = source.anchoredPosition;
            injuryPanel.gameObject.AddComponent<Image>().color = new Color(0.10f, 0.16f, 0.24f);
            injuryTitle = Label("Player Health Mail Heading", injuryPanel, sender.font, "", 27,
                new Vector2(0.06f, 0.84f), new Vector2(0.94f, 0.97f), TextAnchor.MiddleLeft);
            injuryBody = Label("Player Health Mail Body", injuryPanel, sender.font, "", 21,
                new Vector2(0.06f, 0.3f), new Vector2(0.94f, 0.8f), TextAnchor.UpperLeft);
            AddButton("View Health From Mail", injuryPanel, sender.font, "查看状态",
                new Vector2(0.41f, 0.055f), new Vector2(0.67f, 0.18f), () => InjuryHealthRequested?.Invoke());
            acknowledgeInjury = AddButton("Acknowledge Player Health Mail", injuryPanel, sender.font, "确认",
                new Vector2(0.70f, 0.055f), new Vector2(0.94f, 0.18f), () =>
                {
                    if (!league.Injuries.TryAcknowledge(showingInjury))
                        return;
                    RefreshInjuryPanel();
                    InjuryNoticeChanged?.Invoke();
                });
            refreshInjuryCaptions = BindCaptions(injuryPanel.gameObject);
        }
    }
}
