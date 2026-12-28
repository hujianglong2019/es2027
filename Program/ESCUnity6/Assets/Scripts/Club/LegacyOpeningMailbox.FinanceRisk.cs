using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using RiskNotice = ESportsClub.Club.LegacyOpeningFinanceLedger.RiskNotice;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private static string FinanceWarning => Localize("财政危机！", "Financial warning");
        private static string BankruptcyTitle => Localize("游戏结束！", "Game over");
        private static string BankruptcyBody => Localize("由于你欠债过多，本次游戏已结束。",
            "Your club has reached the debt limit. This game is over.");

        private readonly Dictionary<RiskNotice, LegacyOpeningMailGroup> financeRiskGroups = new();
        private RiskNotice shownFinanceRisk;
        private RectTransform financeRiskPaper;
        private ScrollRect financeRiskScroll;
        private Text financeRiskDescription, financeRiskProfit, financeRiskOpening, financeRiskCapital;
        private Button confirmFinanceRisk;
        private GameObject bankruptcyDialog;

        internal event Action FinanceRiskChanged;
        internal event Action BankruptcyExitRequested;

        private void RefreshFinanceRiskGroups()
        {
            foreach (var group in financeRiskGroups.Values)
                group.gameObject.SetActive(false);
            if (category.value is not (0 or FinanceCategory))
                return;

            foreach (var notice in league.FinanceLedger.RiskNotices(currentDate))
            {
                if (!financeRiskGroups.TryGetValue(notice, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = notice.ended ? "Bankruptcy Mail 102" : "Finance Warning Mail 102";
                    var row = (RectTransform)group.transform;
                    row.anchorMin = row.anchorMax = row.pivot = Vector2.up;
                    group.Initialize("财政", () => OpenFinanceRisk(notice));
                    financeRiskGroups.Add(notice, group);
                }

                string date = notice.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate - notice.Day).Days);
                group.gameObject.SetActive(true);
                group.Show(true, date, notice.ended ? BankruptcyTitle : FinanceWarning, SecretaryName, SecretaryPortrait);
                group.SetReadState(notice.read, selected: false);
            }
        }

        private void OpenFinanceRisk(RiskNotice notice)
        {
            var group = financeRiskGroups[notice];
            PrepareRetirementMail(group);
            if (financeRiskPaper == null)
                CreateFinanceRiskPaper();
            shownFinanceRisk = notice;
            RefreshFinanceMailTitle(financeRiskScroll);
            financeRiskProfit.transform.parent.Find("title").GetComponent<Text>().text = Localize("盈/亏", "Profit/loss");
            financeRiskOpening.transform.parent.Find("title").GetComponent<Text>().text = Localize("赛季开始时的资金", "Opening balance");
            financeRiskCapital.transform.parent.Find("title").GetComponent<Text>().text = Localize("目前的资金", "Current balance");
            financeRiskDescription.text = notice.ended ? BankruptcyBody : Localize(
                $"抱歉，你已陷入财政危机。若欠账到达{Money(notice.limit)}，本次游戏将结束。请尽快填补空缺。\n" +
                "Tip1:建设设施，解锁周边室可以给您带来收入\nTip2:合理转会，控制战队选手工资结构",
                $"Your club is in debt. The game ends if your balance reaches {Money(notice.limit)}.\n" +
                "Unlock the merchandise room for more income. Use transfers to keep payroll under control.");
            SetFinanceAmount(financeRiskProfit, notice.profit);
            SetFinanceAmount(financeRiskOpening, notice.opening);
            SetFinanceAmount(financeRiskCapital, notice.capital);
            financeRiskPaper.gameObject.SetActive(true);
            ResetFinanceMailScroll(financeRiskScroll);
            bool changed = league.FinanceLedger.ReadRiskNotice(notice);
            RefreshFinanceRiskConfirmation();
            if (changed)
                FinanceRiskChanged?.Invoke();
        }

        private void CreateFinanceRiskPaper()
        {
            financeRiskPaper = CreateMailPaper("Original Finance Risk Content");
            financeRiskScroll = CreateFinanceMailScroll(financeRiskPaper, "Original Content_Finance 102");
            financeRiskDescription = financeRiskScroll.content.Find("information").GetComponent<Text>();
            var items = financeRiskScroll.content.Find("Items");
            var original = items.Find("item");
            financeRiskProfit = SetFinanceLine(original, "盈/亏");
            financeRiskOpening = SetFinanceLine(Instantiate(original, items, false), "赛季开始时的资金");
            financeRiskCapital = SetFinanceLine(Instantiate(original, items, false), "目前的资金");
            confirmFinanceRisk = CreateFinanceMailConfirmation(financeRiskPaper, "Confirm Finance Risk Mail", ConfirmFinanceRisk);
        }

        private void ConfirmFinanceRisk()
        {
            if (shownFinanceRisk == null)
                return;
            if (shownFinanceRisk.ended)
                ShowBankruptcyDialog();
            else if (league.FinanceLedger.ConfirmRiskWarning(shownFinanceRisk))
            {
                RefreshFinanceRiskConfirmation();
                FinanceRiskChanged?.Invoke();
            }
        }

        private void RefreshFinanceRiskConfirmation()
        {
            SetFinanceMailConfirmation(confirmFinanceRisk, shownFinanceRisk.Pending);
            financeRiskGroups[shownFinanceRisk].SetReadState(read: true, selected: true);
            RefreshUnreadCount();
        }

        private void ShowBankruptcyDialog()
        {
            if (bankruptcyDialog == null)
            {
                bankruptcyDialog = LegacyOpeningCareerMenu.Instantiate("Title/dialog", transform.parent,
                    "Original Bankruptcy Dialog", sender.font);
                bankruptcyDialog.GetComponent<Image>().enabled = true;
                bankruptcyDialog.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
                var panel = bankruptcyDialog.transform.Find("Animation");
                panel.Find("btn/btnCancel").gameObject.SetActive(false);
                var confirm = LegacyOpeningCareerMenu.Bind(panel, "btn/btnConfirm", "Acknowledge Bankruptcy", () =>
                {
                    bankruptcyDialog.SetActive(false);
                    BankruptcyExitRequested?.Invoke();
                });
                ((RectTransform)confirm.transform).anchoredPosition = Vector2.zero;
            }
            var dialog = bankruptcyDialog.transform.Find("Animation");
            dialog.Find("title").GetComponent<Text>().text = BankruptcyTitle;
            dialog.Find("content").GetComponent<Text>().text = BankruptcyBody;
            dialog.Find("btn/Acknowledge Bankruptcy").GetComponentInChildren<Text>(true).text = Localize("确定", "OK");
            bankruptcyDialog.transform.SetAsLastSibling();
            bankruptcyDialog.SetActive(true);
        }

        private void HideFinanceRisk()
        {
            shownFinanceRisk = null;
            financeRiskPaper?.gameObject.SetActive(false);
        }
    }
}
