using System;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningFinanceRiskValidation
    {
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateFinanceRisk();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateFinanceRisk()
        {
            var warningLeague = CreateFinanceRiskLeague();
            var monthEnd = new DateTime(warningLeague.OpeningDate.Year, 1, 31);
            PayFinanceRiskFixture(warningLeague, monthEnd, -24000);
            var ledger = RetireProperty(warningLeague, "FinanceLedger");
            Require(warningLeague.Balance is < 0 and > -400000 && RiskNotices(ledger, monthEnd).Length == 1 &&
                (bool)RetireProperty(warningLeague, "MandatoryClubMailPending"),
                "Paying the dated payroll must produce one mandatory finance warning above the insolvency line.");
            var (restored, _) = Reload(warningLeague, monthEnd);
            ledger = RetireProperty(restored, "FinanceLedger");
            var warning = RiskNotices(ledger, monthEnd).Single();
            long limit = (long)RecruitmentField(warning, "limit");
            long opening = (long)RecruitmentField(warning, "opening");
            long profit = (long)RecruitmentField(warning, "profit");
            long capital = (long)RecruitmentField(warning, "capital");
            Require(!(bool)RecruitmentField(warning, "ended") && limit == -400000 && capital == restored.Balance &&
                opening + profit == restored.Balance,
                $"The warning must reconcile the dated payroll. Cutoff {limit}, start {opening}, result {profit}, snapshot {capital}, restored {restored.Balance}.");
            VerifyRiskMail(restored, monthEnd, bankruptcy: false);
            (restored, _) = Reload(restored, monthEnd);
            ledger = RetireProperty(restored, "FinanceLedger");
            Require((bool)RecruitmentField(RiskNotices(ledger, monthEnd).Single(), "confirmed") &&
                !(bool)RetireProperty(restored, "MandatoryClubMailPending"),
                "Confirming the original finance warning clears the calendar gate and survives a reload.");

            var debt = CreateFinanceRiskLeague();
            var nextDay = monthEnd.AddDays(1);
            PayFinanceRiskFixture(debt, monthEnd, -400000);
            ledger = RetireProperty(debt, "FinanceLedger");
            Require(debt.Balance == -400000 && RiskNotices(ledger, monthEnd).Length == 0,
                "An expensive dated payroll can reach the exact cutoff before the daily insolvency check.");
            var old = InvokeRetirement(debt, "CaptureCheckpoint", monthEnd);
            var journal = old.GetType().GetField("financeLedger").GetValue(old);
            journal.GetType().GetField("riskNotices").SetValue(journal, null);
            var json = JsonUtility.ToJson(old);
            (debt, _) = ((LegacyOpeningLeague, DateTime))InvokeRetirement(JsonUtility.FromJson(json, old.GetType()), "Restore");
            ledger = RetireProperty(debt, "FinanceLedger");
            InvokeRetirement(ledger, "CheckForBankruptcy", nextDay);
            InvokeRetirement(ledger, "CheckForBankruptcy", nextDay);
            (debt, _) = Reload(debt, nextDay);
            ledger = RetireProperty(debt, "FinanceLedger");
            var ended = RiskNotices(ledger, nextDay).Single();
            Require(debt.Balance == -400000 && (bool)RecruitmentField(ended, "ended") &&
                (DateTime)RetireProperty(ended, "Day") == nextDay && (bool)RetireProperty(debt, "MandatoryClubMailPending"),
                "The original inclusive cutoff must issue a single terminal notice that the save retains.");
            VerifyRiskMail(debt, nextDay, bankruptcy: true);
            Debug.Log("Finance risk validation passed for dated payroll posting, the original 102 notices and buttons, the inclusive cutoff and both JSON checkpoint branches.");
        }

        private static LegacyOpeningLeague CreateFinanceRiskLeague()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Poor);
            var club = new LegacyOpeningLeague.ClubIdentity("Finance Risk QA", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.ConfirmTeam();
            Require((int)RetireProperty(RetireProperty(league, "Communication"), "AvailableCredit") == 0,
                "An original poor-finance career begins at zero credit and may still advance.");
            return league;
        }

        private static void PayFinanceRiskFixture(LegacyOpeningLeague league, DateTime day, long closingBalance)
        {
            var template = RetireProperty(CreateFinanceRiskLeague(), "Payroll");
            InvokeRetirement(template, "ProcessDay", day);
            var journal = (Array)InvokeRetirement(template, "Capture");
            var entry = journal.GetValue(0);
            var lines = (Array)RecruitmentField(entry, "salaries");
            long increasedWage = league.InitialFunds - closingBalance -
                lines.Cast<object>().Skip(1).Sum(line => (long)RecruitmentField(line, "salary"));
            var first = lines.GetValue(0);
            first.GetType().GetField("salary").SetValue(first, increasedWage);
            lines.SetValue(first, 0);
            journal.SetValue(entry, 0);
            var payroll = RetireProperty(league, "Payroll");
            InvokeRetirement(payroll, "Restore", journal, day);
            var statement = RegionalCupItems(InvokeRetirement(payroll, "VisibleStatements", day)).Single();
            Require((bool)InvokeRetirement(payroll, "TryPay", statement) && league.Balance == closingBalance,
                "The actual payroll confirmation must debit the fixture's wage total.");
        }

        private static object[] RiskNotices(object ledger, DateTime date) =>
            RegionalCupItems(InvokeRetirement(ledger, "RiskNotices", date)).ToArray();

        private static void VerifyRiskMail(LegacyOpeningLeague league, DateTime date, bool bankruptcy)
        {
            var canvas = new GameObject("Finance Risk QA", typeof(Canvas), typeof(GraphicRaycaster));
            const string language = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(language);
            int savedLanguage = PlayerPrefs.GetInt(language);
            try
            {
                PlayerPrefs.SetInt(language, 0);
                var mailbox = Object.Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), canvas.transform, false);
                mailbox.gameObject.SetActive(true);
                if (!Application.isPlaying)
                    InvokeRetirement(mailbox, "Awake");
                int exits = 0;
                typeof(LegacyOpeningMailbox).GetEvent("BankruptcyExitRequested", Internal).GetAddMethod(true)
                    .Invoke(mailbox, new object[] { (Action)(() => exits++) });
                mailbox.Show(league, date);
                var paper = mailbox.GetComponentsInChildren<Transform>().Single(item => item.name == "Original Content_Finance 102");
                var settings = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyTitleGameSettings", true);
                var format = settings.GetMethod("FormatMoney", BindingFlags.Static | BindingFlags.NonPublic);
                string amount = (string)format.Invoke(null, new object[] { league.Balance, false });
                Require(paper.Find("information").GetComponent<Text>().text.Contains(bankruptcy ? "本次游戏已结束" : "财政危机") &&
                    paper.Find("Items").childCount == 3 &&
                    paper.Find("Items").GetChild(2).Find("value").GetComponent<Text>().text == amount,
                    "Original finance paper must show the notice and all three genuine ledger rows.");
                PlayerPrefs.SetInt(language, 1);
                mailbox.Show(league, date);
                InvokeRetirement(mailbox.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(group =>
                    group.name == (bankruptcy ? "Bankruptcy Mail 102" : "Finance Warning Mail 102")), "Open");
                var limit = RecruitmentField(RiskNotices(RetireProperty(league, "FinanceLedger"), date).Single(), "limit");
                Require(paper.Find("title/Text").GetComponent<Text>().text == "Finance report" &&
                    paper.Find("information").GetComponent<Text>().text.Contains(bankruptcy ? "game is over" :
                        (string)format.Invoke(null, new object[] { limit, false })) &&
                    paper.Find("Items").GetChild(2).Find("title").GetComponent<Text>().text == "Current balance" &&
                    paper.Find("Items").GetChild(2).Find("value").GetComponent<Text>().text == amount,
                    "English risk mail must show the same debt limit and balance as the statement.");
                SaleButton(mailbox, "Confirm Finance Risk Mail").onClick.Invoke();
                if (bankruptcy)
                {
                    var acknowledge = SaleButton(canvas.transform, "Acknowledge Bankruptcy");
                    Require(exits == 0 && acknowledge.isActiveAndEnabled &&
                        acknowledge.GetComponentInChildren<Text>().text == "OK" &&
                        acknowledge.transform.parent.parent.Find("title").GetComponent<Text>().text == "Game over",
                        "The original terminal notice must first show the game-over confirmation.");
                    SaleButton(canvas.transform, "Acknowledge Bankruptcy").onClick.Invoke();
                    Require(exits == 1 && (bool)RetireProperty(league, "MandatoryClubMailPending"),
                        "Confirming the modal requests the title route and the failed career stays locked.");
                }
                else
                    Require(!SaleButton(mailbox, "Confirm Finance Risk Mail").interactable,
                        "An acknowledged fiscal warning cannot be confirmed again.");
            }
            finally
            {
                if (hadLanguage) PlayerPrefs.SetInt(language, savedLanguage);
                else PlayerPrefs.DeleteKey(language);
                Object.DestroyImmediate(canvas);
            }
        }
    }
}
