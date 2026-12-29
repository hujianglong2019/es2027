using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Campaign = ESportsClub.Club.LegacyOpeningStaffRecruitment.Campaign;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private static string StaffRecruitmentSubject => Localize("职员招聘结果", "Staff Recruit Result");
        private Text recruitmentIntro, recruitmentPrompt;
        private Action refreshRecruitmentDialog;
        private readonly Dictionary<Campaign, LegacyOpeningMailGroup> staffRecruitmentGroups = new();
        private RectTransform staffRecruitmentPaper, staffRecruitmentRows;
        private ScrollRect staffRecruitmentScroll;
        private Transform staffRecruitmentTemplate;
        private GameObject finishStaffRecruitmentDialog;
        private Button finishStaffRecruitment;
        private Campaign shownStaffRecruitment;
        internal event Action<Campaign, int> StaffCandidateRequested;
        internal event Action<Campaign, int> StaffCandidateDetailsRequested;
        internal event Action StaffRecruitmentChanged;

        private void RefreshStaffRecruitmentGroups()
        {
            foreach (var group in staffRecruitmentGroups.Values)
                group.gameObject.SetActive(false);
            if (category.value is not (0 or TransferCategory))
                return;
            foreach (var campaign in league.StaffRecruitment.Visible(currentDate))
            {
                if (!staffRecruitmentGroups.TryGetValue(campaign, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = league.StaffRecruitment.MethodFor(campaign).Role == LegacyOpeningStaff.Role.Coach
                        ? "Coach Recruitment Mail" : "Staff Recruitment Mail";
                    var row = (RectTransform)group.transform;
                    row.anchorMin = row.anchorMax = row.pivot = Vector2.up;
                    group.Initialize(Localize("转会", "Transfer"), () => OpenStaffRecruitmentMail(campaign));
                    staffRecruitmentGroups.Add(campaign, group);
                }
                DateTime day = league.StaffRecruitment.EndsOn(campaign);
                string date = day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - day).Days);
                group.SetCategoryLabel(Localize("转会", "Transfer"));
                group.gameObject.SetActive(true);
                group.Show(true, date, StaffRecruitmentSubject, SecretaryName, SecretaryPortrait);
                group.SetReadState(campaign.read, selected: false);
            }
        }

        private void OpenStaffRecruitmentMail(Campaign campaign)
        {
            var group = staffRecruitmentGroups[campaign];
            PrepareRetirementMail(group);
            if (staffRecruitmentPaper == null)
                CreateStaffRecruitmentPaper();
            shownStaffRecruitment = campaign;
            bool wasRead = campaign.read;
            league.StaffRecruitment.MarkRead(campaign);
            staffRecruitmentPaper.gameObject.SetActive(true);
            BindStaffCandidates(campaign);
            group.SetReadState(read: true, selected: true);
            RefreshUnreadCount();
            if (!wasRead)
                StaffRecruitmentChanged?.Invoke();
        }

        private void CreateStaffRecruitmentPaper()
        {
            staffRecruitmentPaper = CreateMailPaper("Staff Recruitment Result Paper");
            var viewport = new GameObject("Staff Recruitment Mail Viewport", typeof(RectTransform), typeof(Image),
                typeof(RectMask2D)).GetComponent<RectTransform>();
            viewport.SetParent(staffRecruitmentPaper, false);
            FitBody(viewport);
            viewport.GetComponent<Image>().color = Color.clear;
            staffRecruitmentScroll = staffRecruitmentPaper.gameObject.AddComponent<ScrollRect>();
            staffRecruitmentScroll.viewport = viewport;
            staffRecruitmentScroll.horizontal = false;
            staffRecruitmentScroll.movementType = ScrollRect.MovementType.Clamped;
            staffRecruitmentScroll.scrollSensitivity = 24;
            var panel = (RectTransform)LegacyOpeningCareerMenu.Instantiate(
                "UI/Club/staff_recruitment_result", viewport, "Original Staff Recruitment Result", sender.font).transform;
            staffRecruitmentScroll.content = panel;
            recruitmentIntro = panel.Find("msg").GetComponentInChildren<Text>(true);
            staffRecruitmentRows = (RectTransform)panel.Find("Items");
            staffRecruitmentTemplate = staffRecruitmentRows.Find("Item (1)");
            staffRecruitmentTemplate.gameObject.SetActive(false);

            finishStaffRecruitmentDialog = LegacyOpeningCareerMenu.Instantiate("Title/dialog",
                transform, "Finish Staff Recruitment Dialog", sender.font);
            finishStaffRecruitmentDialog.SetActive(false);
            var confirm = finishStaffRecruitmentDialog.transform.Find("Animation");
            confirm.localScale = Vector3.one;
            confirm.Find("title").GetComponent<Text>().text = "";
            recruitmentPrompt = confirm.Find("content").GetComponent<Text>();
            refreshRecruitmentDialog = BindCaptions(finishStaffRecruitmentDialog);
            LegacyOpeningCareerMenu.Bind(confirm, "btn/btnCancel", "Cancel Finish Staff Recruitment", () => finishStaffRecruitmentDialog.SetActive(false));
            LegacyOpeningCareerMenu.Bind(confirm, "btn/btnConfirm", "Confirm Finish Staff Recruitment", FinishStaffRecruitment);

            var footer = LoadSponsorPart("SponsorMailControls", staffRecruitmentPaper);
            footer.anchorMin = Vector2.zero;
            footer.anchorMax = Vector2.right;
            footer.sizeDelta = new Vector2(0, 50);
            footer.anchoredPosition = new Vector2(0, -50.5f);
            finishStaffRecruitment = footer.GetComponentInChildren<Button>();
            finishStaffRecruitment.name = "Finish Staff Recruitment";
            finishStaffRecruitment.onClick.AddListener(() =>
            {
                finishStaffRecruitmentDialog.transform.SetAsLastSibling();
                finishStaffRecruitmentDialog.SetActive(true);
            });
        }

        private void BindStaffCandidates(Campaign campaign)
        {
            refreshRecruitmentDialog();
            recruitmentIntro.text = Localize("点击头像查看候选人的能力与专长。选择“招聘”可协商合同，结束招聘后将无法继续报价。",
                "Select a portrait to review skills. Choose Recruit to negotiate. Ending recruitment closes all remaining offers.");
            recruitmentPrompt.text = Localize("确定结束这次招聘吗？", "End this recruitment campaign?");
            for (int index = staffRecruitmentRows.childCount - 1; index >= 0; index--)
            {
                var row = staffRecruitmentRows.GetChild(index);
                if (row == staffRecruitmentTemplate)
                    continue;
                row.gameObject.SetActive(false);
                if (Application.isPlaying)
                    Destroy(row.gameObject);
                else
                    DestroyImmediate(row.gameObject);
            }

            var model = league.StaffRecruitment;
            for (int index = 0; index < campaign.candidates.Length; index++)
            {
                int id = campaign.candidates[index];
                var staff = model.Candidate(id);
                var row = (RectTransform)Instantiate(staffRecruitmentTemplate, staffRecruitmentRows, false);
                row.name = "Staff Recruitment Candidate";
                LegacyOpeningStaffCenterView.ShowStaffHead(row.Find("Icon"), staff);
                bool hired = model.IsHired(id, currentDate);
                var sign = LegacyOpeningCareerMenu.Bind(row, "Signup", "Open Staff Candidate Contract",
                    () => StaffCandidateRequested?.Invoke(campaign, id));
                sign.GetComponentInChildren<Text>(true).text = hired ? Localize("已招聘", "Recruited") : Localize("招聘", "Recruit");
                sign.interactable = !hired && !campaign.finished;
                LegacyOpeningCareerMenu.Bind(row, "Details", "Inspect Staff Candidate",
                    () => StaffCandidateDetailsRequested?.Invoke(campaign, id));
                row.Find("Finished").gameObject.SetActive(campaign.finished);
                row.gameObject.SetActive(true);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)staffRecruitmentRows.parent);
            staffRecruitmentScroll.verticalNormalizedPosition = 1;
            finishStaffRecruitment.interactable = !campaign.finished;
            finishStaffRecruitment.GetComponentInChildren<Text>(true).text = campaign.finished ? Localize("确定", "OK") : Localize("结束招聘", "End Recruiting");
            finishStaffRecruitment.transform.GetChild(1).gameObject.SetActive(!campaign.finished);
        }

        private void FinishStaffRecruitment()
        {
            finishStaffRecruitmentDialog.SetActive(false);
            if (league.StaffRecruitment.Finish(shownStaffRecruitment))
            {
                RefreshStaffCandidates();
                RefreshUnreadCount();
                StaffRecruitmentChanged?.Invoke();
            }
        }

        internal void RefreshStaffCandidates()
        {
            if (shownStaffRecruitment != null)
                BindStaffCandidates(shownStaffRecruitment);
        }

        private void HideStaffRecruitmentPaper()
        {
            shownStaffRecruitment = null;
            staffRecruitmentPaper?.gameObject.SetActive(false);
            finishStaffRecruitmentDialog?.SetActive(false);
        }
    }
}
