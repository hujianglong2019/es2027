#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Kind = ESportsClub.Club.LegacyOpeningFinanceLedger.Kind;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        // Project the report date only. The test must not simulate a month or alter the save.
        internal void InspectFinanceOn(DateTime asOf) => finance.Show(league, FundsColor(league), asOf);
    }

    public sealed partial class LegacyOpeningPreview
    {
        private static void CheckFinanceSurface(Func<string, Button> button, Action<bool, string> require, bool receipt)
        {
            var tab = button("Open Season Finance");
            var frame = tab.transform.parent.parent;
            var journal = frame.Find("Season Finance/Finance Journal");
            var paper = frame.Find("Season Finance/League Finance Receipt");
            require(frame.name == "Finance Center" && frame.Find("Bg").gameObject.activeInHierarchy &&
                frame.Find("Title").GetComponent<Image>().sprite != null && !tab.IsInteractable() &&
                button("Open Current Finance").IsInteractable() && button("Close Finance").IsInteractable() &&
                !frame.Find("Season Report").gameObject.activeInHierarchy &&
                journal.gameObject.activeInHierarchy != receipt && paper.gameObject.activeInHierarchy == receipt,
                "The ledger and receipts must remain inside the original UICenter, with one visible body and a working exit.");
            if (!receipt) return;
            var back = button("Back To Season Report");
            var card = paper.Find("Receipt Paper/Signed Finance Contract");
            if (card.gameObject.activeInHierarchy)
                require(!card.GetComponent<Button>().enabled && card.Find("product/icon").GetComponent<Image>().sprite != null &&
                    card.Find("select").gameObject.activeInHierarchy &&
                    card.Find("Image3/time/seasonCount").GetComponent<Text>().text.Length > 0,
                    "The original contract must show the signed brand and term without re-enabling signature.");
            var bounds = (RectTransform)paper;
            foreach (var label in paper.GetComponentsInChildren<Text>())
            {
                if (string.IsNullOrEmpty(label.text)) continue;
                var corners = new Vector3[4];
                label.rectTransform.GetWorldCorners(corners);
                require(corners.All(point => bounds.rect.Contains((Vector2)bounds.InverseTransformPoint(point) * .999f)),
                    "Receipt text must stay inside the original finance window: " + label.name);
            }
            require(back.IsInteractable() && button("Back To Finance Overview").IsInteractable(),
                "Return to the ledger or the season overview.");
        }

        private static void CheckTransactionLink(Button link, int row, Action<bool, string> require)
        {
            Canvas.ForceUpdateCanvases();
            for (int col = 0; col < 4; col++)
            {
                var cell = link.transform.parent.Find($"Finance Transaction {row} {col}");
                require(DraftPointerAt(cell).pointerCurrentRaycast.gameObject == link.gameObject,
                    "Every column in a linked transaction must hit its own receipt.");
            }
        }

        private IEnumerable InspectArchivedPrize(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var result = league.LeagueResultMail.VisibleTeamSeasons(home.CurrentDate).Single();
            var posted = new DateTime(result.Data.claimedTicks);
            var asOf = result.Day.AddDays(31);
            require(!result.Pending && !league.LeagueResultMail.VisibleTeamSeasons(asOf).Contains(result),
                "The paid result must have left the mailbox after 30 days.");
            // Project at least two splits for the journal picker, without advancing the club.
            if (asOf < league.NextSeasonStartDate)
                asOf = league.NextSeasonStartDate;
            home.InspectFinanceOn(asOf);
            press("Open Season Finance");
            yield return null;
            foreach (var start in league.FinanceLedger.SeasonStarts(asOf).Where(date => date > posted))
            {
                press("Previous Finance Season");
                yield return null;
            }
            press("Finance Income TournamentPrize");
            yield return null;
            CheckTransactionLink(button("Finance Transaction 0 2"), 0, require);
            require(button("Previous Finance Transactions") == null && button("Next Finance Transactions") == null,
                "A single page has no inactive paging controls.");
            press("Finance Transaction 0 2");
            foreach (var frame in capture("ArchivedPrize")) yield return frame;
            CheckFinanceSurface(button, require, true);
            var podium = home.GetComponentsInChildren<RectTransform>().Single(t => t.name == "Archived Season Podium");
            var division = league.LeagueOptions.Single(option => option.Id == result.CompetitionId);
            long balance = league.Balance, paid = result.Data.claimedTicks;
            int rank = 0;
            foreach (var key in new[] { "first", "second", "third" })
            {
                var club = league.GetMatchTeam(result.Data.podium[rank++]);
                var row = podium.Find(key);
                require(row.GetComponent<Image>().sprite != null &&
                    row.Find($"clubicon{rank}/name").GetComponent<Text>().text == club.Name &&
                    row.Find($"prize{rank}").GetComponent<Text>().text == LegacyTitleGameSettings.FormatMoney(division.RankPrize(rank)),
                    "Show the same three teams and rank prizes as the original results letter.");
                var name = row.Find($"clubicon{rank}/name").GetComponent<Text>();
                foreach (var frame in InspectClubLink(name, club.Id, press, button, capture, require, "PrizeTeam" + rank))
                    yield return frame;
                require(podium.gameObject.activeInHierarchy && row.Find($"prize{rank}").GetComponent<Text>().text ==
                    LegacyTitleGameSettings.FormatMoney(division.RankPrize(rank)) && league.Balance == balance &&
                    result.Data.claimedTicks == paid && !result.Pending, "Returning to a podium cannot claim the award again.");
            }
            require(button("Confirm Season Team Prize") == null && button("Close Mailbox") == null,
                "Keep archived prizes read-only.");
            press("Back To Season Report");
            yield return null;
            require(button("Finance Transaction 0 2").GetComponent<Text>().text.StartsWith("> ", StringComparison.Ordinal) &&
                !podium.gameObject.activeInHierarchy, "Returning must select the historical award.");
            var journal = button("Next Finance Season").transform.parent;
            var picker = journal.Find("Finance Journal Season").GetComponent<Dropdown>();
            var starts = league.FinanceLedger.SeasonStarts(asOf);
            int source = Array.FindLastIndex(starts, start => start <= posted);
            var report = league.FinanceLedger.Report(starts[source], asOf);
            var title = journal.GetComponentsInChildren<Text>().Single(t => t.name == "Finance Transaction 0 1");
            var category = journal.GetComponentsInChildren<Button>().Single(b => b.name.StartsWith("Finance Category ") &&
                b.transform.Find("Title").GetComponent<Text>().text == title.text);
            var cost = category.transform.Find("Cost").GetComponent<Text>();
            long prizes = report.Entries.Where(e => e.kind == Kind.TournamentPrize).Sum(e => e.amount);
            require(starts.Length > 1 && picker.value == source && picker.options.Count == starts.Length &&
                cost.text == LegacyTitleGameSettings.FormatMoney(prizes, true) &&
                cost.cachedTextGenerator.characterCountVisible >= cost.text.Length && cost.color.g > cost.color.r,
                "Keep the selected season and its separate positive prize subtotal after closing a receipt.");
            int target = source == 0 ? starts.Length - 1 : 0;
            ClickStandalone(picker);
            yield return null;
            var choice = picker.transform.Find("Dropdown List").GetComponentsInChildren<Toggle>()[target];
            ScrollTo((RectTransform)choice.transform);
            foreach (var frame in capture("JournalSeasons")) yield return frame;
            ClickStandalone(choice);
            for (int i = 0; i < 60 && picker.transform.Find("Dropdown List") != null; i++) yield return null;
            foreach (var frame in capture("JournalSelected")) yield return frame;
            var selected = league.FinanceLedger.Report(starts[target], asOf);
            var closing = journal.GetComponentsInChildren<Text>().Single(t => t.name == "Finance Closing");
            require(picker.value == target && picker.captionText.text.Contains(LegacyTitleGameSettings.FormatShortDate(selected.Through)) &&
                closing.text == LegacyTitleGameSettings.FormatMoney(selected.Closing) &&
                button("Previous Finance Season").IsInteractable() == (target > 0) &&
                button("Next Finance Season").IsInteractable() == (target + 1 < starts.Length),
                "A direct ledger season selection must refresh the dates, cash and navigation together.");
            press("Back To Finance Overview");
            yield return null;
            var overview = button("Open Finance Transactions").transform.parent;
            require(overview.Find("Dropdown").GetComponent<Dropdown>().value == target &&
                overview.Find("Current Fund/Current Fund Value").GetComponent<Text>().text == closing.text,
                "Keep the ledger's selected season on the original overview.");
            home.InspectFinanceOn(home.CurrentDate);
            yield return null;
        }

        // Derive a pending, scrollable statement from the test club only.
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

        private IEnumerable InspectTitlePayroll(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var day = home.CurrentDate;
            var bill = league.Payroll.VisibleStatements(day).Single();
            var player = bill.Salaries.Single(line => line.seasonBonus > 0);
            long before = league.Balance;
            string total = LegacyTitleGameSettings.FormatMoney(-bill.Amount);
            string bonus = LegacyTitleGameSettings.FormatMoney(-player.seasonBonus);
            string recipient = player.name + LegacyTitleGameSettings.Localize(" · 冠军奖", " · Title bonus");
            require(!bill.IsPaid && bill.Amount == bill.Salaries.Sum(l => l.salary) + player.seasonBonus,
                "The title bonus is separate from the base wages and included just once.");
            void CheckRecipient(Transform items)
            {
                var row = items.Cast<Transform>().Single(item => item.gameObject.activeInHierarchy &&
                    item.Find("title").GetComponent<Text>().text == recipient);
                var label = row.Find("title").GetComponent<Text>();
                var amount = row.Find("value").GetComponent<Text>();
                require(amount.text == bonus && label.cachedTextGenerator.characterCountVisible == recipient.Length &&
                    amount.cachedTextGenerator.characterCountVisible == bonus.Length,
                    "The player and separate bonus must be fully visible on the same line.");
            }

            ClickStandalone(home.transform.Find("Money").GetComponent<Button>());
            foreach (var step in capture("Current")) yield return step;
            var caption = button("Open Payroll Bill").GetComponentInChildren<Text>();
            require(caption.text.Contains(total) && caption.text.Contains(LegacyTitleGameSettings.Localize(
                "工资及冠军奖", "Pay & title bonus")), "Disclose the championship payment in current finances.");
            Transform Lines() => GameObject.Find("Monthly Payroll Report").GetComponent<ScrollRect>().content.Find("Items");
            void RevealBonus() => ScrollTo(Lines().Cast<RectTransform>().Single(row => row.gameObject.activeSelf &&
                row.Find("title").GetComponent<Text>().text == recipient));
            press("Open Payroll Bill");
            RevealBonus();
            foreach (var step in capture("Mail")) yield return step;
            CheckRecipient(Lines());
            require(league.Balance == before && Lines().Cast<Transform>().Last(item => item.gameObject.activeSelf)
                .Find("value").GetComponent<Text>().text == total, "Reviewing the monthly total is free.");
            require(LegacyTitleSettingsView.PlayedExpense == 0, "Opening a payroll preview must be silent.");
            press("Confirm Payroll");
            foreach (var step in capture("Paid")) yield return step;
            require(LegacyTitleSettingsView.PlayedExpense == 1, "Play reduceFinance once for the full payment.");
            require(bill.IsPaid && league.Balance == before - bill.Amount && !button("Paid Payroll").IsInteractable(),
                "The one payroll charge covers all members and the reserve bonus.");
            press("Close Mailbox");
            yield return null;
            press("Open Payroll Bill");
            RevealBonus();
            foreach (var step in capture("Reopen")) yield return step;
            CheckRecipient(Lines());
            require(!button("Paid Payroll").IsInteractable(), "Keep the paid statement read-only.");
            press("Close Mailbox");
            yield return null;
            press("Open Season Finance");
            yield return null;
            press("Finance Expense Payroll");
            foreach (var step in capture("Ledger")) yield return step;
            press("Finance Transaction 0 2");
            foreach (var step in capture("Receipt")) yield return step;
            CheckRecipient(GameObject.Find("Payroll Receipt Items").transform);
            require(GameObject.Find("League Receipt Total").GetComponent<Text>().text.Contains(total),
                "Match the whole monthly amount on the ledger receipt.");
            press("Back To Season Report");
            foreach (var step in capture("Return")) yield return step;
            require(button("Finance Transaction 0 2").GetComponent<Text>().text.StartsWith("> ", StringComparison.Ordinal),
                "Return to the payroll transaction, including the one-time bonus.");
            press("Close Finance");
            foreach (var step in capture("Home")) yield return step;
            var restored = recoverySave.Load().Restore().League;
            var paid = restored.Payroll.VisibleStatements(day).Single();
            require(paid.IsPaid && paid.Amount == bill.Amount && league.Balance == before - bill.Amount &&
                restored.Balance == league.Balance, "Persist the single charge across repeated views.");
            float volume = AudioListener.volume;
            try
            {
                AudioListener.volume = 0;
                LegacyTitleSettingsView.PlayFinance(-1);
                LegacyTitleSettingsView.PlayFinance(1);
                LegacyTitleSettingsView.PlayNextDay();
            }
            finally { AudioListener.volume = volume; }
            require(LegacyTitleSettingsView.PlayedExpense == 1 && LegacyTitleSettingsView.PlayedIncome == 0 &&
                LegacyTitleSettingsView.PlayedDays == 0, "No double charge sound on reread, restore or mute.");
            Debug.Log("Standalone reduceFinance confirmed: one payroll, silent restore and mute.");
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
            void CheckVisibleRows(string paperName, int count, long amount, bool? bottom = null)
            {
                var scroll = GameObject.Find(paperName).GetComponent<ScrollRect>();
                var rows = scroll.content.Find("Items").Cast<RectTransform>().Where(row => row.gameObject.activeSelf).ToArray();
                require(rows.Length == count && rows.Last().Find("value").GetComponent<Text>().text ==
                    LegacyTitleGameSettings.FormatMoney(-amount), "Keep the full amount at the end of the statement.");
                var visible = bottom switch { true => rows.TakeLast(6), false => rows.Take(4), _ => rows };
                foreach (var row in visible)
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
            var payroll = GameObject.Find("Monthly Payroll Report").GetComponent<ScrollRect>();
            CheckVisibleRows("Monthly Payroll Report", 10, salary.Amount, bottom: false);
            require(payroll.verticalNormalizedPosition > .99f && !button("Previous Payroll Page").interactable &&
                payroll.verticalScrollbar.isActiveAndEnabled && button("Confirm Payroll").interactable &&
                Label("Payroll Amount").Contains(LegacyTitleGameSettings.FormatMoney(-salary.Amount)) &&
                league.Balance == initial && !salary.IsPaid, "Viewing a bill must not charge the club.");
            var pointer = LetterPointer(payroll, require);
            pointer.scrollDelta = Vector2.down;
            ExecuteEvents.Execute(payroll.gameObject, pointer, ExecuteEvents.scrollHandler);
            yield return null;
            require(payroll.verticalNormalizedPosition > .01f && payroll.verticalNormalizedPosition < .99f &&
                button("Previous Payroll Page").interactable && button("Next Payroll Page").interactable,
                "Wheel through a single payroll list without replacing the rows.");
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
            CheckVisibleRows("Monthly Payroll Report", 10, salary.Amount, bottom: true);
            require(payroll.verticalNormalizedPosition < .01f && !button("Next Payroll Page").interactable &&
                home.GetComponentsInChildren<Text>().Any(t => t.text == "Scout 09"), "Reach the last payroll line.");
            press("Previous Payroll Page");
            yield return null;
            require(payroll.verticalNormalizedPosition > .99f && !button("Previous Payroll Page").interactable,
                "The first payroll line must be reachable after scrolling.");
            press("Next Payroll Page");
            yield return null;
            press("Confirm Payroll");
            foreach (var step in capture("PayrollPaid")) yield return step;
            require(salary.IsPaid && !button("Paid Payroll").interactable && payroll.verticalNormalizedPosition < .01f &&
                league.Balance == initial - salary.Amount, "Keep the scroll position and charge the full salary once.");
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
                CheckFinanceSurface(button, require, false);
                press("Finance Transaction 0 2");
                foreach (var step in capture(kind + "Receipt")) yield return step;
                CheckFinanceSurface(button, require, true);
                require(button("Back To Season Report") != null, "Open the receipt from its ledger row.");
                if (kind == Kind.Payroll)
                {
                    var list = GameObject.Find("Payroll Receipt Scroll").GetComponent<ScrollRect>();
                    var payRows = list.content.Cast<RectTransform>().Where(r => r.gameObject.activeSelf).ToArray();
                    var last = payRows.Last();
                    string paidTotal = Label("League Receipt Total");
                    require(payRows.Length == 9 && list.verticalScrollbar.isActiveAndEnabled &&
                        list.verticalNormalizedPosition > .99f && last.Find("title").GetComponent<Text>().text == "Scout 09",
                        "Keep all nine archived wage lines in the original season expense list.");
                    var wheel = LetterPointer(list, require);
                    wheel.scrollDelta = Vector2.down;
                    ExecuteEvents.Execute(list.gameObject, wheel, ExecuteEvents.scrollHandler);
                    yield return null;
                    require(list.verticalNormalizedPosition < .99f && list.verticalNormalizedPosition > .01f,
                        "The first wheel notch must move continuously through the archived bill.");
                    var bar = list.verticalScrollbar;
                    require(bar.targetGraphic.isActiveAndEnabled && bar.handleRect.rect.width > 0,
                        "The season scrollbar needs a visible handle, not only a responsive wheel.");
                    var drag = LetterPointer(bar, require);
                    drag.button = PointerEventData.InputButton.Left;
                    drag.pressPosition = drag.position;
                    ExecuteEvents.Execute(bar.gameObject, drag, ExecuteEvents.initializePotentialDrag);
                    ExecuteEvents.Execute(bar.gameObject, drag, ExecuteEvents.beginDragHandler);
                    drag.position += Vector2.down * (Screen.height * .2f);
                    ExecuteEvents.Execute(bar.gameObject, drag, ExecuteEvents.dragHandler);
                    ExecuteEvents.Execute(bar.gameObject, drag, ExecuteEvents.endDragHandler);
                    foreach (var step in capture("PayrollReceiptBottom")) yield return step;
                    float RowTop(RectTransform row) => list.viewport.InverseTransformPoint(
                        row.TransformPoint(new Vector2(0, row.rect.yMax))).y;
                    require(list.verticalNormalizedPosition < .01f &&
                        Mathf.Abs(RowTop(payRows[payRows.Length - 7]) - list.viewport.rect.yMax) < 1 &&
                        Mathf.Abs(RowTop(last) - last.rect.height - list.viewport.rect.yMin) < 1 &&
                        payRows.All(r => r.gameObject.activeInHierarchy) &&
                        Label("League Receipt Total") == paidTotal && league.Balance == settled,
                        "Scrolling to the last employee must preserve the full paid total without charging again.");
                }
                press("Back To Season Report");
                foreach (var step in capture(kind + "Return")) yield return step;
                require(button("Finance Transaction 0 2").GetComponent<Text>().text.StartsWith("> ", StringComparison.Ordinal),
                    "Mark the statement after returning from payroll or maintenance.");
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
