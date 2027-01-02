#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private static void CheckSponsorReceipt(Func<string, Button> button, Action<bool, string> require)
        {
            var paid = button("Paid Sponsor Mail");
            var details = button("Sponsor Mail Contract Details");
            var caption = paid.GetComponentInChildren<Text>();
            require(!paid.IsInteractable() && button("Claim Sponsor Mail") == null &&
                caption.text == LegacyTitleGameSettings.Localize("已领取", "Claimed") &&
                paid.transform.position.x > details.transform.position.x && details.IsInteractable(),
                "Keep the disabled original confirmation beside the contract details.");
        }

        private IEnumerable InspectRenewalPayments(bool pair, Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var day = home.CurrentDate;
            var sponsors = league.LeagueSponsors;
            var entries = sponsors.Pending(day).Where(e => e.kind == LegacyOpeningLeagueSponsors.Funding.NextSeason)
                .OrderBy(e => e.dayTicks).ToArray();
            require(entries.Length == (pair ? 2 : 1) && entries.All(e => sponsors.Amount(e) == sponsors.Amount(entries[0])),
                "The same contract pays equal installments at different windows.");
            long before = league.Balance;
            require(LegacyTitleSettingsView.PlayedIncome == 0, "Loading the season must not play past receipts.");
            var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "business");
            ClickStandalone(nav.GetComponentInChildren<Button>());
            foreach (var step in capture("Business")) yield return step;
            press("Review League Season Payments");
            foreach (var step in capture("Schedule")) yield return step;
            const string claim = "Claim League Sponsor Payment";
            Button Row(int i) => button("League Season Payment " + i);
            bool Selected(int i) => Row(i).transform.Find("Current").gameObject.activeInHierarchy;
            if (pair)
            {
                ClickStandalone(Row(1));
                foreach (var step in capture("Second")) yield return step;
                require(Selected(1) && league.Balance == before, "Inspect the later payment before collecting it.");
                press(claim);
                foreach (var step in capture("Collected")) yield return step;
                require(league.Balance == before + sponsors.Amount(entries[1]) &&
                    sponsors.Pending(day).Any(e => e.SamePayment(entries[0])), "Do not settle both equal payments.");
                press("Next Unclaimed League Payment");
                yield return null;
                require(Selected(0), "Select the older unpaid installment.");
                press(claim);
                foreach (var step in capture("BothPaid")) yield return step;
            }
            else
            {
                press("Open League Payment Mail");
                foreach (var step in capture("Mail905")) yield return step;
                require(league.Balance == before && button("Claim Sponsor Mail").IsInteractable(),
                    "The original notice stays unclaimed until confirmed.");
                press("Claim Sponsor Mail");
                foreach (var step in capture("Paid905")) yield return step;
                CheckSponsorReceipt(button, require);
                press("Sponsor Mail Contract Details");
                foreach (var step in capture("Statement")) yield return step;
                press("Close Mailbox");
                foreach (var step in capture("Back")) yield return step;
            }
            long expected = before + entries.Sum(sponsors.Amount);
            require(league.Balance == expected, "Credit only the selected payments.");
            require(LegacyTitleSettingsView.PlayedIncome == entries.Length, "Play addFinance once for each collection.");
            for (int i = 0; i < entries.Length; i++)
            {
                ClickStandalone(Row(i));
                yield return null;
                press("Open League Payment Ledger");
                foreach (var step in capture("Ledger" + i)) yield return step;
                var income = button("Finance Category 0");
                var categories = income.GetComponentInParent<ScrollRect>();
                require(categories.name == "Finance Journal Categories" && categories.verticalScrollbar.isActiveAndEnabled &&
                    categories.verticalScrollbar.handleRect.gameObject.activeInHierarchy &&
                    categories.verticalNormalizedPosition > .99f && income.IsInteractable() &&
                    income.transform.Find("Title").GetComponent<Text>().text ==
                        LegacyTitleGameSettings.Localize("赞助收入", "Sponsorship"),
                    "The paid renewal must reveal the first original income category.");
                var pointer = LetterPointer(income, require);
                pointer.scrollDelta = Vector2.down;
                ExecuteEvents.ExecuteHierarchy(income.gameObject, pointer, ExecuteEvents.scrollHandler);
                yield return null;
                require(categories.verticalNormalizedPosition is > .01f and < .99f,
                    "Use the wheel over the category itself to scroll the journal.");
                LetterPointer(categories.verticalScrollbar.handleRect.GetComponent<Image>(), require);
                categories.verticalScrollbar.value = 0;
                foreach (var step in capture("ExpenseCategories" + i)) yield return step;
                var expense = categories.content.Find("Finance Category MatchExpense").GetComponent<Button>();
                LetterPointer(expense, require);
                require(expense.transform.Find("Title").GetComponent<Text>().text ==
                        LegacyTitleGameSettings.Localize("比赛净支出", "Net match costs") &&
                    categories.verticalNormalizedPosition < .01f, "Reach the final expense without changing the active filter.");
                var transaction = home.GetComponentsInChildren<Button>().Single(b =>
                    b.name.StartsWith("Finance Transaction ", StringComparison.Ordinal) &&
                    b.GetComponent<Text>()?.text == "> " +
                    LegacyTitleGameSettings.Localize("联赛赞助续季款", "New season payment"));
                ClickStandalone(transaction);
                foreach (var step in capture("Receipt" + i)) yield return step;
                CheckFinanceSurface(button, require, true);
                var details = home.GetComponentsInChildren<Text>().Single(t => t.name == "League Receipt Payments");
                require(details.text.Contains(LegacyTitleGameSettings.FormatDate(new DateTime(entries[i].dayTicks))) &&
                    details.text.Contains(LegacyTitleGameSettings.FormatDate(day)), "Keep the issue and posting dates distinct.");
                press("Back To Season Report");
                yield return null;
                require(categories.verticalNormalizedPosition < .01f && transaction.GetComponent<Text>().text.StartsWith("> ") &&
                    league.Balance == expected, "Returning to the same renewal must not reset the category scroll or post cash.");
                press("All Finance Categories");
                yield return null;
                require(categories.verticalNormalizedPosition > .99f, "All transactions should reveal the first category.");
                ClickStandalone(income);
                yield return null;
                require(transaction.GetComponent<Text>().text.StartsWith("> "),
                    "Selecting sponsorship again must still identify the same payment.");
                press("Close Finance");
                foreach (var step in capture("Return" + i)) yield return step;
                require(Selected(i) && league.Balance == expected, "Return to the matching paid row.");
            }
            var reloaded = recoverySave.Load().Restore().League;
            var booked = reloaded.LeagueSponsors.PaymentsOn(day);
            require(LegacyTitleSettingsView.PlayedIncome == entries.Length && LegacyTitleSettingsView.PlayedExpense == 0,
                "Receipts, returning and restoring do not replay income.");
            Debug.Log($"Standalone addFinance confirmed: {entries.Length} payments.");
            require(reloaded.Balance == expected && entries.All(original => booked.Count(e =>
                e.SamePayment(original) && e.paid && e.LedgerDay == day.Date) == 1), "Recover distinct same-day deposits.");
        }

        private IEnumerator InspectFinanceSample(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            string file = $"legacy-opening.{Guid.NewGuid():N}.json";
            string path = Path.Combine(Application.persistentDataPath, file);
            File.Copy(Path.Combine(Application.dataPath, "..", "Samples", phase + ".json"), path);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league != null && save != null && save.FileName == file, "Load the selected finance sample.");
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            IEnumerable Capture(string stage)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + stage))) yield return step;
            }

            var day = home.CurrentDate;
            if (phase is "MobaTitlePay" or "FpsTitlePay")
            {
                foreach (var step in InspectTitlePayroll(press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase is "MobaRenewalMail" or "MobaRenewalPair")
            {
                foreach (var step in InspectRenewalPayments(phase == "MobaRenewalPair", press, button, Capture, require))
                    yield return step;
                yield break;
            }
            var team = league.LeagueResultMail.VisibleTeamSeasons(day).Single();
            var sponsors = league.LeagueSponsors;
            var bonus = sponsors.SeasonBonus(team.Data.season, day).Value;
            bool unpaid = phase == "FpsBonusFromMail";
            long balance = league.Balance;
            require(team.Pending && bonus.paid != unpaid && team.Data.prize > 0 && sponsors.Amount(bonus) > 0,
                "The season prize is independent of the promotion contract.");
            var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "business");
            ClickStandalone(nav.GetComponentInChildren<Button>());
            foreach (var step in Capture("Business")) yield return step;
            press("TimePrize");
            foreach (var step in Capture("Bonus")) yield return step;
            const string journal = "Finance Transaction 0 2";
            const string toTeam = "Open League Payment Team Result";
            const string confirm = "Confirm Season Team Prize";
            if (unpaid)
            {
                press("Open League Payment Mail");
                foreach (var step in Capture("Mail904")) yield return step;
                require(team.Pending && league.Balance == balance, "Do not collect either payment on preview.");
                press("Claim Sponsor Mail");
                foreach (var step in Capture("BonusPaid")) yield return step;
                CheckSponsorReceipt(button, require);
                balance += sponsors.Amount(bonus);
                require(league.Balance == balance && team.Pending, "Claim only the promotion payment.");
                press("Sponsor Mail Contract Details");
                foreach (var step in Capture("Statement")) yield return step;
                press("Sponsor Mail Contract Details");
                yield return null;
                press("Return To Team Season");
            }
            else
            {
                press("Previous League Payment");
                foreach (var step in Capture("Signing")) yield return step;
                require(button(toTeam) == null, "No league prize shortcut on the signing payment.");
                press("Next League Payment");
                yield return null;
                press("Open League Payment Ledger");
                foreach (var step in Capture("BonusLedger")) yield return step;
                press(journal);
                foreach (var step in Capture("Contract")) yield return step;
                press("Finance Contract Payment 0");
                yield return null;
                require(button("Open Finance Team Result") == null, "Signing income cannot open the team prize.");
                press("Finance Contract Payment 1");
                yield return null;
                press("Open Finance Team Result");
                foreach (var step in Capture("FromLedger")) yield return step;
                require(button(confirm).IsInteractable() && league.Balance == balance, "Finance only previews the prize.");
                press("Close Mailbox");
                yield return null;
                press("Back To Season Report");
                yield return null;
                press("Open Current Finance");
                yield return null;
                press("Close Finance");
                foreach (var step in Capture("BonusReturn")) yield return step;
                press(toTeam);
            }
            foreach (var step in Capture("Mail903")) yield return step;
            require(button(confirm).IsInteractable() && team.Pending && league.Balance == balance,
                "The result requires separate confirmation.");
            var original = GameObject.Find("Content_ThisSeasonResultTeam").transform;
            var footer = button(confirm);
            var screen = RectTransformUtility.WorldToScreenPoint(footer.GetComponentInParent<Canvas>().worldCamera,
                footer.transform.position);
            var label = footer.GetComponentInChildren<Text>();
            require(!footer.transform.IsChildOf(original) && screen.x > Screen.width * .63f && screen.y < Screen.height * .20f &&
                label.cachedTextGenerator.characterCountVisible == label.text.Length, "Readable original bottom-right claim button.");
            press(confirm);
            foreach (var step in Capture("PrizePaid")) yield return step;
            balance += team.Data.prize;
            require(!team.Pending && league.Balance == balance && !button(confirm).IsInteractable(), "Claim the prize once.");
            var link = original.Find("Items/item").Find(unpaid ? "value" : "title").GetComponent<Button>();
            ClickStandalone(link);
            foreach (var step in Capture("PrizeLedger")) yield return step;
            press(journal);
            foreach (var step in Capture("Receipt")) yield return step;
            require(!button(confirm).IsInteractable() && league.Balance == balance, "The receipt cannot post again.");
            press("Close Mailbox");
            yield return null;
            press("Close Finance");
            foreach (var step in Capture("PrizeReturn")) yield return step;
            press("Close Mailbox");
            foreach (var step in Capture("SourceReturn")) yield return step;
            require(button(toTeam)?.IsInteractable() == true && button("Open League Payment Ledger")?.IsInteractable() == true &&
                button("Close Mailbox") == null, "Return to the promotion payment, not the signing receipt.");
            var restored = recoverySave.Load().Restore().League;
            require(league.Balance == balance && restored.Balance == balance &&
                !restored.LeagueResultMail.VisibleTeamSeasons(day).Single().Pending &&
                restored.LeagueSponsors.SeasonBonus(team.Data.season, day).Value.paid,
                "Recover both independent credits once.");
        }
    }
}
#endif
