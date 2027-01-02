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
        private Button previousPayroll, nextPayroll;
        private Text payrollAmount, payrollConfirmCaption;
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
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(league.WelcomeMail.IsRead, selected: false);

            showingPayroll = statement;
            bool changed = !statement.IsRead;
            statement.IsRead = true;
            if (league.Settings.IsEmailAutoConfirmed(Email.FinanceMonthReport))
                changed |= league.Payroll.TryPay(statement);
            UpdatePayrollLetter(statement, opening: true);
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

        private void UpdatePayrollLetter(Statement statement, bool opening = false)
        {
            payrollLetter.gameObject.SetActive(true);
            payrollHeading.text = statement.Day.ToString(English ? "MMMM yyyy" : "yyyy年M月", CultureInfo.InvariantCulture) +
                Localize("工资账单", " payroll");
            payrollScroll.content.Find("information").GetComponent<Text>().text = statement.Salaries.Any(line => line.seasonBonus > 0)
                ? Localize("工资与联赛冠军奖分行列出。", "Salaries and league title bonuses are listed separately.")
                : Localize("本月选手与职员工资明细。", "Player and staff salaries for this month.");
            SetFinanceAmount(SetFinanceLine(payrollTotalRow, Localize("本月合计", "Monthly total")), -statement.Amount);
            payrollAmount.text = Localize("本月合计  ", "Monthly total  ") + Money(-statement.Amount);
            previousPayroll.GetComponentInChildren<Text>(true).text = Localize("顶部", "Top");
            nextPayroll.GetComponentInChildren<Text>(true).text = Localize("末尾", "Bottom");
            // Keep the read-only receipt visible without exposing a pending payment action.
            confirmPayroll.name = statement.IsPaid ? "Paid Payroll" : "Confirm Payroll";
            SetFinanceMailConfirmation(confirmPayroll, !statement.IsPaid);
            payrollConfirmCaption.text = statement.IsPaid ? Localize("已支付", "Paid") : Localize("确认支付", "Pay now");
            payrollStatus.text = statement.IsPaid ? Localize("已支付", "Paid") : Localize("待确认", "Pending");
            // The shared mail body must be active before its layout can measure the whole list.
            payrollGroups[statement].SetReadState(read: true, selected: true);
            if (opening)
                ShowPayrollLines(statement);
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

        private void ShowPayrollLines(Statement statement)
        {
            // UIEmailContentMonthFinance puts the whole statement in one Content_Finance list.
            var lines = PayrollLines(statement);
            while (payrollRows.Count < lines.Count)
                payrollRows.Add(Instantiate(payrollRows[0], payrollTotalRow.parent, false));
            payrollTotalRow.SetAsLastSibling();
            for (int i = 0; i < payrollRows.Count; i++)
            {
                var row = payrollRows[i];
                row.gameObject.SetActive(i < lines.Count);
                if (i < lines.Count)
                    SetFinanceAmount(SetFinanceLine(row, lines[i].name), -lines[i].salary);
            }
            ResetFinanceMailScroll(payrollScroll);
            RefreshPayrollPosition();
        }

        private void RefreshPayrollPosition()
        {
            float range = payrollScroll.content.rect.height - payrollScroll.viewport.rect.height;
            bool scrollable = range > 1;
            previousPayroll.gameObject.SetActive(scrollable);
            nextPayroll.gameObject.SetActive(scrollable);
            payrollAmount.gameObject.SetActive(scrollable);
            float top = payrollScroll.content.anchoredPosition.y;
            previousPayroll.interactable = top > .5f;
            nextPayroll.interactable = top < range - .5f;
        }

        private void CreatePayrollLetter()
        {
            payrollLetter = CreateMailPaper("Monthly Payroll Report");
            payrollScroll = CreateFinanceMailScroll(payrollLetter, "Original Content_Finance 100");
            payrollScroll.scrollSensitivity = messageScroll.scrollSensitivity;
            var bar = Instantiate(messageScroll.verticalScrollbar, payrollLetter, false);
            var track = bar.GetComponent<Image>();
            track.color = Color.clear;
            track.raycastPadding = new Vector4(-8, 0, -8, 0);
            track.enabled = true;
            payrollScroll.verticalScrollbar = bar;
            payrollScroll.verticalScrollbarVisibility = messageScroll.verticalScrollbarVisibility;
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
            payrollTotalRow = Instantiate(template, items, false);
            payrollTotalRow.name = "Payroll Total";
            payrollTotalRow.gameObject.SetActive(true);

            confirmPayroll = CreateFinanceMailConfirmation(payrollLetter, "Confirm Payroll", PayPayroll);
            payrollConfirmCaption = confirmPayroll.transform.GetChild(0).GetComponent<Text>();
            var footer = confirmPayroll.transform.parent;
            payrollStatus = PayrollLabel(footer, "Payroll Status", "", 20, TextAnchor.MiddleLeft,
                Vector2.zero, new Vector2(.17f, 0), new Vector2(12, 4), new Vector2(-5, 46));
            payrollAmount = PayrollLabel(footer, "Payroll Amount", "", 20, TextAnchor.MiddleRight,
                new Vector2(.48f, 0), new Vector2(.83f, 0), new Vector2(0, 4), new Vector2(0, 46));
            LegacyOpeningExpenseDialog.FitLine(payrollAmount, 14, 20);
            var arrows = Resources.Load<GameObject>("UI/Club/season_finance").transform;
            previousPayroll = JumpButton("Previous Payroll Page", "Btn_UILast", .25f, true);
            nextPayroll = JumpButton("Next Payroll Page", "Btn_UINext", .39f, false);
            payrollScroll.onValueChanged.AddListener(_ => RefreshPayrollPosition());

            Button JumpButton(string name, string path, float x, bool top)
            {
                var control = Instantiate(arrows.Find(path).GetComponent<Button>(), footer, false);
                control.name = name;
                var bounds = (RectTransform)control.transform;
                bounds.localScale = Vector3.one;
                bounds.anchorMin = bounds.anchorMax = new Vector2(x, .5f);
                bounds.pivot = Vector2.one * .5f;
                bounds.anchoredPosition = Vector2.zero;
                bounds.sizeDelta = new Vector2(132, 36);
                var arrow = (RectTransform)bounds.GetChild(0);
                arrow.anchoredPosition = Vector2.right * (top ? -46 : 46);
                PayrollLabel(bounds, "Label", "", 18, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one,
                    new Vector2(top ? 34 : 0, 0), new Vector2(top ? 0 : -34, 0));
                control.onClick.AddListener(() =>
                {
                    if (!control.isActiveAndEnabled || !control.IsInteractable()) return;
                    LegacyTitleSettingsView.PlayClick();
                    payrollScroll.StopMovement();
                    payrollScroll.verticalNormalizedPosition = top ? 1 : 0;
                    RefreshPayrollPosition();
                });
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
