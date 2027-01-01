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
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.ClubFacilityRomeLevelUp, true);
            var due = new DateTime(league.OpeningDate.Year, 2, 15);
            var construction = RetireProperty(league, "Construction");
            var quote = InvokeRetirement(construction, "GetQuote", "TrainingRoom");
            var terms = RecruitmentField(quote, "Terms");
            int days = (int)RecruitmentField(terms, "Days");
            long fee = (long)RecruitmentField(terms, "MonthlyFee");
            long price = (long)RecruitmentField(terms, "Price");
            long opening = league.Balance;
            Require(fee == 1024 && days == 7, "The original training room upgrade takes seven days.");
            object model = RetireProperty(league, "FacilityMaintenance");
            var late = ((DateTime Day, long Amount))InvokeRetirement(model, "Forecast", due.AddDays(1 - days), quote);
            Require(late.Day == due && late.Amount == 512, "Completion on the sixteenth cannot increase this month's bill.");
            InvokeRetirement(model, "ProcessDay", due.AddDays(-1));
            Require(MaintenanceStatements(model, due).Length == 0, "Maintenance cannot be billed early.");

            long beforeBill = opening - price;
            var canvas = new GameObject("Facility Maintenance QA", typeof(Canvas), typeof(GraphicRaycaster));
            const string language = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(language);
            int savedLanguage = PlayerPrefs.GetInt(language);
            bool hadCurrency = PlayerPrefs.HasKey("currency");
            int currency = PlayerPrefs.GetInt("currency");
            try
            {
                PlayerPrefs.SetInt(language, 0);
                PlayerPrefs.SetInt("currency", 0);
                var home = Object.Instantiate(Resources.Load<GameObject>("UI/Club/game_main"), canvas.transform, false)
                    .GetComponent<LegacyOpeningHomeView>();
                Require(home != null, "The real manager home must load.");
                home.gameObject.SetActive(true);
                if (!Application.isPlaying)
                    InvokeRetirement(home, "Awake");
                SetStaffHome(home, league, due.AddDays(-days));
                typeof(LegacyOpeningHomeView).GetField("isFixtureFinished", Internal).SetValue(home,
                    new Predicate<LegacyOpeningLeague.PlayerFixture>(_ => false));
                InvokeRetirement(home, "CreateNavigation");
                var mailbox = TestStaffMailbox(home);
                var facilityEvent = typeof(LegacyOpeningMailbox).GetEvent("FacilityRequested", Internal);
                var openFacility = typeof(LegacyOpeningHomeView).GetMethod("OpenFacility", Internal);
                facilityEvent.GetAddMethod(true).Invoke(mailbox, new object[]
                {
                    Delegate.CreateDelegate(facilityEvent.EventHandlerType, home, openFacility)
                });
                InvokeRetirement(home, "OpenFacility");
                var card = home.transform.Find("Facility Management/Facility Details");
                Text ForecastLabel() => card.Find("Upkeep Forecast").GetComponent<Text>();
                void ClickFacility(string name) => SaleButton(card, name).onClick.Invoke();
                ClickFacility("Room TrainingRoom");
            ClickFacility("BtnLevelUp");
            Require(ForecastLabel().text.Contains("$1,024") && league.Balance == opening &&
                MaintenanceStatements(model, due).Length == 0, "Same-day completion belongs in the preview only.");
            ClickFacility("Cancel Construction Quote");
            Require(ForecastLabel().text.Contains("$512") && league.Balance == opening &&
                !card.Find("Facility Quote").gameObject.activeSelf, "Cancel must drop the proposed room level.");
            ClickFacility("BtnLevelUp");
            var confirm = SaleButton(card, "Confirm Construction");
                confirm.onClick.Invoke();
                confirm.onClick.Invoke();
                Require(league.Balance == beforeBill && ForecastLabel().text.Contains("$1,024"),
                    "The active project must still be forecast after a single debit.");
                ClickFacility("Close Facility");
                SetStaffHome(home, league, due.AddDays(-1));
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
                ((Dropdown)ReadRegionalCup(mailbox, "category")).value = 9;
                SaleButton(mailbox, "Manage Completed Facility").onClick.Invoke();
                Require(card.gameObject.activeInHierarchy && !mailbox.gameObject.activeSelf &&
                    ForecastLabel().text.Contains("$1,024") && league.Balance == beforeBill,
                    "Completion mail leads back to the new level without paying the pending bill.");
                ClickFacility("Close Facility");

                (league, _) = Reload(league, due);
                var confirmation = due.AddDays(1);
                model = RetireProperty(league, "FacilityMaintenance");
                Require((long)RetireProperty(MaintenanceStatements(model, confirmation).Single(), "Amount") == fee,
                    "An unpaid bill must restore from the completed level recorded at issue date.");
                SetStaffHome(home, league, confirmation);
                InvokeRetirement(home, "OpenFacility");
                Require(SaleButton(card, "Open Maintenance Bill").GetComponentInChildren<Text>().text.Contains("待付"),
                    "A restored unpaid invoice remains actionable from construction.");
                ClickFacility("Open Maintenance Bill");
                var body = mailbox.GetComponentsInChildren<Transform>().Single(item => item.name == "Original Content_Finance 101");
                var rows = body.Find("Items").GetComponentsInChildren<Text>().Select(label => label.text).ToArray();
                Require(body.Find("title/Text").GetComponent<Text>().text == "财政结算" &&
                    rows.Contains("训练房") && rows.Contains("总计") && !rows.Contains("基地"),
                    "The original type 101 body must itemize built rooms and exclude the base.");
                PlayerPrefs.SetInt(language, 1);
                InvokeRetirement(home, "OpenFacility");
                Require(ForecastLabel().text.Contains("Est. upkeep") &&
                    SaleButton(card, "Open Maintenance Bill").GetComponentInChildren<Text>().text.Contains("Bill due"),
                    "The reused facilities view must reflect the active language.");
                ClickFacility("Open Maintenance Bill");
                var english = body.Find("Items").GetComponentsInChildren<Text>().Select(label => label.text).ToArray();
                Require(body.Find("title/Text").GetComponent<Text>().text == "Finance report" &&
                    english.Contains("Training room") && english.Contains("Total") && !english.Contains("Base") &&
                    league.Balance == beforeBill, "Reopening translated upkeep must preserve the unpaid room breakdown.");
                var pay = SaleButton(mailbox, "Confirm Facility Maintenance");
                Require(pay.interactable, "The original confirmation button is available for an unpaid bill.");
                pay.onClick.Invoke();
                pay.onClick.Invoke();
                Require(!pay.interactable && league.Balance == beforeBill - fee &&
                    body.Find("information").GetComponent<Text>().text.Contains("Paid "),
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
                SetStaffHome(home, league, confirmation);
                InvokeRetirement(home, "OpenFacility");
                Require(SaleButton(card, "Open Maintenance Bill").GetComponentInChildren<Text>().text.Contains("Paid bill"),
                    "The paid invoice must reopen as a receipt.");
                ClickFacility("Open Maintenance Bill");
                Require(!SaleButton(mailbox, "Confirm Facility Maintenance").interactable && league.Balance == beforeBill - fee,
                    "Opening a paid invoice cannot charge the club again.");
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
                SetStaffHome(home, league, nextMonth);
                InvokeRetirement(home, "OpenFacility");
                Require(SaleButton(card, "Open Maintenance Bill").GetComponentInChildren<Text>().text.Contains("Open & pay"),
                    "Opening the bill with auto-confirm enabled must disclose the immediate payment.");
                ClickFacility("Open Maintenance Bill");
                Require(league.Balance == beforeAuto - nextFee && (bool)RetireProperty(nextBill, "IsPaid") &&
                    !(bool)RetireProperty(model, "HasPending"),
                    "The existing auto-confirm setting must apply to the actual type 101 mail.");
                VerifyMaintenanceReceipt(canvas.transform, league, nextMonth, beforeAuto - nextFee);
                VerifyRehabConstructionPlan(canvas.transform);
                VerifyConstructionFunding(home);
            }
            finally
            {
                if (hadLanguage) PlayerPrefs.SetInt(language, savedLanguage);
                else PlayerPrefs.DeleteKey(language);
                if (hadCurrency) PlayerPrefs.SetInt("currency", currency);
                else PlayerPrefs.DeleteKey("currency");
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
            Require(InvokeRetirement(oldModel, "Forecast", due, null) == null, "Blocked billing must not promise a future invoice.");
            InvokeRetirement(oldModel, "ProcessDay", due.AddMonths(1));
            Require(MaintenanceStatements(oldModel, due.AddMonths(1)).Length == 0,
                "The original disabled mail setting suppresses that month's invoice.");
            VerifyFpsMaintenance(due);
            Debug.Log("Facility maintenance validation passed for the day-15 calendar gate, built-room fees, original mail, confirmation history and old saves.");
        }

        private static void VerifyConstructionFunding(LegacyOpeningHomeView home)
        {
            var league = CreateLeague();
            var day = league.OpeningDate;
            var model = RetireProperty(league, "Construction");
            var quote = InvokeRetirement(model, "GetQuote", "BedRoom");
            long price = (long)RecruitmentField(RecruitmentField(quote, "Terms"), "Price");
            void ChangeFunds(long debit, long credit) =>
                Require((bool)InvokeRetirement(league, "TryPostDiplomacyCash", day, "Validation", debit, credit),
                    "Adjust the disposable club's balance using the ledger.");
            void Click(string name) => SaleButton(home, name).onClick.Invoke();
            InvokeRetirement(home, "CloseFacility");
            SetStaffHome(home, league, day);
            InvokeRetirement(home, "OpenFacility");
            Click("Room BedRoom");
            Click("BtnBuild");
            var confirm = SaleButton(home, "Confirm Construction");
            Require(confirm.IsInteractable(), "The bedroom can be built before the balance changes.");
            ChangeFunds(league.Balance - price + 1, 0);
            confirm.onClick.Invoke();
            confirm.onClick.Invoke();
            var changed = InvokeRetirement(model, "GetQuote", "BedRoom");
            Require(!confirm.IsInteractable() && (bool)RecruitmentField(changed, "CanReview") &&
                !(bool)RetireProperty(changed, "IsAvailable") && RetireProperty(model, "Active") == null &&
                league.Balance == price - 1 && home.GetComponentsInChildren<Text>().Single(t => t.name == "Construction Balance")
                    .text.Contains("Short by $1"), "A stale invoice must show the shortfall without ordering.");
            Click("Cancel Construction Quote");
            Require(SaleButton(home, "BtnBuild").IsInteractable(), "A shortfall cannot hide a valid construction quote.");
            Click("BtnBuild");
            Require(!confirm.IsInteractable(), "Reopening an unfunded building cannot enable payment.");
            Click("Cancel Construction Quote");
            ChangeFunds(0, 1);
            Click("BtnBuild");
            Require(confirm.IsInteractable(), "The exact construction price is sufficient.");
            confirm.onClick.Invoke();
            confirm.onClick.Invoke();
            Require(league.Balance == 0 && RetireProperty(model, "Active") != null && !confirm.gameObject.activeInHierarchy,
                "An exactly funded project debits once and closes the invoice.");
            Click("Close Facility");
        }

        private static void VerifyRehabConstructionPlan(Transform parent)
        {
            var league = CreateLeague();
            var day = league.OpeningDate;
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), parent, false);
            home.gameObject.SetActive(true);
            if (!Application.isPlaying)
                InvokeRetirement(home, "Awake");
            void Click(string name) => SaleButton(home, name).onClick.Invoke();
            (string Next, long Remaining, DateTime Earliest) Plan() =>
                ((string, long, DateTime))InvokeRetirement(RetireProperty(league, "Construction"), "RehabPlan", day);
            var initial = Plan();
            long opening = league.Balance;
            OpenHealthTreatmentFixture(home, league, day);
            Click("Health Records Or Plan");
            Require(home.GetComponentsInChildren<Text>().Single(t => t.name == "Facility Status").text
                .Contains("Rehab incl. prerequisites"), "The health shortcut must open an English quote with the combined estimate.");
            Click("Cancel Construction Quote");
            Require(league.Balance == opening && Plan() == initial, "Preview and cancel must neither order nor charge.");

            for (int step = 0; step < 7; step++)
            {
                var before = Plan();
                Click("Plan Rehab Center");
                var confirm = SaleButton(home, "Confirm Construction");
                confirm.onClick.Invoke();
                confirm.onClick.Invoke();
                var model = RetireProperty(league, "Construction");
                var project = RetireProperty(model, "Active");
                var quote = RecruitmentField(project, "Quote");
                long price = (long)RecruitmentField(RecruitmentField(quote, "Terms"), "Price");
                Require((string)RecruitmentField(quote, "RoomId") == before.Next &&
                    Plan().Remaining == before.Remaining - price && Plan().Earliest == initial.Earliest &&
                    league.Balance == opening - initial.Remaining + Plan().Remaining,
                    "A confirmed prerequisite must be charged once and excluded from remaining costs.");
                Click("Close Facility");
                if (step == 0)
                {
                    var paid = Plan();
                    (league, _) = Reload(league, day);
                    model = RetireProperty(league, "Construction");
                    project = RetireProperty(model, "Active");
                    Require(Plan() == paid && league.Balance == opening - price, "Reload must preserve the active paid order.");
                }
                SetStaffHome(home, league, day);
                InvokeRetirement(home, "OpenFacility");
                Click("Plan Rehab Center");
                Require(TreatmentButton(home, "Confirm Construction") == null,
                    "The plan cannot place a second order while work is in progress.");
                Click("Close Facility");
                day = (DateTime)RecruitmentField(project, "CompletionDay");
                InvokeRetirement(model, "AdvanceThrough", day);
                SetStaffHome(home, league, day);
                InvokeRetirement(home, "OpenFacility");
            }
            Require(day == initial.Earliest && Plan().Remaining == 0 && Plan().Next == null &&
                TreatmentButton(home, "Plan Rehab Center") == null && league.Balance == opening - initial.Remaining,
                "Consecutive prerequisites must finish on the estimated day for exactly the estimated price.");
            Click("Open Club Health");
            Require((bool)RetireProperty(RetireProperty(league, "Injuries"), "HasTreatmentRoom") &&
                TreatmentButton(home, "Health Records Or Plan") == null, "Completion must unlock treatment without creating a payment.");
        }

        private static void VerifyFpsMaintenance(DateTime due)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Poor);
            var identity = new LegacyOpeningLeague.ClubIdentity("FPS Maintenance QA", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, 17729, 38467);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            object model = RetireProperty(league, "FacilityMaintenance");
            var estimate = ((DateTime Day, long Amount))InvokeRetirement(model, "Forecast", due.AddDays(-1), null);
            Require(estimate.Day == due && estimate.Amount == 512, "FPS forecasts must exclude base costs.");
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

        private static void VerifyMaintenanceReceipt(Transform parent, LegacyOpeningLeague league, DateTime day, long balance)
        {
            var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningSeasonFinanceView", true);
            var view = Activator.CreateInstance(type, Internal, null, new object[]
            {
                parent, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), (Action)(() => { }), (Action)(() => { })
            }, null);
            InvokeRetirement(view, "SetCareer", league, day);
            InvokeRetirement(view, "Open");
            parent.GetComponentsInChildren<Button>().Single(button => button.name == "Finance Expense Construction").onClick.Invoke();
            var panel = parent.Find("Finance Center/Season Finance");
            Text Label(string name) => panel.GetComponentsInChildren<Text>().Single(text => text.name == name);
            var links = panel.GetComponentsInChildren<Button>().Where(button => button.enabled &&
                button.name.StartsWith("Finance Transaction ", StringComparison.Ordinal) &&
                button.GetComponent<Text>().text == "Monthly maintenance  >").ToArray();
            Require(links.Length == 2, "Both issued bills must link to the matching debit.");
            int withBedroom = 0;
            foreach (var link in links)
            {
                link.onClick.Invoke();
                var rows = panel.GetComponentsInChildren<Transform>().Where(row =>
                    row.name.StartsWith("Maintenance Receipt Line ", StringComparison.Ordinal)).ToArray();
                var lines = rows.Select(row => row.Find("title").GetComponent<Text>().text).ToArray();
                Require(lines.Contains("Training room · Lv. 2") && !lines.Any(line => line.Contains("Base")) &&
                    rows.All(row => row.Find("value").GetComponent<Text>().text.StartsWith("-", StringComparison.Ordinal)) &&
                    Label("League Receipt Heading").text.Contains("Paid "), "Use the levels at issue, excluding the base.");
                if (lines.Any(line => line.Contains("Rest room")))
                    withBedroom++;
                SaleButton(panel, "Back To Season Report").onClick.Invoke();
            }
            Require(withBedroom == 1 && league.Balance == balance, "Later rooms must not change the first bill or reapply payment.");
        }
    }
}
