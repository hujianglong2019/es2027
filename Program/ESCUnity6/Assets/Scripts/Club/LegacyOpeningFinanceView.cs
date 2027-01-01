using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Payroll = ESportsClub.Club.LegacyOpeningPayroll.Statement;
using Maintenance = ESportsClub.Club.LegacyOpeningFacilityMaintenance.Statement;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFinanceView
    {
        private readonly GameObject root;
        private readonly Action refreshCaptions;
        private readonly LegacyOpeningSeasonFinanceView season;
        private readonly Text balance, status, breakdown, totalTitle, total;
        private readonly ScrollRect costs;
        private readonly RectTransform template;
        private readonly List<RectTransform> rows = new();
        private readonly Button payrollButton, maintenanceButton;
        private Payroll payroll;
        private Maintenance maintenance;

        internal event Action<Payroll, Maintenance> BillRequested;
        internal bool IsOpen => root.activeInHierarchy;
        internal event Action SponsorCollected;
        internal event Action<LegacyOpeningPublicity.Campaign> RepeatRequested
        {
            add => season.RepeatRequested += value;
            remove => season.RepeatRequested -= value;
        }
        internal event Action<LegacyOpeningEndorsements.Receipt, int> RepeatEndorsementRequested
        {
            add => season.RepeatEndorsementRequested += value;
            remove => season.RepeatEndorsementRequested -= value;
        }
        private Action returnToPayment;
        internal event Action<LegacyOpeningLeagueResultMail.TeamSeason> TeamResultRequested
        {
            add => season.TeamResultRequested += value;
            remove => season.TeamResultRequested -= value;
        }

        internal LegacyOpeningFinanceView(Transform parent, Font font)
        {
            root = new GameObject("Current Finance", typeof(RectTransform), typeof(Image));
            var overlay = (RectTransform)root.transform;
            overlay.SetParent(parent, false);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            root.GetComponent<Image>().color = Color.clear;
            LegacyOpeningHomeView.FitPageBackdrop(root.GetComponent<Image>());

            season = new LegacyOpeningSeasonFinanceView(overlay, font, () => season.ShowCurrent(), Exit);
            season.SponsorCollected += () => SponsorCollected?.Invoke();
            var panel = season.CurrentReport;
            Text Field(string path) => panel.Find(path).GetComponent<Text>();
            balance = Field("Money/Money Text");
            status = Field("Status Text/Status Text");
            breakdown = Field("Current Monthly Cost Detail Text");
            totalTitle = Field("LossCal/Total Cost Title");
            total = Field("LossCal/Total Cost Value");
            costs = panel.Find("Scroll ViewPay").GetComponent<ScrollRect>();
            costs.scrollSensitivity = 35;
            costs.verticalScrollbar.handleRect.parent.gameObject.SetActive(true);
            template = (RectTransform)costs.content.Find("Item");
            foreach (var label in panel.GetComponentsInChildren<Text>(true))
            {
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 14;
                label.resizeTextMaxSize = 20;
                label.verticalOverflow = VerticalWrapMode.Truncate;
                label.supportRichText = false;
                label.raycastTarget = false;
            }
            // Retain the original money icon, advice background and scrolling cost template.
            // The extracted item no longer has Unity 5's custom layout group.
            Fit(status.rectTransform, .015f, .61f, .985f, .98f);
            status.alignment = TextAnchor.MiddleLeft;
            Fit((RectTransform)panel.Find("LossCal"), .023f, .008f, .98f, .072f);
            Fit(totalTitle.rectTransform, 0, 0, .67f, 1);
            Fit(total.rectTransform, .67f, 0, 1, 1);
            total.alignment = TextAnchor.MiddleRight;
            Fit((RectTransform)template.Find("Player Name Text"), .015f, 0, .45f, 1);
            var amount = template.Find("Cost").GetComponent<Text>();
            Fit(amount.rectTransform, .46f, 0, .59f, 1);
            amount.alignment = TextAnchor.MiddleRight;
            var bar = (RectTransform)template.Find("Image");
            bar.pivot = new Vector2(0, .5f);
            bar.GetComponent<Image>().raycastTarget = false;
            var source = Resources.Load<GameObject>("UI/Club/SponsorMail/SponsorMailControls")
                .GetComponentInChildren<Button>(true);
            payrollButton = BillButton("Open Payroll Bill", .012f, .494f, () => BillRequested?.Invoke(payroll, null));
            maintenanceButton = BillButton("Open Upkeep Bill", .506f, .988f, () => BillRequested?.Invoke(null, maintenance));
            refreshCaptions = BindCaptions(root);

            Button BillButton(string name, float left, float right, Action open)
            {
                var button = UnityEngine.Object.Instantiate(source, status.transform.parent, false);
                button.name = name;
                Fit((RectTransform)button.transform, left, .07f, right, .59f);
                var label = button.GetComponentInChildren<Text>(true);
                Fit(label.rectTransform, .02f, .03f, .98f, .97f);
                label.font = font;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 14;
                label.resizeTextMaxSize = 19;
                label.alignment = TextAnchor.MiddleCenter;
                label.raycastTarget = false;
                label.color = Color.white;
                button.targetGraphic.color = new Color(.25f, .35f, .46f, .9f);
                button.targetGraphic.raycastTarget = true;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() =>
                {
                    if (!button.isActiveAndEnabled || !button.IsInteractable())
                        return;
                    LegacyTitleSettingsView.PlayClick();
                    open();
                });
                return button;
            }
        }

        private static void Fit(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        internal void Show(LegacyOpeningLeague league, Color affordability, DateTime day)
        {
            returnToPayment = null;
            costs.content.anchoredPosition = Vector2.zero;
            ResumeCurrent(league, affordability, day);
        }

        internal void ResumeCurrent(LegacyOpeningLeague league, Color affordability, DateTime day)
        {
            refreshCaptions();
            season.SetCareer(league, day);
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            season.ShowCurrent();
            UpdateFunds(league, affordability, day);
        }

        internal bool LocatePayment(LegacyOpeningLeagueSponsors.Entry payment, Action resume)
        {
            return ShowPayment(season.LocatePayment(payment), resume);
        }

        internal bool LocateTeamPrize(LegacyOpeningLeagueResultMail.TeamSeason result, Action resume) =>
            ShowPayment(season.LocateTeamPrize(result), resume);

        internal bool LocateCupPayment(LegacyOpeningCupRewards.Award award, LegacyOpeningFinanceLedger.Kind kind, Action resume)
        {
            return ShowPayment(season.LocateCupPayment(award, kind), resume);
        }

        internal bool LocateCampaign(LegacyOpeningPublicity.Campaign campaign, Action resume)
        {
            return ShowPayment(season.LocateCampaign(campaign), resume);
        }

        internal bool LocateEndorsement(LegacyOpeningEndorsements.Receipt report, Action resume) =>
            ShowPayment(season.LocateEndorsement(report), resume);

        internal void ShowCampaignCharge(LegacyOpeningLeague league, Color affordability, DateTime day,
            LegacyOpeningPublicity.Campaign posted)
        {
            UpdateFunds(league, affordability, day);
            if (!season.LocateCampaign(posted))
                season.Open();
        }

        private bool ShowPayment(bool located, Action resume)
        {
            if (!located)
                return false;
            returnToPayment = resume;
            return true;
        }

        internal void ResumeTransactions(LegacyOpeningLeague league, Color affordability, DateTime day)
        {
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            UpdateFunds(league, affordability, day);
            season.ResumeTransactions();
        }

        private void Exit()
        {
            if (!IsOpen)
                return;
            var resume = returnToPayment;
            returnToPayment = null;
            Close();
            resume?.Invoke();
        }

        internal enum PayrollOutlook { NoPayroll, Tight, Fair, Good }

        // UIGameMain and UICurrentFinance both use whole months of payroll, excluding upkeep.
        internal static PayrollOutlook AssessPayroll(long funds, long wages, out long months)
        {
            months = wages > 0 ? Math.Max(0, funds / wages) : 0;
            if (wages <= 0)
                return PayrollOutlook.NoPayroll;
            return months >= 12 ? PayrollOutlook.Good : months >= 6 ? PayrollOutlook.Fair : PayrollOutlook.Tight;
        }

        internal void UpdateFunds(LegacyOpeningLeague league, Color affordability, DateTime day)
        {
            balance.text = FormatMoney(league.Balance);
            balance.color = affordability;
            long wages = league.MonthlyPayrollOn(day);
            var upkeep = league.FacilityMaintenance.EstimateOn(day);
            long monthly = wages + upkeep.Amount;
            var outlook = AssessPayroll(league.Balance, wages, out long months);
            string rating = outlook switch
            {
                PayrollOutlook.Good => Localize("资金状况良好", "Good"),
                PayrollOutlook.Fair => Localize("资金状况一般", "Fair"),
                PayrollOutlook.Tight => Localize("资金紧张", "Tight"),
                _ => Localize("暂无固定工资支出", "No payroll")
            };
            status.text = outlook == PayrollOutlook.NoPayroll ? rating :
                rating + Localize($" · 可支付 {months} 个月工资，不含维护费和奖金",
                    months == 1 ? " · 1 month of payroll, excluding upkeep and bonuses" :
                    $" · {months} months of payroll, excluding upkeep and bonuses");
            breakdown.text = Localize("每月工资 ", "Monthly salaries ") + FormatMoney(-wages);
            if (league.Reserves.Count > 0)
            {
                string reserves = FormatMoney(-league.Reserves.Sum(member => league.SalaryOn(member, day)));
                breakdown.text += Localize($"（含替补 {reserves}）", $" (incl. {reserves} for reserves)");
            }
            breakdown.text += Localize("     设施维护费 ", "     Monthly upkeep ") + FormatMoney(-upkeep.Amount);
            totalTitle.text = Localize("每月支出估算（工资与维护费）", "Estimated monthly salaries and upkeep");
            total.text = FormatMoney(-monthly);
            int index = 0;
            foreach (var member in league.AllPlayerMembers)
            {
                var player = member.Draft.PlayerIdentity;
                string role = league.Reserves.Contains(member) ? Localize("替补", "Reserve") : Localize("首发", "Starter");
                Row($"{role} · {player.Nickname} · {player.Name}", league.SalaryOn(member, day));
            }
            foreach (var coach in league.CoachesOn(day))
                Row(Localize("教练 · ", "Coach · ") + coach.Staff.Name, coach.MonthlySalary);
            foreach (var analyst in league.ObserversOn(day))
                Row(Localize("分析师 · ", "Analyst · ") + analyst.Staff.Name, analyst.MonthlySalary);
            foreach (var (id, _) in LegacyOpeningFacilityCatalog.Rooms)
            {
                int level = league.Construction.LevelOn(id, day);
                string note = !LegacyOpeningFacilityMaintenance.IsBillableRoom(id) ? Localize("免维护费", "Exempt") :
                    level == 0 ? Localize("未建造", "Not built") : Localize($"{level} 级", $"Lv. {level}");
                Row($"{LegacyOpeningFacilityCatalog.DisplayName(id)} · {note}",
                    upkeep.Lines.FirstOrDefault(line => line.RoomId == id).Cost);
            }
            for (int i = index; i < rows.Count; i++)
                rows[i].gameObject.SetActive(false);
            costs.StopMovement();
            costs.content.sizeDelta = new Vector2(0, index * 38 + 8);

            var statements = league.Payroll.VisibleStatements(day).Where(item => item.Day <= day.Date).ToArray();
            payroll = statements.FirstOrDefault(item => !item.IsPaid) ?? statements.FirstOrDefault();
            maintenance = league.FacilityMaintenance.LatestBill(day);
            string payrollTitle = payroll?.Salaries.Any(line => line.seasonBonus > 0) == true
                ? Localize("工资及冠军奖", "Pay & title bonus") : Localize("工资账单", "Payroll");
            BindBill(payrollButton, payrollTitle, Email.FinanceMonthReport,
                payroll?.Day, payroll?.Amount ?? 0, payroll?.IsPaid == true);
            BindBill(maintenanceButton, Localize("维护费账单", "Upkeep"), Email.FinanceMaintenanceFee,
                maintenance?.Day, maintenance?.Amount ?? 0, maintenance?.IsPaid == true);

            void Row(string name, long cost)
            {
                if (rows.Count == index)
                {
                    var clone = UnityEngine.Object.Instantiate(template, costs.content, false);
                    clone.name = "Monthly Cost " + index;
                    clone.anchorMin = new Vector2(0, 1);
                    clone.anchorMax = Vector2.one;
                    clone.pivot = new Vector2(.5f, 1);
                    clone.anchoredPosition = new Vector2(0, -4 - index * 38);
                    clone.sizeDelta = new Vector2(0, 38);
                    rows.Add(clone);
                }
                var row = rows[index++];
                row.gameObject.SetActive(true);
                row.Find("Player Name Text").GetComponent<Text>().text = name;
                row.Find("Cost").GetComponent<Text>().text = FormatMoney(-cost);
                float share = monthly > 0 ? (float)cost / monthly : 0;
                Fit((RectTransform)row.Find("Image"), .61f, .21f, .61f + .38f * share, .79f);
            }

            void BindBill(Button button, string title, Email type, DateTime? issued, long amount, bool paid)
            {
                button.interactable = issued.HasValue;
                var caption = button.GetComponentInChildren<Text>(true);
                if (issued is not DateTime date)
                {
                    caption.text = title + (league.Settings.IsEmailEnabled(type)
                        ? Localize(" · 暂无账单", " · No recent bill") : Localize(" · 邮件已关闭", " · Mail disabled"));
                    return;
                }
                string action = paid ? Localize("已付 · 查看回单", "Paid · View receipt") :
                    league.Settings.IsEmailAutoConfirmed(type) ? Localize("打开并支付", "Open & pay") :
                    Localize("待付 · 查看账单", "Unpaid · Review bill");
                caption.text = $"{title} · {FormatDate(date)} · {FormatMoney(-amount)}\n{action}";
            }
        }

        internal void Close()
        {
            season.ClosePrizeClub();
            root.SetActive(false);
        }
    }
}
