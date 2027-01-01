using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private const int FacilityCategory = 9;

        // UIEmail._emailTypeColor in the original prefab, indexed by EmailCategory.
        private static readonly Color[] MailCategoryColors =
        {
            new(0.41568628f, 0.42352942f, 0.47843137f, 1f), new(0.5254902f, 0.50980395f, 0.34117648f, 1f),
            new(0.34117648f, 0.5254902f, 0.3500744f, 1f), new(0.34117648f, 0.5254902f, 0.5254902f, 1f),
            new(0.3780392f, 0.34117648f, 0.5254902f, 1f), new(0.5254902f, 0.34117648f, 0.4593915f, 1f),
            new(0.5254902f, 0.34117648f, 0.34880328f, 1f), new(0.1487852f, 0.007352948f, 1f, 1f),
            new(0.1119161f, 0.33088237f, 0.20049866f, 1f), new(0.58823526f, 0.22932823f, 0.034602072f, 1f)
        };

        private sealed class MailRow
        {
            internal readonly LegacyOpeningMailGroup Group;
            internal readonly DateTime Day;
            internal readonly int Category;
            internal readonly Func<bool> NeedsReply;

            internal MailRow(LegacyOpeningMailGroup group, DateTime day, int category, Func<bool> needsReply) =>
                (Group, Day, Category, NeedsReply) = (group, day, category, needsReply);
        }

        private readonly List<MailRow> mailRows = new();
        private RectTransform mailRecords, sharedMailFrame, sharedMailBody, nativeMailFrame, senderFrame;
        [SerializeField] private Text sharedSubject;
        private Image senderPortrait;
        private LegacyRosterFaceView senderFace;
        private Sprite welcomeSenderPortrait;

        internal const string DefaultSecretaryEnglish = "Club secretary · Huanyue";
        private string SecretaryName => league.Secretary.Name == LegacyOpeningLeague.DefaultSecretaryName ?
            LegacyTitleGameSettings.Localize("俱乐部秘书-幻月", DefaultSecretaryEnglish) : league.Secretary.Name;
        private Sprite SecretaryPortrait => LegacyRosterPortraits.ResolveStaff(league.Secretary.Portrait);

        private void InitializeMailShell()
        {
            mailRecords = new GameObject("Mail Row Sources", typeof(RectTransform)).GetComponent<RectTransform>();
            mailRecords.SetParent(list.content, false);
            mailRecords.gameObject.SetActive(false);

            LegacyOpeningMailGroup.FitLabel(sharedSubject, 18);
            LegacyOpeningMailGroup.FitLabel(sender, 16);
            senderFrame = (RectTransform)sender.transform.parent;
            senderPortrait = senderFrame.Find("iconOther").GetComponent<Image>();
            welcomeSenderPortrait = senderPortrait.sprite;
            nativeMailFrame = (RectTransform)senderFrame.parent;
            close.name = "Close Mailbox";
            var original = (RectTransform)message.transform;
            sharedMailFrame = CopyFrame(original, original.parent, "Shared Email Content");
            // EmailContentShow also has a disabled, opaque mask. Copy the visible sibling
            // background, independent of the sender and body offsets on EmailContentShow.
            var background = (RectTransform)original.Find("Bg");
            var originalPaper = background.GetComponent<Image>();
            var paper = CopyFrame(background, sharedMailFrame, "Email Content Backdrop").gameObject.AddComponent<Image>();
            paper.sprite = originalPaper.sprite;
            paper.color = originalPaper.color;
            paper.type = originalPaper.type;
            paper.raycastTarget = false;
            var surface = CopyFrame(nativeMailFrame, sharedMailFrame, "Email Content Surface");
            sharedMailBody = CopyFrame((RectTransform)messageScroll.transform, surface, "Email Content Body");
            sharedMailFrame.gameObject.SetActive(false);
        }

        private static RectTransform CopyFrame(RectTransform source, Transform parent, string name)
        {
            var frame = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            frame.SetParent(parent, false);
            frame.anchorMin = source.anchorMin;
            frame.anchorMax = source.anchorMax;
            frame.pivot = source.pivot;
            frame.sizeDelta = source.sizeDelta;
            frame.anchoredPosition = source.anchoredPosition;
            return frame;
        }

        private RectTransform CreateMailPaper(string name)
        {
            var paper = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            paper.SetParent(sharedMailBody, false);
            FitBody(paper);
            return paper;
        }

        private static void FitBody(RectTransform paper)
        {
            paper.anchorMin = Vector2.zero;
            paper.anchorMax = Vector2.one;
            paper.offsetMin = paper.offsetMax = Vector2.zero;
        }

        private void ResetMailShell()
        {
            senderFrame.SetParent(nativeMailFrame, false);
            HideMailShell();
            foreach (var group in groups)
                group.SetExpanded(true);
        }

        private void HideMailShell()
        {
            sharedMailFrame.gameObject.SetActive(false);
            close.transform.SetParent(message.activeSelf ? message.transform : transform, false);
        }

        private void UseCommonBody(RectTransform panel)
        {
            if (panel == null || panel.parent == sharedMailBody)
                return;
            panel.SetParent(sharedMailBody, false);
            FitBody(panel);
            if (panel.TryGetComponent<Image>(out var background))
                background.enabled = false;
        }

        private void ShowSenderPortrait(LegacyOpeningMailGroup source)
        {
            senderPortrait.sprite = source.SenderPortrait ?? welcomeSenderPortrait;
            senderPortrait.enabled = requestBadge == null && source.SenderFigure == null;
            if (senderFace != null)
                senderFace.gameObject.SetActive(source.SenderFigure != null);
            if (source.SenderFigure == null)
                return;

            if (senderFace == null)
            {
                var root = new GameObject("Mail Sender Face", typeof(RectTransform)).GetComponent<RectTransform>();
                root.SetParent(senderPortrait.transform, false);
                FitBody(root);
                foreach (string layer in new[] { "head", "hair", "glass", "bread" })
                {
                    var image = new GameObject(layer, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    image.transform.SetParent(root, false);
                    FitBody(image.rectTransform);
                    image.raycastTarget = false;
                }
                senderFace = LegacyRosterFaceView.Bind(root);
            }
            senderFace.Show(source.SenderFigure);
        }

        private void PresentMailHeader(LegacyOpeningMailGroup source)
        {
            if (!mailRows.Any(entry => entry.Group == source))
                return;
            bool welcome = welcomeGroup >= 0 && source == groups[welcomeGroup];
            senderFrame.SetParent(welcome ? nativeMailFrame : sharedMailBody.parent, false);
            sharedSubject.text = source.Subject;
            sender.text = addressLabel + LegacyTitleGameSettings.Localize("：", ": ") + source.From;
            ShowSenderPortrait(source);
            sharedMailFrame.gameObject.SetActive(!welcome);
            // The source X is part of the welcome paper. Keep it on the visible letter after changing rows.
            close.transform.SetParent(welcome ? message.transform : sharedMailFrame, false);
            close.transform.SetAsLastSibling();
            if (selectedRetirement != source)
                HideRetirementMail();
            if (shownStaffRecruitment == null || staffRecruitmentGroups[shownStaffRecruitment] != source)
                HideStaffRecruitmentPaper();
            if (shownStaffContract == null || staffContractGroups[shownStaffContract] != source)
                HideStaffContractNotice();
            if (shownMemberEvent == null || memberEventGroups[shownMemberEvent.Id] != source)
                HideMemberEvent();
            var shownResults = shownLeagueResult?.Id ?? shownSeasonResult?.Id ?? shownTeamSeasonResult?.Id;
            if (!shownResults.HasValue || leagueResultGroups[shownResults.Value] != source)
                HideLeagueResultMail();
            if (shownFinanceRisk == null || financeRiskGroups[shownFinanceRisk] != source)
                HideFinanceRisk();
            if (showingMaintenance == null || maintenanceGroups[showingMaintenance] != source)
                HideFacilityMaintenance();
            if (shownCupNotice == null || cupNoticeGroups[shownCupNotice] != source)
                HideCupNotice();
            UseCommonBody(payrollLetter);
            UseCommonBody(registrationPanel);
            UseCommonBody(cupRewardPanel);
            UseCommonBody(winterTransferPanel);
            UseCommonBody(sponsorPanel);
            UseCommonBody(trainingPanel);
            UseCommonBody(injuryPanel);
            UseCommonBody(socialPanel);
            LayoutGroups(true);
            RevealMailRow(source);
        }

        private void RevealMailRow(LegacyOpeningMailGroup source)
        {
            float viewportHeight = list.viewport.rect.height;
            float scrollHeight = list.content.rect.height - viewportHeight;
            if (scrollHeight <= 0f)
                return;
            var row = source.Row;
            float top = -((RectTransform)row.parent).anchoredPosition.y - row.anchoredPosition.y - (1f - row.pivot.y) * row.rect.height;
            float current = list.content.anchoredPosition.y;
            float desired = Mathf.Clamp(current, top + row.rect.height - viewportHeight, top);
            if (!Mathf.Approximately(current, desired))
                list.verticalNormalizedPosition = 1f - Mathf.Clamp01(desired / scrollHeight);
        }

        private void CollectMailRows(LegacyOpeningWinterTransfer transfer)
        {
            mailRows.Clear();
            foreach (var group in groups)
                group.ClearRows();
            void Add(LegacyOpeningMailGroup group, DateTime day, int type, Func<bool> reply = null)
            {
                if (group != null && group.HasMail && day.Date <= currentDate.Date)
                    mailRows.Add(new MailRow(group, day, type, reply ?? NeverPending));
            }

            if (welcomeGroup >= 0)
                Add(groups[welcomeGroup], league.WelcomeMail.Date, 0);
            if (transfer != null)
                Add(winterTransferGroup, transfer.OpensOn, TransferCategory, () => !transfer.Acknowledged);
            foreach (var notice in league.FinanceLedger.RiskNotices(currentDate))
                if (financeRiskGroups.TryGetValue(notice, out var riskGroup))
                    Add(riskGroup, notice.Day, FinanceCategory, () => notice.Pending);
            foreach (var (statement, group) in maintenanceGroups)
                if (group.gameObject.activeSelf)
                    Add(group, statement.Day, FinanceCategory, () => !statement.IsPaid);
            foreach (var (result, group) in publicityGroups)
                if (group.gameObject.activeSelf)
                    Add(group, result.MailDay, PublicityCategory, () => !result.Data.confirmed);
            foreach (var (receipt, group) in endorsementGroups)
                if (group.gameObject.activeSelf)
                    Add(group, receipt.Day, EndorsementCategory, () => receipt.Pending);
            foreach (var (statement, group) in payrollGroups)
                Add(group, statement.Day, FinanceCategory, () => !statement.IsPaid);
            foreach (var (award, group) in cupRewardGroups)
                Add(group, award.Day, CupCompetitionCategory, () => !award.IsClaimed);
            foreach (var (letter, group) in cupNoticeGroups)
                Add(group, letter.Day, CupCompetitionCategory, () => letter.Pending);
            foreach (var (mail, group) in registrationGroups)
                Add(group, mail.Day, CupCompetitionCategory, () => !mail.IsConfirmed);
            foreach (var report in visibleLeagueResults)
                Add(leagueResultGroups[report.Id], report.Day, CupCompetitionCategory);
            foreach (var result in visibleSeasonResults)
                Add(leagueResultGroups[result.Id], result.Day, CupCompetitionCategory);
            foreach (var result in visibleTeamSeasonResults)
                Add(leagueResultGroups[result.Id], result.Day, TeamCategory, () => result.Pending);
            foreach (var notice in league.LeagueSponsorNotices(currentDate))
            {
                if (sponsorGroups.TryGetValue(notice.Key, out var group))
                    Add(group, notice.Day, SponsorCategory,
                        () => FindSponsorNotice(notice.Key) is { Pending: true });
            }
            foreach (var report in league.Training.Visible(currentDate))
            {
                if (trainingGroups.TryGetValue(report.Day, out var group))
                    Add(group, report.Day, TeamCategory, () => !report.IsAcknowledged);
            }
            foreach (var notice in league.Injuries.Visible(currentDate))
            {
                if (injuryGroups.TryGetValue(notice.Id, out var group))
                    Add(group, notice.Day, PlayerCategory, () => !notice.IsAcknowledged);
            }
            foreach (var item in visibleSocial)
                Add(socialGroups[item.Key], item.Day, item.Category, item.Pending);
            foreach (var notice in league.MemberEvents.Visible(currentDate))
            {
                if (memberEventGroups.TryGetValue(notice.Id, out var group))
                    Add(group, notice.Day, TeamCategory, () => notice.Pending);
            }

            foreach (var notice in league.RetiredPlayers)
            {
                if (retirementGroups.TryGetValue((notice.Member.Id, notice.Day), out var group) && group.gameObject.activeSelf)
                    Add(group, notice.Day, TeamCategory, () => !notice.Read);
            }
            foreach (var notice in league.ArrivalLettersOn(currentDate))
                if (arrivalGroups.TryGetValue(notice, out var joining))
                    Add(joining, notice.Day, TransferCategory);
            foreach (var notice in league.ContractDepartures)
            {
                if (contractDepartureGroups.TryGetValue((notice.Member.Id, notice.Day), out var group) && group.gameObject.activeSelf)
                    Add(group, notice.Day, TransferCategory, () => !notice.Read);
            }
            foreach (var notice in league.ContractReminders)
            {
                if (contractReminderGroups.TryGetValue((notice.memberId, notice.dayTicks), out var group) && group.gameObject.activeSelf)
                    Add(group, notice.Day, ReminderCategory(notice), () => !notice.confirmed);
            }
            foreach (var batch in league.OutgoingSaleReceipts)
            {
                if (outgoingSaleGroups.TryGetValue(batch.Key, out var group) && group.gameObject.activeSelf)
                    Add(group, new DateTime(batch.Key), TransferCategory, () => batch.First().paidTicks == 0);
            }
            foreach (var report in league.RetirementReports)
            {
                if (retirementGroups.TryGetValue((0, report.Day), out var group) && group.gameObject.activeSelf)
                    Add(group, report.Day, TeamCategory);
            }
            foreach (var notice in league.MatchMail.Visible(currentDate))
            {
                if (matchMailGroups.TryGetValue(notice.Key, out var group))
                    Add(group, notice.Day, CupCompetitionCategory, () => notice.Pending);
            }

            foreach (var (campaign, group) in staffRecruitmentGroups)
                if (group.gameObject.activeSelf)
                    Add(group, league.StaffRecruitment.EndsOn(campaign), TransferCategory, () => !campaign.finished);
            foreach (var (notice, group) in staffContractGroups)
                if (group.gameObject.activeSelf)
                    Add(group, notice.Day, TransferCategory);

            // The source mailbox inserts new mail at the front; category-specific journals retain their actual dates.
            var sorted = mailRows.OrderByDescending(entry => entry.Day).ToArray();
            mailRows.Clear();
            mailRows.AddRange(sorted);
            foreach (var entry in mailRows)
            {
                var dateGroup = groups[GroupFor(entry.Day, currentDate)];
                string label = entry.Category == 0 ? "" : category.options[entry.Category].text;
                dateGroup.AttachRow(entry.Group, MailCategoryColors[entry.Category], label, entry.NeedsReply(), PresentMailHeader);
                if (!groups.Contains(entry.Group))
                    entry.Group.transform.SetParent(mailRecords, false);
            }
        }

        private static bool NeverPending() => false;

        private static int GroupFor(DateTime day, DateTime current)
        {
            // Keep Sunday in the week that started on Monday, including messages at midnight.
            DateTime monday = current.Date.AddDays(-(((int)current.DayOfWeek + 6) % 7));
            return day.Date >= monday ? 0 : day.Date >= monday.AddDays(-7) ? 1 : 2;
        }
    }
}
