using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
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
        private Text staffContractDetails, staffContractProfile;
        internal event Action<int> StaffContractProfileRequested;

        // Build 3483620 english.po, STRINGS.UI.EMAIL.STAFF. Resolve names at display time.
        private static (string Subject, string Body) StaffContractCopy(Role position, Kind kind, string name)
        {
            string role = position == Role.Coach ? Localize("教练", "Coach") : Localize("分析师", "Analyst");
            return kind switch
            {
                Kind.Expiring => (role + Localize("合同即将到期", " Contract About to End"),
                    Localize(role + name + "合同即将到期，请即时续约。", $"{role} {name}'s Contract is about to end. Please renew in time.")),
                Kind.Left => (role + Localize("离职", " Left"),
                    Localize("你未及时和" + role + "续约," + role + name + "已离职。", position == Role.Coach
                        ? $"Coach {name} has left the team because his Contract ended and was not renewed."
                        : $"Analyst {name} has left the team because his Contract has ended and was not renewed.")),
                _ => (role + Localize("已续约", " Contract Renewed"),
                    Localize(role + name + "已续约。", position == Role.Coach
                        ? $"Coach {name}'s Contract was renewed." : $"Analyst {name}'s Contract has been renewed."))
            };
        }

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
                    group.Initialize(Localize("转会", "Transfer"), () => OpenStaffContractNotice(notice));
                    staffContractGroups.Add(notice, group);
                }
                string date = notice.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - notice.Day).Days);
                string subject = StaffContractCopy(model.RoleFor(staff.Id), notice.kind, staff.Name).Subject;
                group.SetCategoryLabel(Localize("转会", "Transfer"));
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
            staffContractDetails.text = StaffContractCopy(model.RoleFor(staff.Id), notice.kind, staff.Name).Body;
            staffContractProfile.text = Localize("职员资料", "Staff profile");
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
            staffContractProfile = profile.GetComponentInChildren<Text>(true);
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
