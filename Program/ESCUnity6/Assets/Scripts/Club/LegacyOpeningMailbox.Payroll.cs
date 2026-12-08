using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Statement = ESportsClub.Club.LegacyOpeningPayroll.Statement;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private const int FinanceCategory = 8;

        private readonly Dictionary<Statement, LegacyOpeningMailGroup> payrollGroups = new();
        private RectTransform payrollLetter;
        private Text payrollHeading, payrollNames, payrollAmounts, payrollTotal, payrollStatus;
        private Button confirmPayroll;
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
                group.Show(true, date, "月度工资账单", LegacyOpeningLeague.WelcomeLetter.Sender);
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
            HideTrainingReport();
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
            payrollHeading.text = FormattableString.Invariant($"{statement.Day:yyyy年M月}工资账单");
            payrollNames.text = string.Join("\n", statement.Salaries.Select(line => line.name));
            payrollAmounts.text = string.Join("\n", statement.Salaries.Select(line => Money(line.salary)));
            payrollNames.fontSize = payrollAmounts.fontSize = statement.Salaries.Count <= 7 ? 21 : 15;
            payrollTotal.text = Money(statement.Amount);
            payrollStatus.text = statement.IsPaid ? "已支付" : "待确认";
            confirmPayroll.gameObject.SetActive(!statement.IsPaid);
            payrollGroups[statement].SetReadState(read: true, selected: true);
            RefreshUnreadCount();
        }

        private void CreatePayrollLetter()
        {
            var original = (RectTransform)message.transform;
            var panel = new GameObject("Monthly Payroll Report", typeof(RectTransform), typeof(Image));
            payrollLetter = (RectTransform)panel.transform;
            payrollLetter.SetParent(original.parent, false);
            payrollLetter.anchorMin = original.anchorMin;
            payrollLetter.anchorMax = original.anchorMax;
            payrollLetter.pivot = original.pivot;
            payrollLetter.sizeDelta = original.sizeDelta;
            payrollLetter.anchoredPosition = original.anchoredPosition;
            panel.GetComponent<Image>().color = new Color(0.10f, 0.16f, 0.24f, 0.98f);

            payrollHeading = PayrollLabel(payrollLetter, "Payroll Title", "", 26, TextAnchor.MiddleLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -59), new Vector2(-155, -10));
            PayrollLabel(payrollLetter, "Payroll Sender", "秘书", 18, TextAnchor.MiddleRight,
                Vector2.one, Vector2.one, new Vector2(-145, -59), new Vector2(-26, -10));
            payrollNames = PayrollLabel(payrollLetter, "Payroll Staff", "", 21, TextAnchor.UpperLeft,
                new Vector2(0, 0), new Vector2(0.7f, 1), new Vector2(26, 108), new Vector2(-12, -68));
            payrollAmounts = PayrollLabel(payrollLetter, "Payroll Salaries", "", 21, TextAnchor.UpperRight,
                new Vector2(0.7f, 0), Vector2.one, new Vector2(0, 108), new Vector2(-26, -68));
            payrollNames.lineSpacing = payrollAmounts.lineSpacing = 1.35f;
            PayrollLabel(payrollLetter, "Payroll Total Label", "应付合计", 22, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.right, new Vector2(26, 56), new Vector2(-155, 101));
            payrollTotal = PayrollLabel(payrollLetter, "Payroll Total", "", 22, TextAnchor.MiddleRight,
                Vector2.right, Vector2.right, new Vector2(-155, 56), new Vector2(-26, 101));
            payrollStatus = PayrollLabel(payrollLetter, "Payroll Status", "", 20, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.right, new Vector2(26, 10), new Vector2(-170, 52));

            var button = new GameObject("Confirm Payroll", typeof(RectTransform), typeof(Image), typeof(Button));
            var rect = (RectTransform)button.transform;
            rect.SetParent(payrollLetter, false);
            rect.anchorMin = rect.anchorMax = Vector2.right;
            rect.offsetMin = new Vector2(-152, 10);
            rect.offsetMax = new Vector2(-26, 52);
            var background = button.GetComponent<Image>();
            background.color = new Color(0.14f, 0.39f, 0.44f);
            confirmPayroll = button.GetComponent<Button>();
            confirmPayroll.targetGraphic = background;
            confirmPayroll.onClick.AddListener(PayPayroll);
            PayrollLabel(rect, "Confirm Payroll Label", "确认支付", 20, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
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

        private static string Money(long amount) => "$" + amount.ToString("N0", CultureInfo.InvariantCulture);
    }
}
