using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private static string RetirementReportTitle => Localize("本赛季已经结束，以下选手已经正式宣布退役：",
            "The following players retired at the end of the season.");

        private static string RetirementMessage(string name) => Localize(
            $"本赛季的比赛已经结束，{name}已经决定结束他的职业生涯，他说会怀念在俱乐部里的时光，祝愿他今后的生活一帆风顺。",
            $"{name} has decided to retire now that the season is over. He says he will miss his time at the club. We wish him all the best.");
        private readonly Dictionary<(int MemberId, DateTime Day), LegacyOpeningMailGroup> retirementGroups = new();
        private readonly Dictionary<(int Member, DateTime Day), LegacyOpeningMailGroup> contractDepartureGroups = new();
        private LegacyOpeningMailGroup selectedRetirement;
        private RectTransform retirementPaper, retirementReportPaper;
        private LegacyOpeningRetirementMailTable retirementTable;
        private ScrollRect retirementScroll;
        private Text retirementText;

        internal event Action RetirementMailChanged;
        internal event Action<LegacyOpeningLeague.RetirementNotice> RetiredProfileRequested;

        private void RefreshRetirementGroups()
        {
            foreach (var group in retirementGroups.Values)
                group.gameObject.SetActive(false);
            if (category.value is not (0 or TeamCategory))
                return;

            foreach (var notice in league.RetiredPlayers.Where(item => item.Day <= currentDate.Date))
            {
                var key = (notice.Member.Id, notice.Day);
                ShowRetirementRow(key, Localize("队内选手退役", "Player retirement"), notice.Read, () =>
                {
                    string name = notice.Member.Draft.PlayerIdentity.Name;
                    OpenRetirementMail(retirementGroups[key], notice.Read,
                        RetirementMessage(name),
                        () => notice.Read = true);
                });
            }

            foreach (var report in league.RetirementReports.Where(item => item.Day <= currentDate.Date))
            {
                var key = (0, report.Day);
                ShowRetirementRow(key, RetirementReportTitle, report.Read, () =>
                {
                    PrepareRetirementMail(retirementGroups[key]);
                    if (retirementTable == null)
                    {
                        retirementReportPaper = CreateMailPaper("Retirement Report");
                        retirementTable = new LegacyOpeningRetirementMailTable(retirementReportPaper, league, sender.font,
                            RetirementReportTitle, member => RetiredProfileRequested?.Invoke(member));
                    }
                    retirementTable.SetDescription(RetirementReportTitle);
                    retirementTable.Show(report.Members);
                    bool wasRead = report.Read;
                    report.Read = true;
                    RefreshRetirementReadState(wasRead);
                });
            }
        }

        private void ShowRetirementRow((int MemberId, DateTime Day) key, string title, bool read, Action select)
        {
            if (!retirementGroups.TryGetValue(key, out var group))
            {
                group = Instantiate(groupTemplate, list.content, false);
                group.name = "Retirement Mail";
                var rect = (RectTransform)group.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                group.Initialize("队伍", select);
                retirementGroups.Add(key, group);
            }
            group.gameObject.SetActive(true);
            string date = key.Day == currentDate.Date ? todayLabel :
                string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - key.Day).Days);
            group.SetCategoryLabel(Localize("队伍", "Team"));
            group.Show(true, date, title, SecretaryName, SecretaryPortrait);
            group.SetReadState(read, selected: false);
        }

        private void RefreshContractDepartureGroups()
        {
            foreach (var existing in contractDepartureGroups.Values)
                existing.gameObject.SetActive(false);
            if (category.value is not (0 or TransferCategory))
                return;

            foreach (var notice in league.ContractDepartures.Where(item => !item.Record.terminated && item.Day <= currentDate.Date))
            {
                var key = (notice.Member.Id, notice.Day);
                if (!contractDepartureGroups.TryGetValue(key, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = "Contract Departure Mail";
                    var rect = (RectTransform)group.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                    var row = group;
                    group.Initialize("转会", () => OpenRetirementMail(row, notice.Read,
                        Localize("我的合同已经结束，成为自由选手。很感谢这段时间，战队给了我很大帮助，希望大家可以继续加油！",
                            "My contract has ended and I'm now a free agent. Thanks for all the support. Good luck to everyone on the team!"),
                        () => notice.Read = true));
                    contractDepartureGroups.Add(key, group);
                }
                var identity = notice.Member.Draft.PlayerIdentity;
                var portrait = string.IsNullOrEmpty(identity.CustomFigure)
                    ? LegacyRosterPortraits.ResolveFace(identity.Figure).Head : LegacyRosterPortraits.ResolvePlayer(identity.CustomFigure);
                string date = notice.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - notice.Day).Days);
                group.gameObject.SetActive(true);
                group.SetCategoryLabel(Localize("转会", "Transfer"));
                group.Show(true, date, Localize("选手合同已结束", "Player contract expired"), identity.Name, portrait);
                group.SetReadState(notice.Read, selected: false);
            }
        }

        private void OpenRetirementMail(LegacyOpeningMailGroup group, bool wasRead, string body, Action markRead)
        {
            PrepareRetirementMail(group);
            if (retirementPaper == null)
                CreateRetirementPaper();
            markRead();
            retirementText.text = body;
            retirementPaper.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(retirementScroll.content);
            retirementScroll.StopMovement();
            retirementScroll.verticalNormalizedPosition = 1f;
            RefreshRetirementReadState(wasRead);
        }

        private void PrepareRetirementMail(LegacyOpeningMailGroup group)
        {
            HidePlayerReports();
            HideSponsor();
            HideWinterTransfer();
            HideRegistration();
            HideCupReward();
            HidePayroll();
            HideMemberEvent();
            HideRetirementMail();
            message.SetActive(false);
            showingFacility = false;
            if (facilityReceipt != null)
                facilityReceipt.transform.parent.gameObject.SetActive(false);
            if (facilityGroup != null && league.FacilityMail is { } facility)
                facilityGroup.SetReadState(facility.ReportRead, selected: false);
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(league.WelcomeMail.IsRead, selected: false);

            selectedRetirement = group;
        }

        private void RefreshRetirementReadState(bool wasRead)
        {
            selectedRetirement.SetReadState(read: true, selected: true);
            RefreshUnreadCount();
            if (!wasRead)
                RetirementMailChanged?.Invoke();
        }

        private void CreateRetirementPaper()
        {
            retirementPaper = CreateMailPaper("Retirement Mail Content");
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            viewport.SetParent(retirementPaper, false);
            FitBody(viewport);
            var prefab = Resources.Load<GameObject>("UI/Club/mail_content_player_text");
            var content = (RectTransform)Instantiate(prefab, viewport, false).transform;
            retirementText = content.Find("Text").GetComponent<Text>();
            retirementText.font = sender.font;
            retirementScroll = retirementPaper.gameObject.AddComponent<ScrollRect>();
            retirementScroll.viewport = viewport;
            retirementScroll.content = content;
            retirementScroll.horizontal = false;
            retirementScroll.movementType = ScrollRect.MovementType.Clamped;
        }

        private void HideRetirementMail()
        {
            if (selectedRetirement != null)
                selectedRetirement.SetReadState(selectedRetirement.Read, selected: false);
            selectedRetirement = null;
            if (retirementPaper != null)
                retirementPaper.gameObject.SetActive(false);
            if (retirementReportPaper != null)
                retirementReportPaper.gameObject.SetActive(false);
            HidePublicityMail();
            HideEndorsementMail();
            if (outgoingSalePaper != null)
                outgoingSalePaper.gameObject.SetActive(false);
            if (contractReminderPaper != null)
                contractReminderPaper.gameObject.SetActive(false);
        }
    }
}
