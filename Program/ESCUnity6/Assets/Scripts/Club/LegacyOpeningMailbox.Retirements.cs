using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private const string RetirementReportTitle = "本赛季已经结束，以下选手已经正式宣布退役：";
        private readonly Dictionary<(int MemberId, DateTime Day), LegacyOpeningMailGroup> retirementGroups = new();
        private LegacyOpeningMailGroup selectedRetirement;
        private RectTransform retirementPaper;
        private ScrollRect retirementScroll;
        private Text retirementText;

        internal event Action RetirementMailChanged;

        private void RefreshRetirementGroups()
        {
            foreach (var group in retirementGroups.Values)
                group.gameObject.SetActive(false);
            if (category.value is not (0 or TeamCategory))
                return;

            foreach (var notice in league.RetiredPlayers.Where(item => item.Day <= currentDate.Date))
            {
                var key = (notice.Member.Id, notice.Day);
                ShowRetirementRow(key, "队内选手退役", notice.Read, () =>
                {
                    string name = notice.Member.Draft.PlayerIdentity.Name;
                    OpenRetirementMail(retirementGroups[key], notice.Read,
                        $"本赛季的比赛已经结束，{name}已经决定结束他的职业生涯，他说会怀念在俱乐部里的时光，祝愿他今后的生活一帆风顺。",
                        () => notice.Read = true);
                });
            }

            foreach (var report in league.RetirementReports.Where(item => item.Day <= currentDate.Date))
            {
                var key = (0, report.Day);
                ShowRetirementRow(key, RetirementReportTitle, report.Read, () =>
                {
                    var names = league.RetiredPlayers.Where(item => item.Day <= report.Day)
                        .Select(item => $"{item.Member.Draft.PlayerIdentity.Nickname}    {item.Age} 岁");
                    OpenRetirementMail(retirementGroups[key], report.Read,
                        RetirementReportTitle + "\n\n" + string.Join("\n", names), () => report.Read = true);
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
            group.Show(true, date, title, SecretaryName, SecretaryPortrait);
            group.SetReadState(read, selected: false);
        }

        private void OpenRetirementMail(LegacyOpeningMailGroup group, bool wasRead, string body, Action markRead)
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
            if (retirementPaper == null)
                CreateRetirementPaper();
            markRead();
            retirementText.text = body;
            retirementPaper.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(retirementScroll.content);
            retirementScroll.StopMovement();
            retirementScroll.verticalNormalizedPosition = 1f;
            group.SetReadState(read: true, selected: true);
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
            selectedRetirement?.SetReadState(read: true, selected: false);
            selectedRetirement = null;
            if (retirementPaper != null)
                retirementPaper.gameObject.SetActive(false);
        }
    }
}
