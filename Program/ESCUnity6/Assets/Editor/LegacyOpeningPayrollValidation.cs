using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static class LegacyOpeningPayrollValidation
    {
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        internal static void Run(Canvas canvas)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Payroll Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, gameSeed: 17729, unitySeed: 38467);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(Email.Welcome, false);
            league.Settings.SetEmailEnabled(Email.LeagueSponsorGet, false);
            league.Settings.SetEmailEnabled(Email.CupSponsorRemind, false);
            league.Settings.SetEmailAutoConfirmed(Email.Communication_Trade, true);
            league.Settings.SetEmailAutoConfirmed(Email.Communication_Train, true);
            league.ConfirmTeam();
            var firstDue = new DateTime(2017, 1, 31);
            var previousDay = firstDue.AddDays(-1);
            var legacy = Restore(league, previousDay, withoutPayroll: true);
            Check(legacy.Balance == league.InitialFunds && !Pending(legacy), "v1 save without payroll remains unchanged");

            object construction = Property(league, "Construction");
            Check((bool)Invoke(construction, "TryOrder", "BedRoom", league.OpeningDate), "construction uses the same club funds");
            long expectedBalance = league.Balance;
            long expectedPayroll = (long)Property(league, "MonthlyPayroll");
            var prefab = Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main");
            var home = Object.Instantiate(prefab, canvas.transform, false);
            try
            {
                Invoke(home, "Show", league, previousDay);
                var advancing = (IEnumerator)Invoke(home, "AdvanceToMatchDay", firstDue.AddDays(3));
                while (advancing.MoveNext()) { }

                Check((DateTime)Property(home, "CurrentDate") == firstDue && Pending(league),
                    "month-end suspends calendar advancement");
                Check(!home.TryShowMatchDay(firstDue.AddDays(3), _ => false), "required payroll must be confirmed before kickoff");
                Check(league.Balance == expectedBalance, "a pending statement does not debit funds");
                var mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>(true);
                var items = mailbox.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Original Content_Finance 100").Find("Items");
                var total = items.Find("Payroll Total/value").GetComponent<Text>();
                Check(total.text == "-$" + expectedPayroll.ToString("N0", System.Globalization.CultureInfo.InvariantCulture),
                    "mail presents the actual combined wage bill");
                var salaries = items.Cast<Transform>().Where(row => row.gameObject.activeSelf && row.name != "Payroll Total")
                    .Select(row => row.Find("value").GetComponent<Text>()).ToArray();
                Check(salaries.Length == 7, "mail lists five players and two staff");
                Canvas.ForceUpdateCanvases();
                Check(salaries.All(text => text.preferredHeight <= text.rectTransform.rect.height) && total.preferredWidth <= total.rectTransform.rect.width,
                    "the bill fits the mailbox layout");

                var pending = Restore(league, firstDue);
                Check(Pending(pending) && pending.Balance == expectedBalance, "restart restores a pending unpaid bill");
                Invoke(home, "Show", pending, firstDue);
                var payrollRow = mailbox.GetComponentsInChildren<Button>().Single(button =>
                    button.name == "emailItem" && button.transform.Find("title").GetComponent<Text>().text == "月度工资账单");
                payrollRow.onClick.Invoke();
                var pay = mailbox.GetComponentsInChildren<Button>(true).Single(button => button.name == "Confirm Payroll");
                Check(pay.isActiveAndEnabled && pay.IsInteractable(), "restored bill can be paid in the mailbox");
                pay.onClick.Invoke();
                pay.onClick.Invoke();
                Check(!Pending(pending) && pending.Balance == expectedBalance - expectedPayroll &&
                    pay.gameObject.activeSelf && !pay.IsInteractable() && pay.name == "Paid Payroll",
                    "only the first confirm pays the payroll");
                var funds = (Text)typeof(LegacyOpeningHomeView).GetField("funds", Members).GetValue(home);
                Check(funds.text == "$" + pending.Balance.ToString("N0", System.Globalization.CultureInfo.InvariantCulture),
                    "confirm updates the HUD balance");

                var paid = Restore(pending, firstDue);
                Invoke(Property(paid, "Payroll"), "ProcessDay", firstDue);
                Check(!Pending(paid) && paid.Balance == pending.Balance, "reload and reprocess the day do not charge twice");
                Check((bool)Property(Property(pending, "Construction"), "HasPendingReport") &&
                    !home.TryShowMatchDay(firstDue.AddDays(3), _ => false),
                    "paying wages does not acknowledge a separate completed project");
                var completion = mailbox.GetComponentsInChildren<Button>().Single(button =>
                    button.name == "emailItem" && button.transform.Find("title").GetComponent<Text>().text.StartsWith("设施建造完成"));
                completion.onClick.Invoke();
                Check(!(bool)Property(Property(pending, "Construction"), "HasPendingReport") &&
                    pending.Balance == paid.Balance && home.TryShowMatchDay(firstDue.AddDays(3), _ => false),
                    "reading the auto-confirmed letter releases the calendar without a second charge");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
            Debug.Log("Original month-end payroll, mailbox payment, and checkpoints validated.");
        }

        private static bool Pending(LegacyOpeningLeague league) =>
            (bool)Property(Property(league, "Payroll"), "HasPending");

        private static LegacyOpeningLeague Restore(LegacyOpeningLeague league, DateTime day, bool withoutPayroll = false)
        {
            var checkpoint = Invoke(league, "CaptureCheckpoint", day);
            var json = JsonUtility.ToJson(checkpoint);
            if (withoutPayroll)
            {
                json = json.Replace(",\"payroll\":[]", "").Replace(",\"payroll\":null", "");
                Check(!json.Contains("\"payroll\""), "fixture omits the new optional field");
            }
            var saved = JsonUtility.FromJson(json, checkpoint.GetType());
            var restored = ((LegacyOpeningLeague League, DateTime Day))Invoke(saved, "Restore");
            return restored.League;
        }

        private static object Property(object target, string name) => target.GetType().GetProperty(name, Members).GetValue(target);

        private static object Invoke(object target, string name, params object[] arguments) =>
            target.GetType().GetMethods(Members).Single(method => method.Name == name &&
                method.GetParameters().Length == arguments.Length &&
                method.GetParameters().Select(parameter => parameter.ParameterType).Zip(arguments,
                    (type, argument) => type.IsInstanceOfType(argument)).All(matches => matches)).Invoke(target, arguments);

        private static void Check(bool condition, string label)
        {
            if (!condition)
                throw new InvalidOperationException("Payroll validation failed. " + label);
        }
    }
}
