#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Kind = ESportsClub.Club.LegacyOpeningFinanceLedger.Kind;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        // Derive a pending, multi-page statement from the test club only.
        private static void WritePendingBills(string source, string destination)
        {
            var club = JsonUtility.FromJson<LegacyOpeningSave.Checkpoint>(File.ReadAllText(source));
            ref var salary = ref club.payroll[0];
            salary.paid = salary.read = false;
            salary.salaries = salary.salaries.Concat(new[]
            {
                new LegacyOpeningPayroll.Line("Long Name – Reserve Player 01", 1234),
                new LegacyOpeningPayroll.Line("替补选手二号", 1500),
                new LegacyOpeningPayroll.Line("Alexandra Test-Coach", 1750),
                new LegacyOpeningPayroll.Line("Scout 09", 1450)
            }).ToArray();
            var due = new DateTime(salary.dueTicks);
            var book = club.financeLedger;
            book.entries = book.entries.Where(row => row.kind != Kind.Payroll).ToArray();
            book.maintenance = new[]
            {
                new LegacyOpeningFacilityMaintenance.Entry { dateTicks = new DateTime(due.Year, due.Month, 15).Ticks }
            };
            var (league, _) = club.Restore();
            var buildings = league.Construction;
            DateTime date = league.OpeningDate.AddDays(1);
            for (int step = 0; step < 24; step++)
            {
                string next = LegacyOpeningFacilityCatalog.Rooms.Select(room => room.Item1)
                    .FirstOrDefault(id => buildings.GetLevel(id) == 0 && buildings.GetQuote(id).IsAvailable);
                if (next == null)
                {
                    if (LegacyOpeningFacilityCatalog.Rooms.All(room => buildings.GetLevel(room.Item1) > 0))
                        break;
                    next = LegacyOpeningFacilityCatalog.Home;
                }
                if (!buildings.TryOrder(next, date)) break;
                date = buildings.Active.CompletionDay.AddDays(1);
                buildings.AdvanceThrough(date);
            }
            club.construction = buildings.Capture();
            club.financeLedger = league.FinanceLedger.Capture();
            File.WriteAllText(destination, JsonUtility.ToJson(club));
        }

        private IEnumerator InspectPendingBills(Action<string> press, Func<string, Button> button,
            Action<bool, string> require, Func<string, IEnumerable> capture)
        {
            var day = home.CurrentDate;
            long initial = league.Balance;
            var salary = league.Payroll.VisibleStatements(day).Single();
            var upkeep = league.FacilityMaintenance.LatestBill(day);
            require(!salary.IsPaid && salary.Salaries.Count == 9 && upkeep != null && !upkeep.IsPaid && upkeep.Amount > 0,
                "Use two pending monthly letters.");
            string Label(string name) => home.GetComponentsInChildren<Text>().Single(t => t.name == name).text;
            void CheckVisibleRows(string paperName, int count, long amount)
            {
                var scroll = GameObject.Find(paperName).GetComponent<ScrollRect>();
                var rows = scroll.content.Find("Items").Cast<RectTransform>().Where(row => row.gameObject.activeSelf).ToArray();
                require(rows.Length == count && rows.Last().Find("value").GetComponent<Text>().text ==
                    LegacyTitleGameSettings.FormatMoney(-amount), "Keep the full amount at the bottom of the page.");
                foreach (var row in rows)
                {
                    var corners = new Vector3[4];
                    row.GetWorldCorners(corners);
                    require(corners.All(c => scroll.viewport.InverseTransformPoint(c).y >= scroll.viewport.rect.yMin - 1 &&
                        scroll.viewport.InverseTransformPoint(c).y <= scroll.viewport.rect.yMax + 1),
                        $"A line of {paperName} is outside the visible page.");
                }
            }
            ClickStandalone(home.transform.Find("Money").GetComponent<Button>());
            foreach (var step in capture("Current")) yield return step;
            press("Open Payroll Bill");
            foreach (var step in capture("Payroll")) yield return step;
            CheckVisibleRows("Monthly Payroll Report", 8, salary.Amount);
            require(Label("Payroll Page") == "1/2" && button("Confirm Payroll").interactable &&
                league.Balance == initial && !salary.IsPaid, "Viewing a bill must not charge the club.");
            Button MailRow(string name) => home.GetComponentsInChildren<LegacyOpeningMailGroup>(true)
                .Single(mail => mail.name == name && mail.Row.gameObject.activeInHierarchy).Row.GetComponent<Button>();
            var salaryRow = MailRow("Monthly Payroll Mail");
            var upkeepRow = MailRow("Facility Maintenance Mail 101");
            var selected = salaryRow.GetComponent<Image>().color;
            var pending = upkeepRow.GetComponent<Image>().color;
            require(selected != pending, "Highlight the selected bill even while both payments are pending.");
            ClickStandalone(upkeepRow);
            foreach (var step in capture("SwitchUpkeep")) yield return step;
            require(salaryRow.GetComponent<Image>().color == pending && upkeepRow.GetComponent<Image>().color == selected &&
                button("Confirm Facility Maintenance").interactable, "Switch the selected pending letter.");
            ClickStandalone(salaryRow);
            foreach (var step in capture("SwitchPayroll")) yield return step;
            require(salaryRow.GetComponent<Image>().color == selected && upkeepRow.GetComponent<Image>().color == pending &&
                button("Confirm Payroll").interactable && league.Balance == initial, "Return to payroll without paying.");
            press("Next Payroll Page");
            foreach (var step in capture("PayrollBottom")) yield return step;
            CheckVisibleRows("Monthly Payroll Report", 3, salary.Amount);
            require(Label("Payroll Page") == "2/2" && !button("Next Payroll Page").interactable &&
                home.GetComponentsInChildren<Text>().Any(t => t.text == "Scout 09"), "Reach the last payroll line.");
            press("Previous Payroll Page");
            yield return null;
            press("Next Payroll Page");
            yield return null;
            press("Confirm Payroll");
            foreach (var step in capture("PayrollPaid")) yield return step;
            require(salary.IsPaid && !button("Paid Payroll").interactable && Label("Payroll Page") == "2/2" &&
                league.Balance == initial - salary.Amount, "Keep the paid page and charge the full salary once.");
            press("Close Mailbox");
            yield return null;
            press("Open Upkeep Bill");
            foreach (var step in capture("Upkeep")) yield return step;
            require(!upkeep.IsPaid && button("Confirm Facility Maintenance").interactable &&
                league.Balance == initial - salary.Amount, "Open the other invoice without paying it.");
            CheckVisibleRows("Original Facility Maintenance Content", 9, upkeep.Amount);
            var scroll = GameObject.Find("Original Facility Maintenance Content").GetComponent<ScrollRect>();
            scroll.verticalNormalizedPosition = 0;
            foreach (var step in capture("UpkeepBottom")) yield return step;
            Debug.Log($"Standalone finance: {upkeep.Lines.Count} rooms, {upkeep.Amount} upkeep, {salary.Amount} payroll.");
            var total = scroll.content.Find("Items").Cast<Transform>().Last(t => t.gameObject.activeSelf);
            require(upkeep.Lines.Count == 8 &&
                total.Find("value").GetComponent<Text>().text == LegacyTitleGameSettings.FormatMoney(-upkeep.Amount),
                "The maintenance total must include all eight completed rooms and exclude the base.");
            press("Confirm Facility Maintenance");
            foreach (var step in capture("UpkeepPaid")) yield return step;
            long settled = initial - salary.Amount - upkeep.Amount;
            require(upkeep.PaidOn == day && !button("Confirm Facility Maintenance").interactable &&
                league.Balance == settled, "Debit upkeep on the confirmation date.");
            press("Close Mailbox");
            yield return null;
            press("Open Payroll Bill");
            foreach (var step in capture("Reopen")) yield return step;
            require(!button("Paid Payroll").interactable && salary.IsRead && upkeep.IsRead && league.Balance == settled,
                "Reopened payroll must be read-only.");
            press("Close Mailbox");
            yield return null;
            press("Open Season Finance");
            foreach (var step in capture("Season")) yield return step;
            press("Previous Finance Season");
            foreach (var step in capture("Previous")) yield return step;
            require(button("Next Finance Season").interactable, "The prior season must allow returning to this year.");
            press("Next Finance Season");
            foreach (var step in capture("Latest")) yield return step;
            require(!button("Next Finance Season").interactable, "The period selector must stop at the latest season.");
            void CheckEmptyRow(string name, int index)
            {
                var item = button(name);
                require(item != null && item.transform.GetSiblingIndex() == index && !item.interactable &&
                    item.transform.Find("Cost").GetComponent<Text>().text == LegacyTitleGameSettings.FormatMoney(0),
                    $"Keep the original zero-amount row for {name}.");
            }
            CheckEmptyRow("Finance Income OtherIncome", 6);
            CheckEmptyRow("Finance Expense ContractPenalty", 5);
            CheckEmptyRow("Finance Expense OtherExpense", 6);
            var picker = button("Previous Finance Season").transform.parent.Find("Dropdown").GetComponent<Dropdown>();
            int latest = picker.value;
            ClickStandalone(picker);
            foreach (var step in capture("SeasonList")) yield return step;
            ClickStandalone(picker.transform.Find("Dropdown List").GetComponentsInChildren<Toggle>()[latest - 1]);
            for (int i = 0; i < 60 && picker.transform.Find("Dropdown List") != null; i++) yield return null;
            foreach (var step in capture("SelectPrevious")) yield return step;
            require(picker.value == latest - 1 && button("Next Finance Season").interactable,
                "The dropdown and season arrows must stay in sync.");
            press("Next Finance Season");
            yield return null;
            require(picker.value == latest, "The arrow must return the dropdown to the latest season.");
            foreach (var kind in new[] { Kind.Payroll, Kind.Construction })
            {
                press("Finance Expense " + kind);
                foreach (var step in capture(kind + "Entries")) yield return step;
                press("Finance Transaction 0 2");
                foreach (var step in capture(kind + "Receipt")) yield return step;
                require(button("Back To Season Report") != null, "Open the receipt from its ledger row.");
                if (kind == Kind.Payroll)
                {
                    press("Next Payroll Receipt Page");
                    foreach (var step in capture("PayrollReceipt2")) yield return step;
                    require(!button("Next Payroll Receipt Page").interactable &&
                        home.GetComponentsInChildren<Text>().Any(t => t.text.Contains("Scout 09")),
                        "Keep the last employee when reviewing the ledger.");
                    press("Previous Payroll Receipt Page");
                    yield return null;
                }
                press("Back To Season Report");
                yield return null;
                press("Back To Finance Overview");
                yield return null;
            }
            press("Open Current Finance");
            foreach (var step in capture("Returned")) yield return step;
            press("Close Finance");
            yield return null;
            var (again, savedDay) = (recoverySave ?? save).Load().Restore();
            var entries = again.FinanceLedger.SeasonStarts(savedDay)
                .SelectMany(start => again.FinanceLedger.Report(start, savedDay).Entries).ToArray();
            require(again.Balance == settled && savedDay == day && league.Balance == settled && !home.BlurFacility &&
                again.Payroll.VisibleStatements(day).Single().IsPaid &&
                again.FacilityMaintenance.LatestBill(day)?.PaidOn == day &&
                entries.Count(row => row.kind == Kind.Payroll && row.Day == salary.Day && row.amount == -salary.Amount) == 1 &&
                entries.Count(row => row.kind == Kind.Construction && row.Day == day && row.amount == -upkeep.Amount) == 1,
                "Reopen both payments with their original posting dates and no duplicate entries.");
        }
    }
}
#endif
