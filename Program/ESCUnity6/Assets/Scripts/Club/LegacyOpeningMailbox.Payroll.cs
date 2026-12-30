using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Statement = ESportsClub.Club.LegacyOpeningPayroll.Statement;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private const int FinanceCategory = 8;

        private readonly Dictionary<Statement, LegacyOpeningMailGroup> payrollGroups = new();
        private RectTransform payrollLetter;
        private readonly List<Transform> payrollRows = new();
        private Transform payrollTotalRow;
        private ScrollRect payrollScroll;
        private Text payrollHeading, payrollStatus;
        private Button confirmPayroll;
        private const int PayrollPageSize = 7;
        private int payrollPage;
        private Button previousPayroll, nextPayroll;
        private Text payrollPageNumber, payrollConfirmCaption;
        private Statement showingPayroll;

        internal event Action PayrollChanged;

        private Statement RefreshPayrollGroups()
        {
            var shown = (category.value is 0 or FinanceCategory
                ? league.Payroll.VisibleStatements(currentDate) : Enumerable.Empty<Statement>()).ToArray();
            foreach (var pair in payrollGroups)
                pair.Value.gameObject.SetActive(false);
            foreach (var statement in shown)
            {
                if (!payrollGroups.TryGetValue(statement, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = "Monthly Payroll Mail";
                    var rect = (RectTransform)group.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                    group.Initialize("财政", () => OpenPayroll(statement));
                    payrollGroups.Add(statement, group);
                }

                group.gameObject.SetActive(true);
                string date = statement.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate - statement.Day).Days);
                group.SetCategoryLabel(Localize("财政", "Finance"));
                group.Show(true, date, Localize("月度工资账单", "Monthly payroll"), SecretaryName, SecretaryPortrait);
                group.SetReadState(statement.IsRead, statement == showingPayroll);
            }

            return shown.FirstOrDefault(statement => !statement.IsPaid) ?? shown.FirstOrDefault();
        }

        private void LayoutPayrollGroups(ref float y, float gap, bool immediate)
        {
            foreach (var pair in payrollGroups.OrderByDescending(pair => pair.Key.Day))
            {
                var group = pair.Value;
                if (!group.gameObject.activeSelf)
                    continue;
                ((RectTransform)group.transform).anchoredPosition = new Vector2(0, -y);
                y += group.StepLayout(immediate) + gap;
            }
        }

        private void HidePayroll()
        {
            if (showingPayroll != null && payrollGroups.TryGetValue(showingPayroll, out var group))
                group.SetReadState(showingPayroll.IsRead, selected: false);
            if (payrollLetter != null)
                payrollLetter.gameObject.SetActive(false);
            showingPayroll = null;
        }

        private void OpenPayroll(Statement statement)
        {
            HidePlayerReports();
            HideSponsor();
            HideWinterTransfer();
            HideRegistration();
            HideCupReward();
            HidePayroll();
            if (payrollLetter == null)
                CreatePayrollLetter();
            message.SetActive(false);
            showingFacility = false;
            if (facilityReceipt != null)
                facilityReceipt.transform.parent.gameObject.SetActive(false);
            if (facilityGroup != null && league.FacilityMail is { } facility)
                facilityGroup.SetReadState(facility.ReportRead, selected: false);
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(league.WelcomeMail.IsRead, selected: false);

            showingPayroll = statement;
            payrollPage = 0;
            bool changed = !statement.IsRead;
            statement.IsRead = true;
            if (league.Settings.IsEmailAutoConfirmed(Email.FinanceMonthReport))
                changed |= league.Payroll.TryPay(statement);
            UpdatePayrollLetter(statement);
            if (changed)
                PayrollChanged?.Invoke();
        }

        private void PayPayroll()
        {
            if (league.Payroll.TryPay(showingPayroll))
            {
                UpdatePayrollLetter(showingPayroll);
                PayrollChanged?.Invoke();
            }
        }

        private void UpdatePayrollLetter(Statement statement)
        {
            payrollLetter.gameObject.SetActive(true);
            payrollHeading.text = statement.Day.ToString(English ? "MMMM yyyy" : "yyyy年M月", CultureInfo.InvariantCulture) +
                Localize("工资账单", " payroll");
            payrollScroll.content.Find("information").GetComponent<Text>().text = statement.Salaries.Any(line => line.seasonBonus > 0)
                ? Localize("工资与联赛冠军奖分行列出，合计包含所有页。", "Salaries and league title bonuses are listed separately. The total covers all pages.")
                : Localize("选手与职员月薪，合计包含所有页。", "Player and staff salaries. The total covers all pages.");
            SetFinanceAmount(SetFinanceLine(payrollTotalRow, Localize("本月合计", "Monthly total")), -statement.Amount);
            // Keep the read-only receipt visible without exposing a pending payment action.
            confirmPayroll.name = statement.IsPaid ? "Paid Payroll" : "Confirm Payroll";
            SetFinanceMailConfirmation(confirmPayroll, !statement.IsPaid);
            payrollConfirmCaption.text = statement.IsPaid ? Localize("已支付", "Paid") : Localize("确认支付", "Pay now");
            ShowPayrollPage(payrollPage);
            payrollStatus.text = statement.IsPaid ? Localize("已支付", "Paid") : Localize("待确认", "Pending");
            payrollGroups[statement].SetReadState(read: true, selected: true);
            RefreshUnreadCount();
        }

        internal static List<(string name, long salary)> PayrollLines(Statement statement)
        {
            var salaries = new List<(string name, long salary)>();
            foreach (var line in statement.Salaries)
            {
                salaries.Add((line.name, line.salary));
                if (line.seasonBonus > 0)
                    salaries.Add((line.name + Localize(" · 冠军奖", " · Title bonus"), line.seasonBonus));
            }
            return salaries;
        }

        private void ShowPayrollPage(int page)
        {
            if (showingPayroll == null)
                return;
            var salaries = PayrollLines(showingPayroll);
            int pages = (salaries.Count + PayrollPageSize - 1) / PayrollPageSize;
            if (page < 0 || page >= pages)
                return;
            payrollPage = page;
            var lines = salaries.Skip(page * PayrollPageSize).Take(PayrollPageSize).ToArray();
            for (int i = 0; i < payrollRows.Count; i++)
            {
                var row = payrollRows[i];
                row.gameObject.SetActive(i < lines.Length);
                if (i < lines.Length)
                    SetFinanceAmount(SetFinanceLine(row, lines[i].name), -lines[i].salary);
            }
            ResetFinanceMailScroll(payrollScroll);
            payrollPageNumber.text = $"{page + 1}/{pages}";
            payrollPageNumber.gameObject.SetActive(pages > 1);
            previousPayroll.gameObject.SetActive(pages > 1);
            nextPayroll.gameObject.SetActive(pages > 1);
            previousPayroll.interactable = page > 0;
            nextPayroll.interactable = page + 1 < pages;
        }

        private void CreatePayrollLetter()
        {
            payrollLetter = CreateMailPaper("Monthly Payroll Report");
            payrollScroll = CreateFinanceMailScroll(payrollLetter, "Original Content_Finance 100", monthly: true);
            payrollHeading = payrollScroll.content.Find("title/Text").GetComponent<Text>();
            var items = payrollScroll.content.Find("Items");
            var template = items.Find("item");
            foreach (var label in template.GetComponentsInChildren<Text>(true))
            {
                label.supportRichText = false;
                label.resizeTextMaxSize = label.fontSize;
                label.resizeTextMinSize = 14;
                label.resizeTextForBestFit = true;
            }
            payrollRows.Add(template);
            for (int i = 1; i < PayrollPageSize; i++)
                payrollRows.Add(Instantiate(template, items, false));
            payrollTotalRow = Instantiate(template, items, false);
            payrollTotalRow.name = "Payroll Total";
            payrollTotalRow.gameObject.SetActive(true);

            confirmPayroll = CreateFinanceMailConfirmation(payrollLetter, "Confirm Payroll", PayPayroll);
            payrollConfirmCaption = confirmPayroll.transform.GetChild(0).GetComponent<Text>();
            var footer = confirmPayroll.transform.parent;
            payrollStatus = PayrollLabel(footer, "Payroll Status", "", 20, TextAnchor.MiddleLeft,
                Vector2.zero, new Vector2(.32f, 0), new Vector2(12, 4), new Vector2(-5, 46));
            var center = new Vector2(.46f, 0);
            payrollPageNumber = PayrollLabel(footer, "Payroll Page", "", 18, TextAnchor.MiddleCenter,
                center, center, new Vector2(-29, 4), new Vector2(29, 46));
            previousPayroll = PageButton("Previous Payroll Page", "<", -54, -1);
            nextPayroll = PageButton("Next Payroll Page", ">", 54, 1);

            Button PageButton(string name, string caption, float x, int direction)
            {
                var control = LegacyOpeningBusinessView.AddButton(name, footer, sender.font, caption, center, center,
                    () => ShowPayrollPage(payrollPage + direction));
                var bounds = (RectTransform)control.transform;
                bounds.offsetMin = new Vector2(x - 21, 4);
                bounds.offsetMax = new Vector2(x + 21, 46);
                return control;
            }
        }

        private Text PayrollLabel(Transform parent, string name, string value, int size, TextAnchor alignment,
            Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(Text));
            var rect = (RectTransform)item.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            var label = item.GetComponent<Text>();
            label.font = sender.font;
            label.fontSize = size;
            label.text = value;
            label.alignment = alignment;
            label.color = new Color(0.93f, 0.96f, 1f, 1f);
            label.raycastTarget = false;
            label.supportRichText = false;
            return label;
        }

        private static string Money(long amount) => LegacyTitleGameSettings.FormatMoney(amount);
    }
}
