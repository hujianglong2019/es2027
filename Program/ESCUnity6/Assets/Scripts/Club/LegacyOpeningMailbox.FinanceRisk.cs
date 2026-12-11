using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using RiskNotice = ESportsClub.Club.LegacyOpeningFinanceLedger.RiskNotice;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private const string FinanceWarning = "财政危机！";
        private const string BankruptcyTitle = "游戏结束！";
        private const string BankruptcyBody = "由于你欠债过多，本次游戏已结束。";

        private readonly Dictionary<RiskNotice, LegacyOpeningMailGroup> financeRiskGroups = new();
        private RiskNotice shownFinanceRisk;
        private RectTransform financeRiskPaper, financeRiskBody;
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
            financeRiskDescription.text = notice.ended ? BankruptcyBody :
                $"抱歉，你已陷入财政危机。若欠账到达{Money(notice.limit)}，本次游戏将结束。请尽快填补空缺。\n" +
                "Tip1:建设设施，解锁周边室可以给您带来收入\nTip2:合理转会，控制战队选手工资结构";
            SetRiskAmount(financeRiskProfit, notice.profit);
            SetRiskAmount(financeRiskOpening, notice.opening);
            SetRiskAmount(financeRiskCapital, notice.capital);
            financeRiskPaper.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(financeRiskBody);
            bool changed = league.FinanceLedger.ReadRiskNotice(notice);
            RefreshFinanceRiskConfirmation();
            if (changed)
                FinanceRiskChanged?.Invoke();
        }

        private void CreateFinanceRiskPaper()
        {
            financeRiskPaper = CreateMailPaper("Original Finance Risk Content");
            financeRiskBody = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/mail_content_finance_risk",
                financeRiskPaper, "Original Content_Finance 102", sender.font).transform;
            financeRiskDescription = financeRiskBody.Find("information").GetComponent<Text>();
            financeRiskBody.Find("title/Text").GetComponent<Text>().text = "财务状况报表";
            var items = financeRiskBody.Find("Items");
            var original = items.Find("item");
            financeRiskProfit = SetLine(original, "盈/亏");
            financeRiskOpening = SetLine(Instantiate(original, items, false), "赛季开始时的资金");
            financeRiskCapital = SetLine(Instantiate(original, items, false), "目前的资金");

            var footer = LoadSponsorPart("SponsorMailControls", financeRiskPaper);
            footer.anchorMin = Vector2.zero;
            footer.anchorMax = Vector2.right;
            footer.sizeDelta = new Vector2(0, 50);
            footer.anchoredPosition = new Vector2(0, -50.5f);
            confirmFinanceRisk = footer.GetComponentInChildren<Button>();
            confirmFinanceRisk.name = "Confirm Finance Risk Mail";
            confirmFinanceRisk.onClick.AddListener(ConfirmFinanceRisk);
        }

        private static Text SetLine(Transform line, string name)
        {
            line.Find("title").GetComponent<Text>().text = name;
            return line.Find("value").GetComponent<Text>();
        }

        private static void SetRiskAmount(Text target, long value)
        {
            target.text = Money(value);
            target.color = value > 0 ? new Color32(166, 240, 101, 255) : new Color32(253, 110, 110, 255);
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
            confirmFinanceRisk.interactable = shownFinanceRisk.Pending;
            confirmFinanceRisk.transform.GetChild(0).GetComponent<Text>().text = shownFinanceRisk.Pending ? "确认" : "已确认";
            confirmFinanceRisk.transform.GetChild(1).gameObject.SetActive(shownFinanceRisk.Pending);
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
                panel.Find("title").GetComponent<Text>().text = BankruptcyTitle;
                panel.Find("content").GetComponent<Text>().text = BankruptcyBody;
                panel.Find("btn/btnCancel").gameObject.SetActive(false);
                var confirm = LegacyOpeningCareerMenu.Bind(panel, "btn/btnConfirm", "Acknowledge Bankruptcy", () =>
                {
                    bankruptcyDialog.SetActive(false);
                    BankruptcyExitRequested?.Invoke();
                });
                ((RectTransform)confirm.transform).anchoredPosition = Vector2.zero;
            }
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
