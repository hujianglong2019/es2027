using System;
using UnityEngine;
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
            staffProfile.transform.Find("Title/Text").GetComponent<Text>().text = coach ? "教练" : "分析师";
            profilePerson.Find("Head").GetComponent<Image>().sprite = LegacyRosterPortraits.ResolveStaff(person.Portrait);
            profilePerson.Find("Head/id").GetComponent<Text>().text = "ID " + person.Id;
            profilePerson.Find("name/name").GetComponent<Text>().text = person.Name;
            DateTime birth = model.BirthDateOn(person, day);
            profilePerson.Find("age/age").GetComponent<Text>().text = (day.Year - birth.Year).ToString();
            profilePerson.Find("age/birth").GetComponent<Text>().text = LegacyTitleGameSettings.FormatDate(birth);
            var flag = profilePerson.Find("nation/img_nation").GetComponent<Image>();
            if (LegacyRosterPortraits.TryFindNationFlag(person.Nation, out var sprite))
                flag.sprite = sprite;
            profilePerson.Find("nation/img_nation/nationName").GetComponent<Text>().text = person.Nation;
            profilePerson.Find("observer").gameObject.SetActive(false);
            ShowCoachSpecialties(coach ? person : null);
            var current = model.TermsFor(person.Id, day);
            var pending = model.PendingTerms(person.Id, day);
            summary.Find("clubicon").gameObject.SetActive(current.HasValue);
            summary.Find("value").GetComponent<Text>().text = "身价 " + Money(person.Value);
            summary.Find("salaryUnitl").GetComponent<Text>().text = current is { } term
                ? SalaryLine(term) + (pending is { } next ? "（已续约至 " + LegacyTitleGameSettings.FormatDate(next.EndDate) + "）" : "")
                : "";
            summary.Find("shineBg").gameObject.SetActive(current is { } contractTerm && pending == null &&
                (contractTerm.EndDate.Date - day).Days <= 90);
            profileRenew.gameObject.SetActive(current.HasValue);
            profileDismiss.gameObject.SetActive(current.HasValue);
        }

        private static string SalaryLine(Staff.Appointment terms) =>
            "薪水每月" + Money(terms.MonthlySalary) + "\n合同到" + LegacyTitleGameSettings.FormatDate(terms.EndDate) + "到期";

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
            var pane = dismissal.transform.Find("Panel");
            var row = pane.Find("detailMultiple/Scroll View/Viewport/Content/detailDouble");
            string fee = Money(-current.Penalty);
            row.Find("name").GetComponent<Text>().text = current.Staff.Name + " 终止合同赔偿违约金";
            row.Find("cost").GetComponent<Text>().text = fee;
            pane.Find("total/cost").GetComponent<Text>().text = fee;
            pane.Find("current/finance").GetComponent<Text>().text = Money(league.Balance);
            confirmDismissal.interactable = league.StaffRecruitment.CanDismiss(profileStaffId, day);
            dismissal.transform.SetAsLastSibling();
            dismissal.SetActive(true);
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
