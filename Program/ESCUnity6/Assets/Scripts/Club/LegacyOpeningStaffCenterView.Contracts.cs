using System;
using System.Linq;
using Campaign = ESportsClub.Club.LegacyOpeningStaffRecruitment.Campaign;
using UnityEngine;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine.UI;
using Staff = ESportsClub.Club.LegacyOpeningStaff;
using static ESportsClub.Club.LegacyOpeningCareerMenu;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningStaffCenterView
    {
        private GameObject staffProfile, dismissal;
        private LegacyOpeningStaffDetail staffDetail;
        private Button confirmDismissal;
        private CanvasGroup profileControls;
        private int profileStaffId;
        private bool profileFromCenter, renewing;
        private Campaign profileReport;

        private void BindStaffProfileCard(Transform head, int id)
        {
            var button = head.GetComponent<Button>() ?? head.gameObject.AddComponent<Button>();
            button.targetGraphic = (head.Find("Head") ?? head).GetComponent<Image>();
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => OpenProfile(league, day, id, true));
        }

        private LegacyOpeningTeamHomeView profileTeamPage;
        private Action closeStaffClub;

        private void OpenStaffClub(Button source)
        {
            if (closeStaffClub != null || !source.isActiveAndEnabled || !source.IsInteractable() ||
                !league.StaffRecruitment.TermsFor(profileStaffId, day).HasValue)
                return;
            LegacyTitleSettingsView.PlayClick();
            if (profileTeamPage?.IsOpen == true)
            {
                // The coach sidebar was opened from that very roster.
                CloseProfile();
                return;
            }
            closeStaffClub = LegacyOpeningCupView.OpenClubLink(source, root, "Staff Club", league, day,
                league.PlayerTeam.Id, changed, () => closeStaffClub = null, font);
        }

        internal void OpenProfile(LegacyOpeningLeague state, DateTime date, int id, bool fromCenter = false,
            LegacyOpeningTeamHomeView teamPage = null)
        {
            league = state;
            day = date.Date;
            if (league.StaffRecruitment.ContractStaff(id) is not { } person)
                return;
            if (teamPage != null)
            {
                profileTeamPage = teamPage;
                teamPage.PositionForProfile(true);
            }
            ShowProfile(person, fromCenter);
        }

        internal bool OpenCandidateProfile(LegacyOpeningLeague state, DateTime date, Campaign campaign, int id)
        {
            var model = state.StaffRecruitment;
            if (!model.Visible(date).Contains(campaign) || !campaign.candidates.Contains(id))
                return false;
            league = state;
            day = date.Date;
            ShowProfile(model.TermsFor(id, day)?.Staff ?? model.Candidate(id), false, campaign);
            return true;
        }

        private void ShowProfile(Staff person, bool fromCenter, Campaign campaign = null)
        {
            profileStaffId = person.Id;
            profileFromCenter = fromCenter;
            profileReport = campaign;
            staffProfile ??= CreateProfile();
            Activate(staffProfile);
            var rect = (RectTransform)staffProfile.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1, 0.5f);
            rect.pivot = new Vector2(1, 0.5f);
            rect.anchoredPosition = new Vector2(-12, -8) * rect.localScale.x;
            RefreshProfile(person);
        }

        private GameObject CreateProfile()
        {
            var panel = LoadPane("staff_contract_center", "Original Staff Contract Profile");
            Bind(panel.transform, "Btn_Close", "Close Staff Contract Profile", CloseProfile);
            profileControls = panel.AddComponent<CanvasGroup>();
            // The original career panel uses the same two scroll views as team setup.
            var prefab = Resources.Load<GameObject>("UI/Club/team_init").GetComponentInChildren<LegacyOpeningStaffDetail>(true);
            staffDetail = UnityEngine.Object.Instantiate(prefab, panel.transform, false);
            var bounds = (RectTransform)staffDetail.transform;
            bounds.anchorMin = Vector2.zero;
            bounds.anchorMax = Vector2.one;
            bounds.offsetMin = bounds.offsetMax = Vector2.zero;
            bounds.localScale = Vector3.one;
            foreach (var label in bounds.GetComponentsInChildren<Text>(true))
                label.font = font;
            staffDetail.BindEdit(_ => EditCurrentStaff(profileStaffId));
            foreach (string role in new[] { "Coach", "Observer" })
            {
                var scroll = bounds.Find(role).GetComponent<ScrollRect>();
                var view = (RectTransform)scroll.transform;
                view.sizeDelta = new Vector2(505, 789);
                view.anchoredPosition = new Vector2(264, -457);
                scroll.scrollSensitivity = 36;
                var content = scroll.content;
                foreach (var toggle in content.GetComponentsInChildren<LegacyRosterFoldout>(true))
                {
                    if (toggle.transform.Find("Title/Button/Image (1)") is RectTransform arrow)
                        arrow.anchoredPosition = new Vector2(194, arrow.anchoredPosition.y);
                }
                var person = content.Find("person");
                person.name = "Original Staff Profile Header";
                person.Find("editBtn").name = "Edit Profile Staff";
                var contractPanel = content.Find("contract");
                contractPanel.name = "Original Staff Contract Summary";
                // The team setup overlay deliberately absorbs clicks before a career begins.
                contractPanel.Find("Cover").gameObject.SetActive(false);
                var summary = contractPanel.Find("contractSelf");
                var club = summary.Find("clubicon/Name").GetComponent<Graphic>();
                club.raycastTarget = true;
                var link = club.gameObject.AddComponent<Button>();
                link.targetGraphic = club;
                link.onClick.AddListener(() => OpenStaffClub(link));
                Bind(summary, "btnRenewal", "Open Staff Renewal Offer",
                    () => ShowOffer(league, day, null, profileStaffId, true));
                Bind(summary, "btnTerminate", "Open Staff Dismissal Expense", OpenDismissal);
                if (role == "Coach")
                {
                    content.Find("teambuilding").name = "Original Coach Specialties";
                    bounds.Find("Coach/TeamBuildingPanel").name = "Original Coach Specialty Details";
                }
                else
                    BindAnalystTasks(content);
            }
            return panel;
        }

        private void RefreshProfile(Staff person)
        {
            var model = league.StaffRecruitment;
            bool coach = model.RoleFor(person.Id) == Staff.Role.Coach;
            string role = coach ? Localize("教练", "Coach") : Localize("分析师", "Analyst");
            staffProfile.transform.Find("Title/Text").GetComponent<Text>().text = role;
            var current = model.TermsFor(person.Id, day);
            var pending = model.PendingTerms(person.Id, day);
            var config = league.IdentityEditConfig;
            staffDetail.SetClub(league.PlayerClub, config.Colors);
            staffDetail.SetEditVisible(current.HasValue || model.CanEditApplicant(profileReport, person.Id, day));
            staffDetail.ShowPerson(person, current, day, coach, league.GameType == LegacyOpeningConfig.Game.FPS,
                model.BirthDateOn(person, day), config);
            var scroll = staffDetail.transform.Find(coach ? "Coach" : "Observer").GetComponent<ScrollRect>();
            if (!coach)
            {
                scroll.content.Find("select").gameObject.SetActive(current.HasValue);
                staffDetail.SelectObserverTab(false);
                if (current.HasValue)
                    ShowAnalystTasks(true);
            }
            scroll.content.Find("abilitiesandstates/Title").GetComponent<Text>().text = coach
                ? Localize("训练能力", "Training ability") : Localize("考察能力", "Scouting ability");
            scroll.StopMovement();
            scroll.content.anchoredPosition = Vector2.zero;
            var header = scroll.content.Find("Original Staff Profile Header");
            var iconSource = Resources.Load<GameObject>("UI/Club/create_club").transform
                .Find("Info/Foucs/Toggle" + league.GameType + "/Background").GetComponent<Image>();
            header.Find("gameType").GetComponent<Image>().sprite = iconSource.sprite;
            var roleLabel = header.Find("observer/observer").GetComponent<Text>();
            roleLabel.text = role;
            roleLabel.alignment = TextAnchor.MiddleCenter;
            var roleBackground = (RectTransform)roleLabel.transform.parent;
            roleBackground.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 76);
            header.Find("Edit Profile Staff/Text").GetComponent<Text>().text = Localize("编辑", "Edit");
            var summary = scroll.content.Find("Original Staff Contract Summary/contractSelf");
            summary.Find("clubicon").gameObject.SetActive(current.HasValue);
            var salary = summary.Find("salaryUnitl").GetComponent<Text>();
            salary.text = current is { } term
                ? SalaryLine(term) + (pending is { } next ? Localize("\n续约至 ", "\nRenewed until ") + LegacyTitleGameSettings.FormatDate(next.EndDate) : "")
                : "";
            void FitTerms(Text label, float x, float top, float width, float height, int max)
            {
                var rect = label.rectTransform;
                rect.anchoredPosition = new Vector2(x, -top);
                rect.sizeDelta = new Vector2(width, height);
                label.alignment = TextAnchor.MiddleLeft;
                LegacyOpeningExpenseDialog.FitLine(label, 12, max);
                label.lineSpacing = .86f;
            }
            FitTerms(summary.Find("value").GetComponent<Text>(), 278, 35, 280, 22, 19);
            FitTerms(salary, 278, 68, 280, 50, 17);
            summary.Find("shineBg").gameObject.SetActive(current is { } contractTerm && pending == null &&
                (contractTerm.EndDate.Date - day).Days <= 90);
            foreach (bool renew in new[] { true, false })
            {
                var action = summary.Find(renew ? "Open Staff Renewal Offer" : "Open Staff Dismissal Expense");
                action.gameObject.SetActive(current.HasValue);
                var label = action.GetComponentInChildren<Text>(true);
                label.text = renew ? Localize("续约", "Renew") : Localize("解约", "Dismiss");
                LegacyOpeningExpenseDialog.FitLine(label, 12, 18);
            }
        }

        private static string SalaryLine(Staff.Appointment terms) =>
            Localize("薪水每月", "Monthly salary ") + Money(terms.MonthlySalary) + Localize("\n合同到", "\nExpires ") + LegacyTitleGameSettings.FormatDate(terms.EndDate) + Localize("到期", "");

        private void CloseProfile()
        {
            if (profileFromCenter && center != null)
            {
                Activate(center);
                ShowCenter();
            }
            else
            {
                var resume = EmbeddedProfile ? OnDismissed : null;
                Close();
                resume?.Invoke();
            }
        }

        private void CloseOffer()
        {
            if (renewing)
                OpenProfile(league, day, profileStaffId, profileFromCenter);
            else
                Close();
        }

        private void OpenDismissal()
        {
            if (league.StaffRecruitment.TermsFor(profileStaffId, day) is not { } current)
                return;
            if (dismissal == null)
            {
                dismissal = Instantiate("UI/Club/health_treatment_expense", root, "Staff Dismissal Expense", font);
                var dialog = dismissal.transform.Find("Panel");
                Bind(dialog, "btnCancel", "Cancel Staff Dismissal", () => dismissal.SetActive(false));
                confirmDismissal = Bind(dialog, "btnConfirm", "Confirm Staff Dismissal", ConfirmDismissal);
            }
            ShowStaffExpense(dismissal, confirmDismissal, Localize("职员解约", "Dismiss staff"),
                current.Staff.Name + Localize(" 终止合同赔偿违约金", " · Termination fee"),
                current.Penalty, league.StaffRecruitment.CanDismiss(profileStaffId, day));
        }

        private void ConfirmDismissal()
        {
            if (!dismissal.activeSelf || !league.StaffRecruitment.TryDismiss(profileStaffId, day))
                return;
            dismissal.SetActive(false);
            changed();
            CloseProfile();
        }
    }
}
