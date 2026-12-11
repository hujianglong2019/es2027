using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using Notice = ESportsClub.Club.LegacyOpeningStaffRecruitment.ContractNotice;
using Kind = ESportsClub.Club.LegacyOpeningStaffRecruitment.NoticeKind;
using Role = ESportsClub.Club.LegacyOpeningStaff.Role;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private readonly Dictionary<Notice, LegacyOpeningMailGroup> staffContractGroups = new();
        private Notice shownStaffContract;
        private RectTransform staffContractPaper;
        private Text staffContractDetails;
        internal event Action<int> StaffContractProfileRequested;

        private void RefreshStaffContractGroups()
        {
            foreach (var group in staffContractGroups.Values)
                group.gameObject.SetActive(false);
            if (category.value is not (0 or TransferCategory))
                return;
            var model = league.StaffRecruitment;
            foreach (var notice in model.ContractNotices(currentDate))
            {
                var staff = model.ContractStaff(notice.staffId);
                if (staff == null)
                    continue;
                if (!staffContractGroups.TryGetValue(notice, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = "Staff Contract " + notice.kind;
                    var row = (RectTransform)group.transform;
                    row.anchorMin = row.anchorMax = row.pivot = Vector2.up;
                    group.Initialize("转会", () => OpenStaffContractNotice(notice));
                    staffContractGroups.Add(notice, group);
                }
                string date = notice.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - notice.Day).Days);
                string role = model.RoleFor(staff.Id) == Role.Coach ? "教练" : "分析师";
                string subject = role + (notice.kind == Kind.Expiring ? "合同即将到期" :
                    notice.kind == Kind.Left ? "离职" : "已续约");
                group.gameObject.SetActive(true);
                group.Show(true, date, subject, staff.Name, LegacyRosterPortraits.ResolveStaff(staff.Portrait));
                group.SetReadState(notice.read, selected: false);
            }
        }

        private void OpenStaffContractNotice(Notice notice)
        {
            var group = staffContractGroups[notice];
            PrepareRetirementMail(group);
            if (staffContractPaper == null)
                CreateStaffContractPaper();
            shownStaffContract = notice;
            var model = league.StaffRecruitment;
            var staff = model.ContractStaff(notice.staffId);
            string role = model.RoleFor(staff.Id) == Role.Coach ? "教练" : "分析师";
            staffContractDetails.text = notice.kind switch
            {
                Kind.Expiring => role + staff.Name + "合同即将到期，请即时续约。",
                Kind.Left => "你未及时和" + role + "续约," + role + staff.Name + "已离职。",
                _ => role + staff.Name + "已续约。"
            };
            staffContractPaper.gameObject.SetActive(true);
            bool read = model.ReadContractNotice(notice);
            group.SetReadState(true, selected: true);
            RefreshUnreadCount();
            if (read)
                StaffRecruitmentChanged?.Invoke();
        }

        private void CreateStaffContractPaper()
        {
            staffContractPaper = CreateMailPaper("Original Staff Email Body");
            var body = LegacyOpeningCareerMenu.Instantiate("UI/Club/staff_contract_mail", staffContractPaper,
                "Staff Contract Description", sender.font);
            staffContractDetails = body.transform.Find("Text").GetComponent<Text>();
            var footer = LoadSponsorPart("SponsorMailControls", staffContractPaper);
            footer.anchorMin = Vector2.zero;
            footer.anchorMax = Vector2.right;
            footer.sizeDelta = new Vector2(0, 50);
            footer.anchoredPosition = new Vector2(0, -50.5f);
            var profile = footer.GetComponentInChildren<Button>();
            profile.name = "Open Staff Contract Mail Profile";
            profile.GetComponentInChildren<Text>(true).text = "职员资料";
            profile.transform.GetChild(1).gameObject.SetActive(false);
            profile.onClick.AddListener(() =>
            {
                if (shownStaffContract != null)
                    StaffContractProfileRequested?.Invoke(shownStaffContract.staffId);
            });
        }

        private void HideStaffContractNotice()
        {
            shownStaffContract = null;
            staffContractPaper?.gameObject.SetActive(false);
        }
    }
}
