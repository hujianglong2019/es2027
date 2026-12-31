using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Notice = ESportsClub.Club.LegacyOpeningInjuries.Notice;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using NoticeType = ESportsClub.Club.LegacyOpeningInjuries.NoticeType;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private const int PlayerCategory = 3;
        private readonly Dictionary<(DateTime Day, int MemberId, NoticeType Type), LegacyOpeningMailGroup> injuryGroups = new();
        private Notice showingInjury;
        private RectTransform injuryPanel;
        private Text injuryBody;
        private ScrollRect injuryScroll;
        private LegacyOpeningTrainingSidebar injurySidebar;
        private Button acknowledgeInjury, viewInjury, trainFromInjury, injuryPortrait;
        internal event Action<int> InjuryTrainingRequested, MailMoodRequested;
        internal event Action<Member, bool, bool> MailContractRequested;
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
                group.Show(true, date, notice.Title, notice.MemberName, player: InjurySender(notice));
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

        private LegacyOpeningTrainingSidebar letterMember;

        private void CloseLetterMember()
        {
            CloseAnalysisPlayer();
            if (letterMember == null) return;
            letterMember.ClosePool();
            letterMember.Show(league, currentDate, null);
        }

        private (Member Player, Action Open, bool Owned) LetterPlayer(int id, LegacyOpeningLeague.PlayerFixture fixture = null)
        {
            var (team, player) = league.CurrentMatchParticipant(fixture, id, currentDate);
            if (player != null)
            {
                if (team != league.PlayerTeam)
                    return (player, () => MatchParticipantRequested?.Invoke(player), false);
                return (player, () =>
                {
                    // Accepting a prize or editing a player can replace the instance while the letter stays open.
                    var current = league.AllPlayerMembers.FirstOrDefault(item => item.Id == id);
                    if (current != null) ShowLetterMember(current);
                }, true);
            }
            var retired = league.RetirementHistory.FirstOrDefault(item => item.Member.Id == id && item.Day <= currentDate.Date);
            if (retired != null)
                return (retired.Member, () => RetiredProfileRequested?.Invoke(retired), false);
            var released = league.ReleasedFreeAgents(currentDate).Where(item => item.Member.Id == id)
                .OrderByDescending(item => item.Day).FirstOrDefault();
            if (released != null)
                return (released.Member, () => MatchParticipantRequested?.Invoke(released.Member), false);
            return default;
        }

        private void ShowLetterMember(Member member)
        {
            letterMember ??= CreateMailSidebar("Letter", () =>
            {
                if (showingSocial?.Activity != null || showingSocial?.Champion != null || showingSocial?.ResearchId != null)
                    SocialNoticeChanged?.Invoke();
                else if (showingTraining != null) TrainingReportChanged?.Invoke();
                else if (shownMatchMail != null) MatchMailChanged?.Invoke();
            });
            letterMember.Show(league, currentDate, member);
        }

        private LegacyOpeningTrainingSidebar CreateMailSidebar(string context, Action edited)
        {
            // The mailbox root sits over the folder list. Align the side panel to the club canvas.
            var root = (RectTransform)transform;
            return new LegacyOpeningTrainingSidebar(root,
                (player, listing, terminate) => MailContractRequested?.Invoke(player, listing, terminate),
                id => MailMoodRequested?.Invoke(id), edited, context, -root.anchoredPosition);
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
            {
                injuryPanel.gameObject.SetActive(false);
                injuryPortrait.gameObject.SetActive(false);
                injurySidebar.Show(league, currentDate, null);
            }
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

        private Member InjurySender(Notice notice) => notice == null ? null :
            league.AllPlayerMembers.FirstOrDefault(player => player.Id == notice.MemberId);

        private void RefreshInjuryPanel()
        {
            var member = InjurySender(showingInjury);
            injuryBody.text = showingInjury.Body;
            viewInjury.GetComponentInChildren<Text>(true).text = Localize("查看状态", "View condition");
            acknowledgeInjury.GetComponentInChildren<Text>(true).text = Localize("确认", "Confirm");
            trainFromInjury.GetComponentInChildren<Text>(true).text = Localize("调整训练", "Change training");
            acknowledgeInjury.gameObject.SetActive(!showingInjury.IsAcknowledged);
            trainFromInjury.gameObject.SetActive(member != null && InjuryTrainingRequested != null);
            injuryPortrait.gameObject.SetActive(member != null);
            injuryGroups[showingInjury.Id].SetReadState(showingInjury.IsRead, selected: true);
            injuryPanel.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(injuryScroll.content);
            injuryScroll.StopMovement();
            injuryScroll.verticalNormalizedPosition = 1f;
            injurySidebar.Show(league, currentDate, member);
            RefreshUnreadCount();
        }

        private void AcknowledgeInjury()
        {
            if (!league.Injuries.TryAcknowledge(showingInjury))
                return;
            acknowledgeInjury.gameObject.SetActive(false);
            RefreshUnreadCount();
            InjuryNoticeChanged?.Invoke();
        }

        private void ChangeInjuryTraining()
        {
            var member = InjurySender(showingInjury);
            if (member == null || InjuryTrainingRequested == null)
                return;
            AcknowledgeInjury();
            InjuryTrainingRequested(member.Id);
        }

        private void CreateInjuryPanel()
        {
            injuryPanel = CreateMailPaper("Player Health Mail Panel");
            injuryScroll = CreatePlayerLetter(injuryPanel, out injuryBody);
            injuryBody.name = "Player Health Mail Body";

            var footer = LoadSponsorPart("SponsorMailControls", injuryPanel);
            footer.anchorMin = Vector2.zero;
            footer.anchorMax = Vector2.right;
            footer.sizeDelta = new Vector2(0, 50);
            footer.anchoredPosition = new Vector2(0, -50.5f);
            trainFromInjury = footer.GetComponentInChildren<Button>(true);
            trainFromInjury.name = "Change Training From Mail";
            acknowledgeInjury = Instantiate(trainFromInjury, footer, false);
            acknowledgeInjury.name = "Acknowledge Player Health Mail";
            ((RectTransform)acknowledgeInjury.transform).anchoredPosition -= new Vector2(166, 0);
            viewInjury = Instantiate(trainFromInjury, footer, false);
            viewInjury.name = "View Health From Mail";
            ((RectTransform)viewInjury.transform).anchoredPosition -= new Vector2(332, 0);
            trainFromInjury.onClick.AddListener(ChangeInjuryTraining);
            acknowledgeInjury.onClick.AddListener(AcknowledgeInjury);
            viewInjury.onClick.AddListener(() => InjuryHealthRequested?.Invoke());

            injurySidebar = CreateMailSidebar("Injury", () =>
            {
                RefreshInjuryGroups();
                RefreshInjuryPanel();
                PresentMailHeader(injuryGroups[showingInjury.Id]);
                InjuryNoticeChanged?.Invoke();
            });
            var portrait = new GameObject("Open Injury Player", typeof(RectTransform), typeof(Image), typeof(Button));
            portrait.transform.SetParent(senderPortrait.transform, false);
            FitBody((RectTransform)portrait.transform);
            portrait.GetComponent<Image>().color = Color.clear;
            injuryPortrait = portrait.GetComponent<Button>();
            injuryPortrait.onClick.AddListener(() => injurySidebar.Show(league, currentDate, InjurySender(showingInjury)));
        }
    }
}
