using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Treatment = ESportsClub.Club.LegacyOpeningInjuries.Treatment;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningHealthView
    {
        private GameObject expense, roomNotice;
        private Text transaction, transactionCost, total, balance, paymentPreview;
        private Button confirm;
        private Treatment? pendingTreatment;
        private System.Action refreshExpense, refreshRoomNotice;

        private Text planLabel, dismissLabel;

        private void RefreshPayment()
        {
            var entries = league.Injuries.TreatmentHistory;
            bool built = league.Injuries.HasTreatmentRoom;
            history.gameObject.SetActive(!built || entries.Count > 1);
            var label = history.GetComponentInChildren<Text>(true);
            if (!built)
            {
                var plan = league.Construction.RehabPlan(date);
                string cost = FormatMoney(plan.Remaining);
                string finish = FormatDate(plan.Earliest);
                payment.text = Localize($"康复中心含前置 · 尚需建设费 {cost}\n连续施工最早 {finish} 完工",
                    $"Rehab incl. prerequisites · Build costs left {cost}\nEarliest finish {finish}");
                label.text = Localize("查看建设计划", "View build plan");
                return;
            }
            if (entries.Count == 0)
            {
                payment.text = Localize("尚无治疗支出。治疗不会额外加快恢复。",
                    "No treatment expenses. Treatment does not speed up recovery.");
                return;
            }
            var entry = entries[entries.Count - 1 - receiptIndex];
            label.text = receiptIndex == entries.Count - 1 ? Localize("最新一笔", "Latest") : Localize("前一笔", "Older");
            payment.text = $"{receiptIndex + 1}/{entries.Count} · {FormatDate(entry.Day)} · {TreatmentTitle(entry)}\n" +
                Localize("已支付 ", "Paid ") + FormatMoney(entry.cost) + " · " +
                Localize("当前余额 ", "Balance now ") + FormatMoney(league.Balance);
        }

        private static string TreatmentTitle(Treatment entry) =>
            !English || !entry.title.StartsWith("治疗 ", System.StringComparison.Ordinal) ? entry.title :
                entry.title == $"治疗 选手 {entry.memberId}" ? $"Treatment for player {entry.memberId}" :
                "Treatment for " + entry.title.Substring(3);

        private void OpenTreatment(int memberId)
        {
            if (pendingTreatment != null || roomNotice?.activeSelf == true ||
                league.Injuries.QuoteTreatment(memberId, date) is not { } quote)
                return;
            if (!league.Injuries.HasTreatmentRoom)
            {
                ShowNeedRoom(memberId);
                return;
            }
            if (expense == null)
                CreateExpense();

            pendingTreatment = quote;
            refreshExpense();
            transaction.text = TreatmentTitle(quote);
            total.text = transactionCost.text = LegacyTitleGameSettings.FormatMoney(-quote.cost);
            balance.text = LegacyTitleGameSettings.FormatMoney(league.Balance);
            confirm.interactable = league.CanAffordCash(quote.cost);
            string after = FormatMoney(league.Balance - quote.cost);
            string shortfall = FormatMoney(quote.cost - league.Balance);
            paymentPreview.text = (confirm.interactable
                ? Localize($"扣后余额 {after}", $"Balance after payment {after}")
                : Localize($"资金不足 · 还差 {shortfall}", $"Insufficient funds · Short by {shortfall}")) +
                Localize("\n同一次伤病只收费一次，不额外加快恢复。",
                    "\nOne payment per injury. Treatment does not speed up recovery.");
            expense.transform.SetAsLastSibling();
            expense.SetActive(true);
        }

        private void CreateExpense()
        {
            expense = LegacyOpeningCareerMenu.Instantiate(
                "UI/Club/health_treatment_expense", root, "Health Treatment Expense", font);
            var dialog = expense.transform.Find("Panel");
            var item = dialog.Find("detailMultiple/Scroll View/Viewport/Content/detailDouble");
            transaction = item.Find("name").GetComponent<Text>();
            transactionCost = item.Find("cost").GetComponent<Text>();
            transaction.supportRichText = false;
            paymentPreview = LegacyOpeningScheduleView.Label("Treatment Preview", item.parent, font, "", 19,
                new Vector2(0.03f, 0.05f), new Vector2(0.94f, 0.68f), TextAnchor.MiddleLeft);
            transaction.name = "Treatment Transaction";
            transactionCost.name = "Treatment Fee";
            total = dialog.Find("total/cost").GetComponent<Text>();
            balance = dialog.Find("current/finance").GetComponent<Text>();
            total.name = "Treatment Total";
            balance.name = "Treatment Balance";
            total.color = transactionCost.color = new Color(0.99215686f, 0.43137255f, 0.43137255f);
            confirm = LegacyOpeningCareerMenu.Bind(dialog, "btnConfirm", "Confirm Health Treatment", ConfirmTreatment);
            LegacyOpeningCareerMenu.Bind(dialog, "btnCancel", "Cancel Health Treatment", CancelTreatment);
            refreshExpense = LegacyTitleGameSettings.BindCaptions(expense);
        }

        private void ShowNeedRoom(int memberId)
        {
            if (roomNotice == null)
            {
                roomNotice = LegacyOpeningCareerMenu.Instantiate("Title/dialog", root, "Health Center Required", font);
                roomNotice.GetComponent<Image>().enabled = true;
                roomNotice.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
                var panel = roomNotice.transform.Find("Animation");
                panel.localScale = Vector3.one;
                panel.Find("title").GetComponent<Text>().text = "";
                panel.Find("content").GetComponent<Text>().text = "";
                dismissLabel = LegacyOpeningCareerMenu.Bind(panel, "btn/btnCancel", "Acknowledge Health Center Required",
                    CancelTreatment).GetComponentInChildren<Text>(true);
                planLabel = LegacyOpeningCareerMenu.Bind(panel, "btn/btnConfirm", "Review Rehab Construction",
                    () => planRehab()).GetComponentInChildren<Text>(true);
                refreshRoomNotice = LegacyTitleGameSettings.BindCaptions(roomNotice);
            }
            refreshRoomNotice();
            dismissLabel.text = Localize("返回", "Back");
            planLabel.text = Localize("查看计划", "View plan");
            var plan = league.Construction.RehabPlan(date);
            int days = league.Injuries.GetHealth(memberId).RecoveryDays;
            string rest = days == 1 ? "1 day" : $"{days} days";
            string finish = FormatDate(plan.Earliest);
            roomNotice.transform.Find("Animation/content").GetComponent<Text>().text = Localize(
                $"治疗需要康复中心，连续施工最早 {finish} 完工。\n预计休息 {days} 天恢复，治疗不额外加快恢复。\n查看计划不会扣款。",
                $"Treatment requires a rehab center. The earliest opening date is {finish}.\nAllow {rest} for rest. Treatment does not speed up recovery.\nViewing the plan is free.");
            roomNotice.transform.SetAsLastSibling();
            roomNotice.SetActive(true);
        }

        private void ConfirmTreatment()
        {
            if (pendingTreatment is not { } quote)
                return;
            if (!league.Injuries.TryTreat(quote))
            {
                confirm.interactable = false;
                paymentPreview.text = Localize("未扣款。请取消后重新查看治疗费用。",
                    "No charge. Cancel and reopen treatment to check the fee.");
                balance.text = LegacyTitleGameSettings.FormatMoney(league.Balance);
                return;
            }
            CancelTreatment();
            receiptIndex = 0;
            Refresh();
            changed();
        }

        private void CancelTreatment()
        {
            pendingTreatment = null;
            expense?.SetActive(false);
            roomNotice?.SetActive(false);
        }
    }
}
