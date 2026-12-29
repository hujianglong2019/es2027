using System;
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
        private Transform profilePerson, summary;
        private Button profileRenew, profileDismiss, confirmDismissal;
        private int profileStaffId;
        private bool profileFromCenter, renewing;

        private void BindStaffProfileCard(Transform head, int id)
        {
            var button = head.GetComponent<Button>() ?? head.gameObject.AddComponent<Button>();
            button.targetGraphic = (head.Find("Head") ?? head).GetComponent<Image>();
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => OpenProfile(league, day, id, true));
        }

        internal void OpenProfile(LegacyOpeningLeague state, DateTime date, int id, bool fromCenter = false)
        {
            league = state;
            day = date.Date;
            if (league.StaffRecruitment.ContractStaff(id) is not { } person)
                return;
            profileStaffId = id;
            profileFromCenter = fromCenter;
            staffProfile ??= CreateProfile();
            Activate(staffProfile);
            var rect = (RectTransform)staffProfile.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1, 0.5f);
            rect.pivot = new Vector2(1, 0.5f);
            rect.anchoredPosition = new Vector2(-15, 0);
            RefreshProfile(person);
        }

        private GameObject CreateProfile()
        {
            var panel = LoadPane("staff_contract_center", "Original Staff Contract Profile");
            Bind(panel.transform, "Btn_Close", "Close Staff Contract Profile", CloseProfile);
            profilePerson = Instantiate("UI/Club/staff_contract_person", panel.transform,
                "Original Staff Profile Header", font).transform;
            var contractPanel = Instantiate("UI/Club/staff_contract_summary", panel.transform,
                "Original Staff Contract Summary", font).transform;
            PlaceProfileRow((RectTransform)profilePerson, -70);
            PlaceProfileRow((RectTransform)contractPanel, -236);
            summary = contractPanel.Find("contractSelf");
            summary.Find("btnSignUp").gameObject.SetActive(false);
            // Keep the salary, expiry and any pending renewal above the contract actions.
            void FitTerms(string key, float top, float height, int max)
            {
                var label = summary.Find(key).GetComponent<Text>();
                var rect = label.rectTransform;
                rect.anchoredPosition = new Vector2(273, -top);
                rect.sizeDelta = new Vector2(294, height);
                label.alignment = TextAnchor.MiddleLeft;
                label.resizeTextMinSize = 12;
                label.resizeTextMaxSize = max;
                label.resizeTextForBestFit = true;
                label.lineSpacing = .86f;
            }
            FitTerms("value", 21, 26, 20);
            FitTerms("salaryUnitl", 62, 58, 18);
            profileRenew = Bind(summary, "btnRenewal", "Open Staff Renewal Offer",
                () => ShowOffer(league, day, null, profileStaffId, true));
            profileRenew.GetComponentInChildren<Text>(true).text = "续约";
            profileDismiss = Bind(summary, "btnTerminate", "Open Staff Dismissal Expense", OpenDismissal);
            profileDismiss.GetComponentInChildren<Text>(true).text = "解约";
            CreateCoachSpecialties(panel.transform);
            return panel;
        }

        private static void PlaceProfileRow(RectTransform row, float y)
        {
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 1);
            row.pivot = new Vector2(0.5f, 1);
            row.anchoredPosition = new Vector2(0, y);
        }

        private void RefreshProfile(Staff person)
        {
            var model = league.StaffRecruitment;
            bool coach = model.RoleFor(person.Id) == Staff.Role.Coach;
            staffProfile.transform.Find("Title/Text").GetComponent<Text>().text = coach ? Localize("教练", "Coach") : Localize("分析师", "Analyst");
            profilePerson.Find("Head").GetComponent<Image>().sprite = LegacyRosterPortraits.ResolveStaff(person.Portrait);
            profilePerson.Find("Head/id").GetComponent<Text>().text = "ID " + person.Id;
            profilePerson.Find("name/name").GetComponent<Text>().text = person.Name;
            DateTime birth = model.BirthDateOn(person, day);
            profilePerson.Find("age/age").GetComponent<Text>().text = (day.Year - birth.Year).ToString();
            profilePerson.Find("age/birth").GetComponent<Text>().text = LegacyTitleGameSettings.FormatDate(birth);
            var flag = profilePerson.Find("nation/img_nation").GetComponent<Image>();
            LegacyRosterPortraits.ShowNationFlag(flag, person.Nation);
            profilePerson.Find("nation/img_nation/nationName").GetComponent<Text>().text =
                league.IdentityEditConfig.DisplayNation(person.Nation, person.Nation);
            profilePerson.Find("observer").gameObject.SetActive(false);
            var iconSource = Resources.Load<GameObject>("UI/Club/create_club").transform
                .Find("Info/Foucs/Toggle" + league.GameType + "/Background").GetComponent<Image>();
            profilePerson.Find("gameType").GetComponent<Image>().sprite = iconSource.sprite;
            ShowStaffSpecialties(person, coach);
            var current = model.TermsFor(person.Id, day);
            var pending = model.PendingTerms(person.Id, day);
            var icon = summary.Find("clubicon");
            icon.gameObject.SetActive(current.HasValue);
            if (current.HasValue)
                LegacyClubBadgeView.BindOriginal(icon).ShowFigure(league.PlayerTeam.BadgeFigure, league.IdentityEditConfig.Colors);
            summary.Find("value").GetComponent<Text>().text = Localize("身价 ", "Value ") + Money(person.Value);
            summary.Find("salaryUnitl").GetComponent<Text>().text = current is { } term
                ? SalaryLine(term) + (pending is { } next ? Localize("（已续约至 ", " (renewed until ") + LegacyTitleGameSettings.FormatDate(next.EndDate) + Localize("）", ")") : "")
                : "";
            summary.Find("shineBg").gameObject.SetActive(current is { } contractTerm && pending == null &&
                (contractTerm.EndDate.Date - day).Days <= 90);
            profileRenew.gameObject.SetActive(current.HasValue);
            profileDismiss.gameObject.SetActive(current.HasValue);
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
                Close();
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
