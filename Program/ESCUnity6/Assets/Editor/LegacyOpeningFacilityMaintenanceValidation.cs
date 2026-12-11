using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningFacilityMaintenanceValidation
    {
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateFacilityMaintenance();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateFacilityMaintenance()
        {
            var league = CreateLeague();
            var due = new DateTime(league.OpeningDate.Year, 2, 15);
            var construction = RetireProperty(league, "Construction");
            var quote = InvokeRetirement(construction, "GetQuote", "TrainingRoom");
            var terms = RecruitmentField(quote, "Terms");
            int days = (int)RecruitmentField(terms, "Days");
            long fee = (long)RecruitmentField(terms, "MonthlyFee");
            Require(fee == 1024 && (bool)InvokeRetirement(construction, "TryOrder", "TrainingRoom", due.AddDays(-days)),
                "The original training room upgrade can be scheduled to finish on the fifteenth.");
            object model = RetireProperty(league, "FacilityMaintenance");
            InvokeRetirement(model, "ProcessDay", due.AddDays(-1));
            Require(MaintenanceStatements(model, due).Length == 0, "Maintenance cannot be billed early.");

            long beforeBill = league.Balance;
            var canvas = new GameObject("Facility Maintenance QA", typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                var home = Object.Instantiate(Resources.Load<GameObject>("UI/Club/game_main"), canvas.transform, false)
                    .GetComponent<LegacyOpeningHomeView>();
                Require(home != null, "The real manager home must load.");
                home.gameObject.SetActive(true);
                if (!Application.isPlaying)
                    InvokeRetirement(home, "Awake");
                SetStaffHome(home, league, due.AddDays(-1));
                InvokeRetirement(home, "CreateNavigation");
                var mailbox = TestStaffMailbox(home);
                var daily = (IEnumerator)InvokeRetirement(home, "AdvanceToMatchDay", due.AddDays(2));
                while (daily.MoveNext())
                {
                }

                Require((DateTime)RetireProperty(home, "CurrentDate") == due &&
                    (int)InvokeRetirement(construction, "GetLevel", "TrainingRoom") == 2 &&
                    (bool)RetireProperty(league, "MandatoryClubMailPending") && league.Balance == beforeBill,
                    "The actual day-advance gate must stop for the unpaid invoice after the same-day upgrade completes.");
                InvokeRetirement(model, "ProcessDay", due);
                Require(MaintenanceStatements(model, due).Length == 1,
                    "Processing the same maintenance day again must not duplicate the invoice.");

                (league, _) = Reload(league, due);
                var confirmation = due.AddDays(1);
                model = RetireProperty(league, "FacilityMaintenance");
                Require((long)RetireProperty(MaintenanceStatements(model, confirmation).Single(), "Amount") == fee,
                    "An unpaid bill must restore from the completed level recorded at issue date.");
                mailbox.Show(league, confirmation);
                OpenMaintenanceMail(mailbox);
                var body = mailbox.GetComponentsInChildren<Transform>().Single(item => item.name == "Original Content_Finance 101");
                var rows = body.Find("Items").GetComponentsInChildren<Text>().Select(label => label.text).ToArray();
                Require(body.Find("title/Text").GetComponent<Text>().text == "财政结算" &&
                    rows.Contains("训练房") && rows.Contains("总计") && !rows.Contains("基地"),
                    "The original type 101 body must itemize built rooms and exclude the base.");
                var pay = SaleButton(mailbox, "Confirm Facility Maintenance");
                Require(pay.interactable, "The original confirmation button is available for an unpaid bill.");
                pay.onClick.Invoke();
                pay.onClick.Invoke();
                Require(!pay.interactable && league.Balance == beforeBill - fee,
                    "Confirmation must debit the amount once, even if triggered twice.");

                var report = InvokeRetirement(RetireProperty(league, "FinanceLedger"), "Report", league.OpeningDate, confirmation);
                var transaction = RegionalCupItems(RetireProperty(report, "Entries")).Single(row =>
                    (string)RecruitmentField(row, "title") == "每月维护费");
                Require((DateTime)RetireProperty(transaction, "Day") == confirmation &&
                    (long)RecruitmentField(transaction, "amount") == -fee &&
                    RecruitmentField(transaction, "kind").ToString() == "Construction",
                    "The ledger must record the confirmation date in the original construction cost category.");
                (league, _) = Reload(league, confirmation);
                model = RetireProperty(league, "FacilityMaintenance");
                Require((bool)RetireProperty(MaintenanceStatements(model, confirmation).Single(), "IsPaid") &&
                    league.Balance == beforeBill - fee && !(bool)RetireProperty(model, "HasPending"),
                    "The paid bill and its cash movement must survive exactly once after reload.");

                construction = RetireProperty(league, "Construction");
                Require((bool)InvokeRetirement(construction, "TryOrder", "BedRoom", confirmation),
                    "A subsequent room can be completed before the next monthly invoice.");
                var nextMonth = due.AddMonths(1);
                InvokeRetirement(construction, "AdvanceThrough", nextMonth);
                InvokeRetirement(model, "ProcessDay", nextMonth);
                var nextBill = MaintenanceStatements(model, nextMonth).First();
                long nextFee = (long)RetireProperty(nextBill, "Amount");
                Require(nextFee > fee, "A new completed room must increase the next month's fee.");
                long beforeAuto = league.Balance;
                league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.FinanceMaintenanceFee, true);
                mailbox.Show(league, nextMonth);
                OpenMaintenanceMail(mailbox);
                Require(league.Balance == beforeAuto - nextFee && (bool)RetireProperty(nextBill, "IsPaid") &&
                    !(bool)RetireProperty(model, "HasPending"),
                    "The existing auto-confirm setting must apply to the actual type 101 mail.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }

            var old = CreateLeague();
            var legacy = InvokeRetirement(old, "CaptureCheckpoint", due);
            var ledger = RecruitmentField(legacy, "financeLedger");
            ledger.GetType().GetField("maintenance").SetValue(ledger, null);
            string json = JsonUtility.ToJson(legacy);
            var (restored, _) = ((LegacyOpeningLeague, DateTime))InvokeRetirement(
                JsonUtility.FromJson(json, legacy.GetType()), "Restore");
            var oldModel = RetireProperty(restored, "FacilityMaintenance");
            InvokeRetirement(oldModel, "ProcessDay", due.AddDays(1));
            Require(MaintenanceStatements(oldModel, due.AddDays(1)).Length == 0 && restored.Balance == old.Balance,
                "An older checkpoint cannot retroactively receive or pay a maintenance invoice.");
            restored.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.FinanceMaintenanceFee, false);
            InvokeRetirement(oldModel, "ProcessDay", due.AddMonths(1));
            Require(MaintenanceStatements(oldModel, due.AddMonths(1)).Length == 0,
                "The original disabled mail setting suppresses that month's invoice.");
            VerifyFpsMaintenance(due);
            Debug.Log("Facility maintenance validation passed for the day-15 calendar gate, built-room fees, original mail, confirmation history and old saves.");
        }

        private static void VerifyFpsMaintenance(DateTime due)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Poor);
            var identity = new LegacyOpeningLeague.ClubIdentity("FPS Maintenance QA", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, 17729, 38467);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            object model = RetireProperty(league, "FacilityMaintenance");
            InvokeRetirement(model, "ProcessDay", due);
            var statement = MaintenanceStatements(model, due).Single();
            Require((long)RetireProperty(statement, "Amount") == 512 &&
                (bool)InvokeRetirement(model, "TryPay", statement, due), "The installed opening training room has the same fee in FPS.");
            (league, _) = Reload(league, due);
            model = RetireProperty(league, "FacilityMaintenance");
            Require(league.Balance == league.InitialFunds - 512 &&
                (bool)RetireProperty(MaintenanceStatements(model, due).Single(), "IsPaid"),
                "The FPS checkpoint must restore the dated maintenance expense exactly once.");
        }

        private static object[] MaintenanceStatements(object model, DateTime date) =>
            RegionalCupItems(InvokeRetirement(model, "Visible", date)).ToArray();

        private static void OpenMaintenanceMail(LegacyOpeningMailbox mailbox)
        {
            var group = mailbox.GetComponentsInChildren<LegacyOpeningMailGroup>(true)
                .First(item => item.name == "Facility Maintenance Mail 101" && item.gameObject.activeSelf);
            InvokeRetirement(group, "Open");
        }
    }
}
