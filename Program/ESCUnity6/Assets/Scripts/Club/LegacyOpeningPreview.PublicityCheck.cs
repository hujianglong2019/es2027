#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable InspectCampaignResult(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            string Caption(string name) => home.GetComponentsInChildren<Text>().Single(t => t.name == name).text;
            long balance = league.Balance;
            var model = league.Publicity;
            var first = model.History.Single();
            var day = home.CurrentDate;
            press("Open Business Publicity");
            yield return null;
            press("Publicity History");
            foreach (var step in capture("Settled")) yield return step;
            string terms = Caption("Campaign Terms");
            require(first.MailDay == day && first.Expense == 300 && model.HasPending &&
                button("Campaign Mail").interactable && button("Repeat Campaign").interactable,
                "History must retain the pending result until the player confirms it.");
            press("Campaign Mail");
            foreach (var step in capture("ResultMail")) yield return step;
            var letter = home.GetComponentsInChildren<Transform>().Single(t => t.name == "Content_PublicityResult");
            require(Enumerable.Range(1, 4).All(i => letter.Find("Content/Impression/" + i).gameObject.activeInHierarchy)
                && !letter.Find("Content/Impression/5").gameObject.activeSelf && model.HasPending,
                "Display exactly four audiences on mail 202.");
            press("Confirm Publicity Result");
            foreach (var step in capture("Acknowledged")) yield return step;
            require(!model.HasPending && league.Balance == balance, "Confirm the report without a second debit.");
            press("Close Mailbox");
            foreach (var step in capture("Return")) yield return step;
            require(Caption("Campaign Terms") == terms, "Return to the original result, not a blank plan.");
            press("Repeat Campaign");
            foreach (var step in capture("Repeat")) yield return step;
            press("Cancel Publicity Plan");
            yield return null;
            require(Caption("Campaign Terms") == terms && model.Active == null, "Cancel back to history.");
            press("Campaign Ledger");
            yield return null;
            press("Finance Transaction 0 2");
            foreach (var step in capture("Receipt")) yield return step;
            press("Plan Again From Receipt");
            foreach (var step in capture("Reuse")) yield return step;
            press("Cancel Publicity Plan");
            foreach (var step in capture("Cancel")) yield return step;
            require(Caption("League Receipt Payments").Contains(terms) && league.Balance == balance,
                "Cancel back to the source receipt.");
            press("Plan Again From Receipt");
            yield return null;
            press("Review Publicity Expense");
            foreach (var step in capture("Review")) yield return step;
            press("Confirm Publicity Expense");
            foreach (var step in capture("Posted")) yield return step;
            require(model.History.Count == 2 && model.Active?.Start == day && model.Active.Expense == 300 &&
                league.Balance == balance - 300 && Caption("Finance Transaction 0 2").StartsWith("> ") &&
                Caption("Finance Transaction 0 3") == LegacyTitleGameSettings.FormatMoney(-300),
                "Highlight only the new payment, even when both bookings have the same amount.");
            press("Close Finance");
            foreach (var step in capture("ReturnToFirst")) yield return step;
            require(Caption("Campaign Terms") == terms && !button("Repeat Campaign").interactable,
                "The original result cannot be booked a third time while the repeat is active.");
            press("Close Campaign History");
            yield return null;
            press("Close Business Publicity");
            yield return null;
            var (restored, savedDay) = (recoverySave ?? save).Load().Restore();
            require(savedDay == day && restored.Balance == balance - 300 && !restored.Publicity.HasPending &&
                restored.Publicity.History.Count == 2 && restored.Publicity.Active?.Start == day && !home.BlurFacility,
                "Restore the acknowledged result and the second plan exactly once.");
        }

        private IEnumerable InspectCampaign(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            string Caption(string name) => home.GetComponentsInChildren<Text>().Single(t => t.name == name).text;
            long initial = league.Balance;
            var day = home.CurrentDate;
            press("Open Business Publicity");
            foreach (var step in capture("Publicity")) yield return step;
            press("Set Publicity Plan");
            foreach (var step in capture("Media")) yield return step;
            var outlet = LegacyOpeningPublicity.Platforms.First(p => button($"Publicity Platform {p.Id}").IsInteractable());
            press($"Publicity Platform {outlet.Id}");
            foreach (var step in capture("Selected")) yield return step;
            press("Publicity 2 Weeks");
            foreach (var step in capture("Weeks")) yield return step;
            press("Review Publicity Expense");
            foreach (var step in capture("Cost")) yield return step;
            press("Cancel Publicity Expense");
            yield return null;
            require(league.Balance == initial && league.Publicity.Active == null && !button("Publicity 2 Weeks").interactable,
                "Cancelling preserves the quote, weeks and funds.");
            press("Review Publicity Expense");
            yield return null;
            press("Confirm Publicity Expense");
            foreach (var step in capture("Active")) yield return step;
            var active = league.Publicity.Active;
            long cost = LegacyOpeningPublicity.Quote(outlet, 2, .1f);
            long remaining = initial - cost;
            require(active?.Platform.Id == outlet.Id && active.End == day.AddDays(13) && league.Balance == remaining &&
                active.Expense == cost && !button("Set Publicity Plan").interactable,
                "A two-week campaign must lock new bookings.");
            var page = home.GetComponentsInChildren<Transform>().Single(item =>
                item.name == "Publicity" && item.Find("Publicity/media/Item") != null);
            var card = page.Find("Publicity/media/Item");
            var hint = page.Find("detail");
            var status = page.Find("Publicity/media/mediaTitle");
            require(outlet.Id == 1 && cost == 600 &&
                status.Find("FeeTitle/fee").GetComponent<Text>().text == LegacyTitleGameSettings.FormatMoney(-600) &&
                page.Find("Publicity/process/slider/Text").GetComponent<Text>().text.StartsWith("14"),
                "The first outlet charges 600 base units for 14 calendar days including the booking date.");
            var pointer = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            foreach (var step in capture("ActiveTip")) yield return step;
            var corners = new Vector3[4];
            ((RectTransform)hint.Find("bg")).GetWorldCorners(corners);
            var camera = hint.GetComponentInParent<Canvas>().rootCanvas.worldCamera;
            require(corners.Select(p => RectTransformUtility.WorldToScreenPoint(camera, p)).All(p =>
                p.x >= -1 && p.x <= Screen.width + 1 && p.y >= -1 && p.y <= Screen.height + 1),
                "The active outlet description must stay on screen.");
            var graph = hint.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Impression");
            require(hint.gameObject.activeInHierarchy && !hint.GetComponent<CanvasGroup>().blocksRaycasts &&
                hint.Find("bg/competition/mediaIcon").GetComponent<Image>().sprite ==
                card.Find("productIcon").GetComponent<Image>().sprite &&
                !string.IsNullOrWhiteSpace(hint.Find("bg/fighthistory/Text").GetComponent<Text>().text) &&
                Enumerable.Range(0, 4).All(i => Mathf.Approximately(graph.Find($"{i + 1}/value").localScale.y, outlet.Factors[i])),
                "Show the chosen outlet and all four influence factors without blocking the card.");
            ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            foreach (var step in capture("ActiveOut")) yield return step;
            require(!hint.gameObject.activeSelf, "Leave the outlet to dismiss its details.");
            ClickStandalone(card.GetComponent<Button>());
            foreach (var step in capture("History")) yield return step;
            string forecast = Caption("Campaign Changes");
            require(!button("Campaign Mail").interactable && !button("Repeat Campaign").interactable &&
                Caption("Campaign Sponsor Impact").Contains("→"), "A running plan has no results or repeat booking yet.");
            press("Campaign Ledger");
            foreach (var step in capture("Ledger")) yield return step;
            require(Caption("Finance Transaction 0 2").StartsWith("> ") &&
                Caption("Finance Transaction 0 3") == LegacyTitleGameSettings.FormatMoney(-cost),
                "Highlight the exact expense on the booking date.");
            press("Finance Transaction 0 2");
            foreach (var step in capture("Receipt")) yield return step;
            require(Caption("League Receipt Payments").Contains(forecast) && !button("Plan Again From Receipt").interactable,
                "The expense receipt must keep the estimates without offering to rebook.");
            press("Close Finance");
            foreach (var step in capture("HistoryReturn")) yield return step;
            require(Caption("Campaign Changes") == forecast && league.Balance == remaining,
                "The ledger must return to the same campaign without charging twice.");
            press("Campaign League Sponsors");
            foreach (var step in capture("League")) yield return step;
            var sponsor = league.LeagueSponsors;
            var offer = sponsor.OffersOn(day).First();
            long signing = sponsor.SigningAmount(offer);
            press("Sign League Sponsor 0");
            foreach (var step in capture("Quote")) yield return step;
            require(league.Balance == remaining && sponsor.ContractOn(day).Offer == null,
                "Viewing a quote from publicity must not sign it.");
            press("Confirm League Sponsor");
            foreach (var step in capture("Signed")) yield return step;
            remaining += signing;
            require(league.Balance == remaining && sponsor.ContractOn(day).Offer.Key == offer.Key,
                "Credit the correct offer once after accepting it.");
            press("Close League Sponsors");
            foreach (var step in capture("SponsorReturn")) yield return step;
            require(Caption("Campaign Changes") == forecast, "Closing sponsors must restore the campaign history.");
            press("Close Campaign History");
            yield return null;
            press("Return to Business Sponsors");
            foreach (var step in capture("Sponsored")) yield return step;
            press("Open Business Publicity");
            foreach (var step in capture("Reopen")) yield return step;
            require(card.gameObject.activeInHierarchy && !hint.gameObject.activeInHierarchy &&
                home.CurrentDate == day && league.Balance == remaining, "Reopen the active card on its original day.");
            press("Close Business Publicity");
            yield return null;
            var (again, savedDay) = (recoverySave ?? save).Load().Restore();
            require(again.Balance == remaining && savedDay == day && again.Publicity.Active?.Platform.Id == outlet.Id &&
                again.Publicity.History.Count == 1 && again.LeagueSponsors.ContractOn(savedDay).Offer?.Key == offer.Key &&
                !home.BlurFacility, "Restore one campaign expense and one league signing.");
        }
    }
}
#endif
