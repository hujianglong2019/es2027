using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using ActivityResult = ESportsClub.Club.LegacyOpeningTeamRelations.Result;
using OfferKind = ESportsClub.Club.LegacyOpeningCommunication.OfferKind;
using OfferStatus = ESportsClub.Club.LegacyOpeningCommunication.OfferStatus;
using ResourceKind = ESportsClub.Club.LegacyOpeningCommunication.ResourceKind;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private sealed class SocialMail
        {
            internal readonly (Email Type, int Id) Key;
            internal readonly DateTime Day;
            internal readonly string Title, Sender, Body, AcknowledgeLabel;
            internal readonly Func<bool> IsRead, Pending;
            internal readonly Action MarkRead;
            internal readonly Func<bool> Acknowledge;
            internal readonly int? OfferId, ResearchId;
            internal int Category => Key.Type switch { Email.PlayerResearch => PlayerCategory, Email.PlayerMarket => TransferCategory, _ => TeamCategory };

            internal SocialMail(Email type, int id, DateTime day, string title, string sender, string body,
                Func<bool> isRead, Func<bool> pending, Action markRead, Func<bool> acknowledge, int? offerId = null,
                string acknowledgeLabel = "确认", int? researchId = null) =>
                (Key, Day, Title, Sender, Body, IsRead, Pending, MarkRead, Acknowledge, OfferId, AcknowledgeLabel, ResearchId) =
                ((type, id), day, title, sender, body, isRead, pending, markRead, acknowledge, offerId, acknowledgeLabel, researchId);
        }

        private readonly Dictionary<(Email, int), LegacyOpeningMailGroup> socialGroups = new();
        private SocialMail[] visibleSocial = Array.Empty<SocialMail>();
        private SocialMail showingSocial;
        private RectTransform socialPanel;
        private Text socialTitle, socialBody, socialAcknowledgeLabel;
        private Button socialViewOffer, socialAcknowledge;
        internal event Action SocialNoticeChanged;
        internal event Action<int> SocialOfferRequested, SocialResearchRequested;

        private IEnumerable<SocialMail> SocialMailOnDate()
        {
            foreach (var report in league.Scouting.VisibleSeeks(currentDate))
            {
                var names = league.Scouting.SeekResults(report).Select(candidate => candidate.Player.PlayerIdentity.Nickname);
                yield return new SocialMail(Email.PlayerMarket, report.id, report.End,
                    "球探搜寻完成", league.Scouting.ScoutName(report), "自由市场已加入以下候选人\n" + string.Join("、", names),
                    () => report.read, () => report.Pending, () =>
                    {
                        report.read = true;
                        if (league.Settings.IsEmailAutoConfirmed(Email.PlayerMarket))
                            league.Scouting.TryConfirmSeek(report);
                    }, () => league.Scouting.TryConfirmSeek(report));
            }

            foreach (var unlock in league.StaffRecruitment.VisibleUnlocks(currentDate))
            {
                string role = unlock.role == LegacyOpeningStaff.Role.Coach ? "教练" : "分析师";
                string subject = unlock.methodId == 0 ? $"{role}席位解锁" : $"{role}招募方式解锁";
                yield return new SocialMail(unlock.Type, unlock.MailId, unlock.Day, subject, SecretaryName,
                    league.StaffRecruitment.UnlockBody(unlock), () => unlock.read, () => unlock.Pending,
                    () =>
                    {
                        unlock.read = true;
                        if (league.Settings.IsEmailAutoConfirmed(unlock.Type))
                            unlock.Confirm();
                    }, unlock.Confirm);
            }

            foreach (var project in league.MobaResearch.Visible(currentDate))
            {
                string status = project.Status switch
                {
                    LegacyOpeningMobaResearch.State.Ready => "待学习",
                    LegacyOpeningMobaResearch.State.Learned => "已学习",
                    _ => "已放弃"
                };
                yield return new SocialMail(Email.PlayerResearch, project.Id, project.DueOn, "选手技巧研发完成",
                    project.CoachName, $"{project.MemberName}完成了 {project.Skill.Stars} 星技巧研发。\n{status}",
                    () => project.IsRead, () => project.Status == LegacyOpeningMobaResearch.State.Ready &&
                        league.MobaResearch.HasPending, () => league.MobaResearch.MarkRead(project.Id),
                    acknowledge: null, researchId: project.Id);
            }

            foreach (var result in league.TeamRelations.Visible(currentDate))
            {
                string activity = LegacyOpeningCoachView.TeamActivityLabel(result.Activity.NameKey);
                yield return new SocialMail(result.EmailType, result.Id, result.Day,
                    $"{activity} · {(result.Success ? "活动成功" : "活动未达预期")}", "秘书", DescribeActivity(result),
                    () => result.IsRead, () => !result.IsAcknowledged, () => league.TeamRelations.MarkRead(result),
                    () => league.TeamRelations.TryAcknowledge(result));
            }

            foreach (var offer in league.Communication.Offers)
            {
                if (offer.OfferedOn > currentDate.Date)
                    continue;
                if (league.Communication.IsMailVisible(offer) &&
                    (offer.Status == OfferStatus.Waiting || offer.OfferedOn >= currentDate.Date.AddDays(-30)))
                {
                    bool training = offer.Kind == OfferKind.Training;
                    Email type = training ? Email.Communication_Train : Email.Communication_Trade;
                    string title = training ? "俱乐部集训邀请" : "俱乐部商谈请求";
                    string details = training ? $"\n{LegacyOpeningCommunicationView.TrainingFocus(offer)}" : "";
                    yield return new SocialMail(type, offer.Id, offer.OfferedOn, title, offer.ClubName,
                        $"{LegacyOpeningCommunicationView.StatusLabel(offer.Status)} · 有效至 {offer.ExpiresOn:yyyy-MM-dd}{details}",
                        () => offer.IsRead, () => offer.Status == OfferStatus.Waiting && !offer.IsDeferred &&
                            !league.Settings.IsEmailAutoConfirmed(type), () => league.Communication.MarkRead(offer.Id),
                        () => league.Communication.TryDefer(offer.Id), offer.Id, "稍后处理");
                }
                if (league.Communication.IsCompletionMailVisible(offer) &&
                    (!offer.IsCompletionAcknowledged || offer.CompletesOn >= currentDate.Date.AddDays(-30)))
                {
                    float experience = offer.Rewards.Where(item => item.Kind == ResourceKind.Experience).Sum(item => item.Amount);
                    float understanding = offer.Rewards.Where(item => item.Kind == ResourceKind.HeroUnderstanding).Sum(item => item.Amount);
                    yield return new SocialMail(Email.QuickTrainingEnd, offer.Id, offer.CompletesOn, "俱乐部集训完成", offer.ClubName,
                        LegacyOpeningCommunicationView.TrainingFocus(offer) +
                        $"\n参加选手 {offer.MemberIds.Count} 人\n合计 {experience:0.##} 经验 · {understanding:0.##} 英雄理解",
                        () => offer.IsCompletionRead, () => !offer.IsCompletionAcknowledged &&
                            !league.Settings.IsEmailAutoConfirmed(Email.QuickTrainingEnd),
                        () => league.Communication.MarkCompletionRead(offer.Id),
                        () => league.Communication.TryAcknowledgeCompletion(offer.Id), offer.Id);
                }
            }
        }

        private static string DescribeActivity(ActivityResult result)
        {
            var names = result.MemberIds.Zip(result.MemberNames, (id, name) => (id, name))
                .ToDictionary(item => item.id, item => item.name);
            string summary = string.Join("、", result.MemberNames);
            if (result.RelationChanges.Count != 0)
                summary += FormattableString.Invariant($"\n\n关系变化\n共 {result.RelationChanges.Count} 组 · 关系距离变化 {result.RelationDelta:+0.##;-0.##;0}");
            if (result.MoraleChanges.Count != 0)
                summary += "\n\n士气变化\n" + string.Join("\n", result.MoraleChanges.Select(change =>
                    FormattableString.Invariant($"{names[change.MemberId]}  {change.Amount:+0.##;-0.##;0}")));
            return summary;
        }

        private SocialMail RefreshSocialGroups()
        {
            foreach (var group in socialGroups.Values)
                group.gameObject.SetActive(false);
            visibleSocial = category.value is 0 or TeamCategory or PlayerCategory or TransferCategory ? SocialMailOnDate()
                .Where(item => category.value == 0 || category.value == item.Category)
                .OrderByDescending(item => item.Day).ThenBy(item => item.Key.Type).ThenByDescending(item => item.Key.Id)
                .ToArray() : Array.Empty<SocialMail>();
            foreach (var item in visibleSocial)
            {
                var key = item.Key;
                if (!socialGroups.TryGetValue(key, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = "Club Social Mail";
                    var rect = (RectTransform)group.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                    group.Initialize(category.options[item.Category].text, () =>
                    {
                        var selected = visibleSocial.FirstOrDefault(mail => mail.Key == key);
                        if (selected != null)
                            OpenSocialMail(selected);
                    });
                    socialGroups.Add(key, group);
                }
                group.gameObject.SetActive(true);
                string date = item.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - item.Day).Days);
                group.Show(true, date, item.Title, item.Sender);
                group.SetReadState(item.IsRead(), selected: false);
            }
            return visibleSocial.FirstOrDefault(item => item.Pending()) ?? visibleSocial.FirstOrDefault();
        }

        private void LayoutSocialGroups(ref float y, float gap, bool immediate)
        {
            foreach (var item in visibleSocial)
            {
                var group = socialGroups[item.Key];
                ((RectTransform)group.transform).anchoredPosition = new Vector2(0, -y);
                y += group.StepLayout(immediate) + gap;
            }
        }

        private void HideSocialMail()
        {
            if (showingSocial != null)
                socialGroups[showingSocial.Key].SetReadState(showingSocial.IsRead(), selected: false);
            showingSocial = null;
            if (socialPanel != null)
                socialPanel.gameObject.SetActive(false);
        }

        private void OpenSocialMail(SocialMail item)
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
            showingSocial = item;
            bool changed = !item.IsRead();
            item.MarkRead();
            if (socialPanel == null)
                CreateSocialPanel();
            UpdateSocialPanel();
            if (changed)
                SocialNoticeChanged?.Invoke();
        }

        private void UpdateSocialPanel()
        {
            socialTitle.text = showingSocial.Title;
            socialBody.text = showingSocial.Body;
            socialViewOffer.name = showingSocial.ResearchId.HasValue ? "View MOBA Research From Mail" : "View Communication Offer From Mail";
            socialViewOffer.gameObject.SetActive(showingSocial.OfferId.HasValue || showingSocial.ResearchId.HasValue);
            socialViewOffer.GetComponentInChildren<Text>(true).text = showingSocial.ResearchId.HasValue ? "查看研发" : "查看外交";
            socialAcknowledgeLabel.text = showingSocial.AcknowledgeLabel;
            socialAcknowledge.gameObject.SetActive(showingSocial.Acknowledge != null && showingSocial.Pending());
            socialGroups[showingSocial.Key].SetReadState(showingSocial.IsRead(), selected: true);
            socialPanel.gameObject.SetActive(true);
            RefreshUnreadCount();
        }

        private void CreateSocialPanel()
        {
            var source = (RectTransform)message.transform;
            socialPanel = Rect("Club Social Mail Panel", source.parent, source.anchorMin, source.anchorMax);
            socialPanel.pivot = source.pivot;
            socialPanel.sizeDelta = source.sizeDelta;
            socialPanel.anchoredPosition = source.anchoredPosition;
            socialPanel.gameObject.AddComponent<Image>().color = new Color(0.10f, 0.16f, 0.24f);
            socialTitle = Label("Club Social Mail Title", socialPanel, sender.font, "", 26,
                new Vector2(0.06f, 0.84f), new Vector2(0.94f, 0.97f), TextAnchor.MiddleLeft);
            socialBody = Label("Club Social Mail Body", socialPanel, sender.font, "", 19,
                new Vector2(0.06f, 0.21f), new Vector2(0.94f, 0.81f), TextAnchor.UpperLeft);
            socialBody.resizeTextForBestFit = true;
            socialBody.resizeTextMinSize = 14;
            socialBody.resizeTextMaxSize = 19;
            socialViewOffer = AddButton("View Communication Offer From Mail", socialPanel, sender.font, "查看外交",
                new Vector2(0.40f, 0.055f), new Vector2(0.67f, 0.17f), () =>
                {
                    if (showingSocial?.ResearchId is int researchId)
                        SocialResearchRequested?.Invoke(researchId);
                    else if (showingSocial?.OfferId is int id)
                        SocialOfferRequested?.Invoke(id);
                });
            socialAcknowledge = AddButton("Acknowledge Social Mail", socialPanel, sender.font, "确认",
                new Vector2(0.70f, 0.055f), new Vector2(0.94f, 0.17f), () =>
                {
                    if (showingSocial?.Acknowledge?.Invoke() != true)
                        return;
                    UpdateSocialPanel();
                    SocialNoticeChanged?.Invoke();
                });
            socialAcknowledgeLabel = socialAcknowledge.GetComponentInChildren<Text>(true);
        }
    }
}
