using UnityEngine;
using UnityEngine.UI;
using Treatment = ESportsClub.Club.LegacyOpeningInjuries.Treatment;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningHealthView
    {
        private GameObject expense, roomNotice;
        private Text transaction, transactionCost, total, balance;
        private Button confirm;
        private Treatment? pendingTreatment;

        private void OpenTreatment(int memberId)
        {
            if (pendingTreatment != null || roomNotice?.activeSelf == true ||
                league.Injuries.QuoteTreatment(memberId, date) is not { } quote)
                return;
            if (!league.Injuries.HasTreatmentRoom)
            {
                ShowNeedRoom();
                return;
            }
            if (expense == null)
                CreateExpense();

            pendingTreatment = quote;
            transaction.text = quote.title;
            total.text = transactionCost.text = LegacyTitleGameSettings.FormatMoney(-quote.cost);
            balance.text = LegacyTitleGameSettings.FormatMoney(league.Balance);
            confirm.interactable = league.CanAffordCash(quote.cost);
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
            transaction.name = "Treatment Transaction";
            transactionCost.name = "Treatment Fee";
            total = dialog.Find("total/cost").GetComponent<Text>();
            balance = dialog.Find("current/finance").GetComponent<Text>();
            total.name = "Treatment Total";
            balance.name = "Treatment Balance";
            total.color = transactionCost.color = new Color(0.99215686f, 0.43137255f, 0.43137255f);
            confirm = LegacyOpeningCareerMenu.Bind(dialog, "btnConfirm", "Confirm Health Treatment", ConfirmTreatment);
            LegacyOpeningCareerMenu.Bind(dialog, "btnCancel", "Cancel Health Treatment", CancelTreatment);
        }

        private void ShowNeedRoom()
        {
            if (roomNotice == null)
            {
                roomNotice = LegacyOpeningCareerMenu.Instantiate("Title/dialog", root, "Health Center Required", font);
                roomNotice.GetComponent<Image>().enabled = true;
                roomNotice.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
                var panel = roomNotice.transform.Find("Animation");
                panel.localScale = Vector3.one;
                panel.Find("title").GetComponent<Text>().text = "";
                panel.Find("content").GetComponent<Text>().text = "需要建造康复中心设施！";
                panel.Find("btn/btnCancel").gameObject.SetActive(false);
                var acknowledge = LegacyOpeningCareerMenu.Bind(panel, "btn/btnConfirm", "Acknowledge Health Center Required", CancelTreatment);
                var rect = acknowledge.GetComponent<RectTransform>();
                rect.anchoredPosition = new Vector2(0, rect.anchoredPosition.y);
            }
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
                balance.text = LegacyTitleGameSettings.FormatMoney(league.Balance);
                return;
            }
            CancelTreatment();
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
