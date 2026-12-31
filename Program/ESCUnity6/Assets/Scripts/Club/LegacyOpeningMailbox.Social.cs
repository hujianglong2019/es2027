using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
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
            internal readonly LegacyOpeningScouting.Seek ScoutReport;
            internal readonly ActivityResult Activity;
            internal LegacyOpeningCupChampion.Letter Champion;
            internal LegacyOpeningStaffRecruitment.Unlock StaffUnlock;
            internal LegacyOpeningConstruction.Project Construction;
            internal int Category => Key.Type switch
            {
                Email.PlayerResearch or Email.PlayerFpsMapResearch or Email.PlayerExtraPotential => PlayerCategory,
                Email.PlayerMarket => TransferCategory,
                Email.ClubFacilityRomeLevelUp => FacilityCategory,
                _ => TeamCategory
            };

            internal SocialMail(Email type, int id, DateTime day, string title, string sender, string body,
                Func<bool> isRead, Func<bool> pending, Action markRead, Func<bool> acknowledge, int? offerId = null,
                string acknowledgeLabel = null, int? researchId = null, LegacyOpeningScouting.Seek scoutReport = null,
                ActivityResult activity = null) =>
                (Key, Day, Title, Sender, Body, IsRead, Pending, MarkRead, Acknowledge, OfferId, AcknowledgeLabel, ResearchId, ScoutReport, Activity) =
                ((type, id), day, title, sender, body, isRead, pending, markRead, acknowledge, offerId, acknowledgeLabel ?? Localize("确认", "Confirm"), researchId, scoutReport, activity);
        }

        private readonly Dictionary<(Email, int), LegacyOpeningMailGroup> socialGroups = new();
        private SocialMail[] visibleSocial = Array.Empty<SocialMail>();
        private SocialMail showingSocial;
        private RectTransform socialPanel;
        private Text socialTitle, socialBody, socialAcknowledgeLabel;
        private Button socialAcknowledge;
        internal event Action SocialNoticeChanged;
        internal event Action<int> SocialOfferRequested, SocialResearchRequested;
        internal event Action<LegacyOpeningScouting.Seek> ScoutReportRequested;

        private IEnumerable<SocialMail> SocialMailOnDate()
        {
            foreach (var letter in league.ChampionAwards.Visible(currentDate))
                yield return new SocialMail(Email.PlayerExtraPotential, letter.Key, letter.Day,
                    LegacyOpeningCupDefinition.DisplayName(letter.CupName) +
                    Localize(" · 选择夺冠奖励", " · Player award"), SecretaryName, "",
                    () => letter.Data.read, () => letter.Pending, () => letter.Data.read = true, null)
                    { Champion = letter };
            foreach (var report in league.Scouting.VisibleSeeks(currentDate))
            {
                yield return new SocialMail(Email.PlayerMarket, report.id, report.End,
                    Localize("选手搜寻结束", "Player search complete"), league.Scouting.ScoutName(report),
                    "",
                    () => report.read, () => report.Pending, () =>
                    {
                        report.read = true;
                        if (league.Settings.IsEmailAutoConfirmed(Email.PlayerMarket))
                            league.Scouting.TryConfirmSeek(report);
                    }, () => league.Scouting.TryConfirmSeek(report), scoutReport: report);
            }

            foreach (var project in league.Construction.ReportsOn(currentDate))
            {
                const Email type = Email.ClubFacilityRomeLevelUp;
                yield return new SocialMail(type, (project.CompletionDay - league.OpeningDate).Days, project.CompletionDay,
                    FacilitySubject(project) + " · " + LegacyOpeningFacilityCatalog.DisplayName(project.Quote.RoomId),
                    SecretaryName, "", () => project.ReportRead, () => project.ReportPending,
                    () => project.ReadReport(league.Settings.IsEmailAutoConfirmed(type)), project.ConfirmReport)
                    { Construction = project };
            }

            foreach (var unlock in league.StaffRecruitment.VisibleUnlocks(currentDate))
            {
                yield return new SocialMail(unlock.Type, unlock.MailId, unlock.Day, unlock.Subject, SecretaryName,
                    league.StaffRecruitment.UnlockBody(unlock), () => unlock.read, () => unlock.Pending,
                    () =>
                    {
                        unlock.read = true;
                        if (league.Settings.IsEmailAutoConfirmed(unlock.Type))
                            unlock.Confirm();
                    }, unlock.Confirm) { StaffUnlock = unlock };
            }

            foreach (var project in league.MobaResearch.Visible(currentDate))
            {
                string status = project.Status switch
                {
                    LegacyOpeningMobaResearch.State.Ready => Localize("待学习", "Ready to learn"),
                    LegacyOpeningMobaResearch.State.Learned => Localize("已学习", "Learned"),
                    _ => Localize("已放弃", "Discarded")
                };
                yield return new SocialMail(Email.PlayerResearch, project.Id, project.DueOn, Localize("选手技巧研发完成", "Skill research complete"),
                    project.CoachName, Localize($"{project.MemberName}完成了 {project.Skill.Stars} 星技巧研发。",
                        $"{project.MemberName} completed tier {project.Skill.Stars} skill research.") + "\n" + status,
                    () => project.IsRead, () => project.Status == LegacyOpeningMobaResearch.State.Ready &&
                        league.MobaResearch.HasPending, () => league.MobaResearch.MarkRead(project.Id),
                    acknowledge: null, researchId: project.Id);
            }

            if (league.GameType == LegacyOpeningConfig.Game.FPS)
                foreach (var project in league.FpsResearch.Visible(currentDate))
                {
                    string subject = project.IsSkill ? Localize("FPS 技巧研发完成", "FPS skill research complete") :
                        Localize("地图理解研发完成", "Map research complete");
                    string item = project.IsSkill ? LegacyOpeningFpsResearch.SkillName(project.skillId) : Localize("地图理解", "map knowledge");
                    string map = LegacyOpeningFpsResearch.MapName(project.mapId);
                    string result = Localize($"{project.memberName}完成了 {map} 的 {project.level} 星{item}研发。",
                        $"{project.memberName} completed research on {map} · Tier {project.level} {item}.");
                    string blocker = league.FpsResearch.ClaimBlocker(project);
                    if (project.state == LegacyOpeningFpsResearch.State.Ready && blocker.Length != 0)
                        result += "\n" + blocker;
                    yield return new SocialMail(Email.PlayerFpsMapResearch, project.id, project.DueOn, subject,
                        project.IsSkill && !string.IsNullOrWhiteSpace(project.coachName) ? project.coachName : project.memberName, result, () => project.read,
                        () => project.state == LegacyOpeningFpsResearch.State.Ready,
                        () => project.read = true, blocker.Length == 0 ? () => league.FpsResearch.TryClaim(project.id) : null,
                        acknowledgeLabel: Localize("领取", "Claim"), researchId: project.id);
                }

            foreach (var result in league.TeamRelations.Visible(currentDate))
            {
                string activity = LegacyOpeningCoachView.TeamActivityLabel(result.Activity.NameKey);
                yield return new SocialMail(result.EmailType, result.Id, result.Day,
                    $"{activity} · {(result.Success ? Localize("活动成功", "Successful") : Localize("活动未达预期", "Below expectations"))}", SecretaryName, DescribeActivity(result),
                    () => result.IsRead, () => !result.IsAcknowledged, () => league.TeamRelations.MarkRead(result),
                    () => league.TeamRelations.TryAcknowledge(result), activity: result);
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
                    string title = training ? Localize("俱乐部集训邀请", "Joint training invitation") : Localize("俱乐部商谈请求", "Club trade request");
                    string details = training ? $"\n{LegacyOpeningCommunicationView.TrainingFocus(offer)}" : "";
                    yield return new SocialMail(type, offer.Id, offer.OfferedOn, title, offer.ClubName,
                        Localize($"{LegacyOpeningCommunicationView.StatusLabel(offer.Status)} · 有效至 {offer.ExpiresOn:yyyy-MM-dd}{details}", $"{LegacyOpeningCommunicationView.StatusLabel(offer.Status)} · Expires {offer.ExpiresOn:yyyy-MM-dd}{details}"),
                        () => offer.IsRead, () => offer.Status == OfferStatus.Waiting && !offer.IsDeferred &&
                            !league.Settings.IsEmailAutoConfirmed(type), () => league.Communication.MarkRead(offer.Id),
                        () => league.Communication.TryDefer(offer.Id), offer.Id, Localize("稍后处理", "Decide later"));
                }
                if (league.Communication.IsCompletionMailVisible(offer) &&
                    (!offer.IsCompletionAcknowledged || offer.CompletesOn >= currentDate.Date.AddDays(-30)))
                {
                    float experience = offer.Rewards.Where(item => item.Kind == ResourceKind.Experience).Sum(item => item.Amount);
                    float understanding = offer.Rewards.Where(item => item.Kind == ResourceKind.HeroUnderstanding).Sum(item => item.Amount);
                    yield return new SocialMail(Email.QuickTrainingEnd, offer.Id, offer.CompletesOn, Localize("集训成果", "Joint training results"), SecretaryName,
                        LegacyOpeningCommunicationView.TrainingFocus(offer) +
                        Localize($"\n参加选手 {offer.MemberIds.Count} 人 · 合计 {experience:0.##} 经验 · {understanding:0.##} 英雄理解", $"\nPlayers: {offer.MemberIds.Count} · Total: {experience:0.##} XP · {understanding:0.##} hero knowledge"),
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
            string summary = string.Join(Localize("、", ", "), result.MemberNames);
            if (result.RelationChanges.Count != 0)
                summary += Localize($"\n\n关系变化\n共 {result.RelationChanges.Count} 组 · 关系距离变化 {result.RelationDelta:+0.##;-0.##;0}",
                    $"\n\nRelationships\nPairs: {result.RelationChanges.Count} · Distance change {result.RelationDelta:+0.##;-0.##;0}");
            if (result.MoraleChanges.Count != 0)
                summary += Localize("\n\n士气变化\n", "\n\nMorale changes\n") + string.Join("\n", result.MoraleChanges.Select(change =>
                    FormattableString.Invariant($"{names[change.MemberId]}  {change.Amount:+0.##;-0.##;0}")));
            if (result.Activity.Type == LegacyOpeningCoachOptions.ActivityType.Emotion)
                summary += "\n\n" + MediationOutcome(result);
            return summary;
        }

        private SocialMail RefreshSocialGroups()
        {
            foreach (var group in socialGroups.Values)
                group.gameObject.SetActive(false);
            visibleSocial = category.value is 0 or TeamCategory or PlayerCategory or TransferCategory or FacilityCategory ? SocialMailOnDate()
                .Where(item => category.value == 0 || category.value == item.Category)
                .OrderByDescending(item => item.Day).ThenBy(item => item.Key.Type).ThenByDescending(item => item.Key.Id)
                .ToArray() : Array.Empty<SocialMail>();
            foreach (var item in visibleSocial)
            {
                var key = item.Key;
                if (!socialGroups.TryGetValue(key, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = item.Construction != null ? "Facility Mail " + item.Key.Id :
                        item.StaffUnlock != null ? "Staff Unlock " + item.Key.Type + " " + item.Key.Id :
                        item.Champion == null ? "Club Social Mail" : "Champion Player Mail " + item.Champion.Data.cupId;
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
                LegacyOpeningLeague.LeagueMember player = null;
                var portrait = item.ScoutReport is { } report
                    ? LegacyRosterPortraits.ResolveStaff(league.Scouting.ScoutFor(report).Portrait)
                    : item.ResearchId.HasValue ? ResearchSender(item, out player)
                    : !item.OfferId.HasValue || item.Key.Type == Email.QuickTrainingEnd ? SecretaryPortrait : null;
                group.Show(true, date, item.Title, item.Sender, portrait, player);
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
            if (showingSocial?.ResearchId != null) CloseLetterMember();
            showingSocial = null;
            HideCommunicationLetter();
            HideActivityLetter();
            HideChampionLetter();
            HideStaffUnlock();
            HideConstructionLetter();
            HideScoutLetter();
            if (researchPaper != null)
                researchPaper.gameObject.SetActive(false);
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
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(league.WelcomeMail.IsRead, selected: false);
            showingSocial = item;
            bool changed = !item.IsRead();
            bool wasPending = item.Pending();
            item.MarkRead();
            changed |= wasPending != item.Pending();
            if (item.ScoutReport == null) HideScoutLetter();
            if (!item.OfferId.HasValue) HideCommunicationLetter();
            HideActivityLetter();
            HideChampionLetter();
            HideStaffUnlock();
            HideConstructionLetter();
            if (item.Construction is { } project)
            {
                if (researchPaper != null) researchPaper.gameObject.SetActive(false);
                if (socialPanel != null) socialPanel.gameObject.SetActive(false);
                ShowConstructionLetter(project);
            }
            else if (item.StaffUnlock is { } unlock)
            {
                if (researchPaper != null) researchPaper.gameObject.SetActive(false);
                if (socialPanel != null) socialPanel.gameObject.SetActive(false);
                ShowStaffUnlock(unlock);
            }
            else if (item.Champion is { } champion)
            {
                if (researchPaper != null) researchPaper.gameObject.SetActive(false);
                if (socialPanel != null) socialPanel.gameObject.SetActive(false);
                ShowChampionLetter(champion);
            }
            else if (item.Activity is { } activity)
            {
                if (researchPaper != null) researchPaper.gameObject.SetActive(false);
                if (socialPanel != null) socialPanel.gameObject.SetActive(false);
                ShowActivityLetter(activity);
            }
            else if (item.OfferId is int offerId)
            {
                if (researchPaper != null) researchPaper.gameObject.SetActive(false);
                if (socialPanel != null) socialPanel.gameObject.SetActive(false);
                var offer = league.Communication.Offers.Single(o => o.Id == offerId);
                ShowCommunicationLetter(offer, item.Key.Type == Email.QuickTrainingEnd);
            }
            else if (item.ScoutReport is { } report)
            {
                if (researchPaper != null) researchPaper.gameObject.SetActive(false);
                if (socialPanel != null) socialPanel.gameObject.SetActive(false);
                ShowScoutLetter(report);
            }
            else if (item.ResearchId.HasValue)
            {
                if (socialPanel != null)
                    socialPanel.gameObject.SetActive(false);
                ShowResearchLetter();
            }
            else
            {
                if (researchPaper != null)
                    researchPaper.gameObject.SetActive(false);
                if (socialPanel == null)
                    CreateSocialPanel();
                UpdateSocialPanel();
            }
            if (changed)
                SocialNoticeChanged?.Invoke();
        }

        internal void RefreshScoutReport()
        {
            if (showingSocial?.ScoutReport is { } report)
                ShowScoutLetter(report);
        }

        private string ScoutReportBody(LegacyOpeningScouting.Seek report)
        {
            // Reading a message must not advance the public market or consume an AI market day.
            var found = league.Scouting.SeekResults(report);
            int signed = found.Count(league.Recruitment.WasSigned);
            var active = found.Where(candidate => league.Recruitment.CanListScoutCandidate(candidate, currentDate)).ToArray();
            int expired = found.Count - signed - active.Length;
            int exhausted = active.Count(candidate => league.Recruitment.OffersLeft(candidate, currentDate) == 0);
            int open = active.Length - exhausted;
            string summary = Localize($"搜寻完成于 {FormatDate(report.End)}\n可报价 {open} · 已签约 {signed} · 已过期 {expired}",
                $"Search completed on {FormatDate(report.End)}\nOpen to offers: {open} · Signed: {signed} · Expired: {expired}");
            if (exhausted > 0)
                summary += Localize($" · 机会用完 {exhausted}", $" · No offers left: {exhausted}");
            return summary;
        }

        private void UpdateSocialPanel()
        {
            socialTitle.text = showingSocial.Title;
            socialBody.text = showingSocial.Body;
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
