#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectSponsorTabs(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            var game = phase is "FpsPublicity" or "FpsCampaignResult" ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, identity, 17729, 38467);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ConfirmTeam();
            if (phase == "SponsorBrands")
            {
                source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSponsorGet, false);
                source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.CupSponsorRemind, true);
            }
            void SetSponsorRelations(LegacyOpeningLeague session)
            {
                // The opening tier is generated from the club seed, not stored in a save.
                if (phase != "LeagueQuotes") return;
                var values = (int[])typeof(LegacyOpeningPublicity).GetField("opening",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(session.Publicity);
                values[(int)LegacyOpeningPublicity.Audience.Sponsor] = 100;
            }
            SetSponsorRelations(source);
            var day = source.OpeningDate.AddDays(1);
            source.AdvanceManagementDay(day);
            require(source.CupSponsors.AvailableOfferCount == 6 &&
                source.LeagueSponsors.HasOffersOn(day) == (phase != "SponsorBrands"),
                "Expected six cup offers and league terms only when league notifications are enabled.");
            bool settledCampaign = phase is "MobaCampaignResult" or "FpsCampaignResult";
            if (settledCampaign)
            {
                var publicity = source.Publicity;
                source.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.ClubPublicityResult, false);
                require(publicity.TryStart(LegacyOpeningPublicity.Platforms[0], 1, .1f, day),
                    "Start the first one-week plan.");
                var due = publicity.Active.End;
                while (day < due)
                    source.AdvanceManagementDay(day = day.AddDays(1));
                require(publicity.HasPending && publicity.Active == null, "Deliver the result on its due date.");
            }
            string path = Path.Combine(Application.persistentDataPath, $"legacy-opening.{Guid.NewGuid():N}.json");
            var checkpoint = source.CaptureCheckpoint(day);
            if (phase == "SponsorBrands")
            {
                // The second set deliberately repeats JIATONG with two different original contracts.
                var data = checkpoint.cupSponsors;
                data.firstOffers = new[] { 11, 18, 1 };
                data.secondOffers = new[] { 22, 17, 8 };
                data.reminderMails.Single().sponsorIds = data.firstOffers.Concat(data.secondOffers).ToArray();
            }
            File.WriteAllText(path, JsonUtility.ToJson(checkpoint));
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league?.GameType == game && home.CurrentDate == day, "Load the test roster.");
            if (phase != "SponsorBrands" && button("Close Mailbox") != null) press("Close Mailbox");
            SetSponsorRelations(league);
            yield return null;
            IEnumerable Capture(string stage)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + stage))) yield return step;
            }
            if (phase == "SponsorBrands")
            {
                foreach (var step in InspectSponsorBrands(press, button, Capture, require)) yield return step;
                yield break;
            }
            var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "business");
            ClickStandalone(nav.GetComponentInChildren<Button>());
            foreach (var step in Capture("Offers")) yield return step;
            if (settledCampaign)
            {
                foreach (var step in InspectCampaignResult(press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase is "MobaPublicity" or "FpsPublicity")
            {
                foreach (var step in InspectCampaign(press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase == "LeagueQuotes")
            {
                foreach (var step in InspectLeagueQuotes(press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase is "BusinessDetails" or "BusinessEndorser")
            {
                foreach (var step in InspectBusinessDetails(press, button, Capture, require, phase == "BusinessEndorser")) yield return step;
                yield break;
            }
            long before = league.Balance;
            string[] route = { "Open Business Endorsements", "Endorsement Publicity Tab",
                "Open Endorsements from Publicity", "Endorsement Sponsors Tab", "Open Business Publicity",
                "Return to Business Sponsors", "Open League Sponsors", "Open Cup Sponsors", "Open League Sponsors",
                "Open Business Endorsements", "Endorsement Sponsors Tab", "Open Business Publicity",
                "Return to Business Sponsors", "Open Cup Sponsors" };
            for (int i = 0; i < route.Length; i++)
            {
                if (i is 11 or 13)
                    require(button("Open Cup Sponsors")?.IsInteractable() == true,
                        "A league-origin tab must return to the league sponsor page.");
                press(route[i]);
                foreach (var step in Capture("Visit" + i)) yield return step;
            }
            require(league.Balance == before && league.CupSponsors.AvailableOfferCount == 6 &&
                button("Sign Cup Sponsor 0 0")?.IsInteractable() == true,
                "Switching business tabs cannot sign or charge.");
            press("Close Business");
            yield return null;
            Debug.Log("Standalone sponsor navigation complete: both directions, fourteen steps.");
        }

        private IEnumerable InspectLeagueQuotes(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var sponsor = league.LeagueSponsors;
            var day = home.CurrentDate;
            var quotes = sponsor.OffersOn(day);
            long before = league.Balance;
            require(quotes.Count == 6 && quotes.Select(q => q.Key).Distinct().Count() == 6,
                "The high-impression sponsor letter must contain six distinct contracts.");
            const string card = "Sign League Sponsor ", mail = "Sign Sponsor Mail Offer ";
            const string compare = "Compare League Offers In Mail", sign = "Confirm League Sponsor";
            const string locate = "Locate League Mail Offer", accept = "Confirm League Sponsor Mail";
            bool Selected(string id) => button(id).transform.Find("select").gameObject.activeInHierarchy;
            string Price(string name) =>
                button(name).transform.Find("Image1/money/moneyValue").GetComponent<Text>().text;
            void Wheel(string name, float amount)
            {
                var pointer = new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0, amount) };
                ExecuteEvents.ExecuteHierarchy(button(name).gameObject, pointer, ExecuteEvents.scrollHandler);
            }

            press("Open League Sponsors");
            foreach (var step in capture("First")) yield return step;
            require(button(card + 0) != null && button(card + 5) == null && !button(sign).IsInteractable(),
                "Offer browsing starts at the first three cards with no signature.");
            Wheel(card + 1, -1);
            yield return null;
            Wheel(card + 4, -1);
            foreach (var step in capture("Second")) yield return step;
            string quote = Price(card + 5);
            require(sponsor.SigningAmount(quotes[5]) > sponsor.RenewalAmount(quotes[5]) && quote.Contains(" (+"),
                "Show the one-time relations bonus next to the season amount.");
            press(card + 5);
            yield return new WaitForSecondsRealtime(.2f);
            foreach (var step in capture("Draft")) yield return step;
            require(Selected(card + 5) && button(sign).IsInteractable(), "Keep the sixth offer selected.");
            Wheel(card + 5, 1);
            foreach (var step in capture("Compare")) yield return step;
            require(!button(sign).IsInteractable() && button(card + 0) != null && league.Balance == before,
                "Comparison must not sign or replace a hidden offer.");
            press("More League Offers");
            yield return null;
            require(Selected(card + 5), "Restore the compared offer.");
            press(compare);
            foreach (var step in capture("MailBottom")) yield return step;
            require(Selected(mail + 5) && !Selected(mail + 0) && league.Balance == before,
                "The original mail must track the chosen contract, not the first matching sponsor.");
            var scroll = button(mail + 5).GetComponentInParent<ScrollRect>();
            bool AtRow(bool first) => scroll.content.rect.height <= scroll.viewport.rect.height ||
                Mathf.Abs(scroll.verticalNormalizedPosition - (first ? 1 : 0)) < .02f;
            require(AtRow(false) && Price(mail + 5) == quote,
                "Show the selected second-row offer with the same base amount and one-time bonus.");
            Wheel(mail + 5, 30);
            yield return new WaitForSecondsRealtime(.25f);
            require(AtRow(true), "Scroll back to the first row.");
            press(mail + 1);
            press(locate);
            foreach (var step in capture("MailTop")) yield return step;
            require(Selected(mail + 1) && !Selected(mail + 5) && AtRow(true), "Relocate the revised choice.");
            press("Close Mailbox");
            foreach (var step in capture("Return")) yield return step;
            require(Selected(card + 1) && button(sign).IsInteractable() && sponsor.PaymentsOn(day).Length == 0,
                "Closing an unsigned letter must return the edited draft without a payment.");
            press(compare);
            yield return null;
            Wheel(mail + 1, -30);
            yield return new WaitForSecondsRealtime(.25f);
            require(AtRow(false), "Scroll to the last three offers.");
            press(mail + 5);
            yield return null;
            long amount = sponsor.SigningAmount(quotes[5]);
            press(accept);
            foreach (var step in capture("Receipt")) yield return step;
            require(league.Balance == before + amount && sponsor.ContractOn(day).Offer.Key == quotes[5].Key &&
                !button(accept).IsInteractable(), "The signed letter must pay exactly once.");
            press("Sponsor Mail Contract Details");
            foreach (var step in capture("Payments")) yield return step;
            press("Sponsor Mail Contract Details");
            yield return null;
            press(locate);
            foreach (var step in capture("Signed")) yield return step;
            require(AtRow(false) && Selected(mail + 5) && Price(mail + 5) == quote && league.Balance == before + amount,
                "Return from payments to the signed row without a duplicate payout.");
            press("Close Mailbox");
            foreach (var step in capture("Business")) yield return step;
            require(Selected(card + 5) && !button(card + 5).IsInteractable() && button(sign) == null &&
                league.Balance == before + amount, "Business view must return to the signed contract.");
        }
        private IEnumerable InspectBusinessDetails(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require, bool endorsement)
        {
            var day = home.CurrentDate;
            var sponsor = league.LeagueSponsors;
            void CheckExpense(string action, string expected, string remaining)
            {
                var pane = button(action).transform.parent;
                Text Field(string path) => pane.Find(path).GetComponent<Text>();
                require(Field("total/cost").text == expected && Field("current/finance").text == remaining,
                    "Expense must show the quoted amount and the balance in the right currency.");
                var item = pane.Find("detailMultiple/Scroll View/Viewport/Content").GetChild(0);
                require(item.Find("cost").GetComponent<Text>().text == expected, "Debit row and total must match.");
                foreach (var label in new[] { Field("title"), Field("current/text"), item.Find("name").GetComponent<Text>() })
                    require(!string.IsNullOrWhiteSpace(label.text) && label.cachedTextGenerator.lineCount == 1 &&
                        label.cachedTextGenerator.characterCountVisible >= label.text.Length,
                        $"Expense label must fit on one line: {label.text}");
            }
            var offer = sponsor.OffersOn(day).First();
            long cash = league.Balance;
            int credits = league.Communication.AvailableCredit;
            press("Open League Sponsors");
            foreach (var step in capture("League")) yield return step;
            press("Sign League Sponsor 0");
            foreach (var step in capture("Offer")) yield return step;
            require(league.Balance == cash && sponsor.ContractOn(day).Offer == null, "Review must not collect a payment.");
            long amount = sponsor.SigningAmount(offer);
            press("Confirm League Sponsor");
            foreach (var step in capture("Payment")) yield return step;
            require(league.Balance == cash + amount && sponsor.ContractOn(day).Offer.Key == offer.Key,
                "A signed contract must post exactly one payment.");
            cash = league.Balance;
            press("Open Cup Sponsors");
            foreach (var step in capture("Signed")) yield return step;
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
            CheckExpense("Confirm Publicity Expense",
                LegacyTitleGameSettings.FormatMoney(-LegacyOpeningPublicity.Quote(outlet, 2, .1f)),
                LegacyTitleGameSettings.FormatMoney(cash));
            press("Cancel Publicity Expense");
            yield return null;
            require(league.Publicity.Active == null && league.Balance == cash &&
                !button("Publicity 2 Weeks").IsInteractable(), "Cancelling keeps the selected duration and funds.");
            press("Review Publicity Expense");
            yield return null;
            press("Confirm Publicity Expense");
            foreach (var step in capture("Active")) yield return step;
            var campaign = league.Publicity.Active;
            long expense = LegacyOpeningPublicity.Quote(outlet, 2, .1f);
            require(campaign != null && campaign.Platform.Id == outlet.Id && campaign.End == day.AddDays(13) &&
                campaign.Expense == expense && league.Balance == cash - expense && !button("Set Publicity Plan").IsInteractable(),
                "Campaign is active for 14 days and charges the confirmed quote only once.");
            cash = league.Balance;
            press("Publicity History");
            foreach (var step in capture("History")) yield return step;
            press("Close Campaign History");
            yield return null;
            press("Open Endorsements from Publicity");
            foreach (var step in capture("Endorsements")) yield return step;
            press("Open Business Plan Unlock");
            foreach (var step in capture("Unlock")) yield return step;
            var business = league.Endorsements;
            var offers = home.GetComponentsInChildren<Transform>()
                .Where(t => t.name.StartsWith("Unlock Product ", StringComparison.Ordinal)).ToArray();
            require(offers.Length == 51 && offers[0].name == "Unlock Product 11005" && offers[2].name == "Unlock Product 3102",
                "Display the original catalog with investment and endorsement offers in order.");
            var product = LegacyOpeningEndorsements.Products.Single(p => p.Id == (endorsement ? 3102 : 11005));
            var stamina = LegacyOpeningEndorsements.Products.Single(p => p.Id == 3102);
            var segments = offers[2].Find("Active/cost/CostEndurance/UISizeBar/UIbarFront");
            require(segments.GetComponentsInChildren<Image>().Count(image => image.transform.parent == segments) == stamina.Cost,
                "One segment per point of stamina.");
            Button Unlock() => home.GetComponentsInChildren<Transform>().Single(t => t.name == $"Unlock Product {product.Id}")
                .Find("Active/Buy/BtnBuy").GetComponent<Button>();
            ClickStandalone(Unlock());
            foreach (var step in capture("Credit")) yield return step;
            CheckExpense("Confirm Business Plan Unlock", $"-{product.Credit}", credits.ToString());
            press("Cancel Business Plan Unlock");
            yield return null;
            require(league.Communication.AvailableCredit == credits && !business.IsUnlocked(product), "Cancel keeps credits.");
            ClickStandalone(Unlock());
            yield return null;
            press("Confirm Business Plan Unlock");
            foreach (var step in capture("Unlocked")) yield return step;
            require(league.Communication.AvailableCredit == credits - product.Credit && business.IsUnlocked(product) &&
                !Unlock().IsInteractable(), "Unlocking spends the displayed credits once.");
            press("Close Business Plan Unlock");
            foreach (var step in capture("Slots")) yield return step;
            require(business.UnlockedSlot(0, day), "First opening business slot is available.");
            press("Business Slot 0");
            yield return null;
            press($"Assign Product {product.Id}");
            foreach (var step in capture("Assign")) yield return step;
            press("Cancel Business Plan");
            yield return null;
            require(business.ActiveIn(0) == null && cash == league.Balance, "Cancelling preserves funds and the slot.");
            press("Business Slot 0");
            yield return null;
            press($"Assign Product {product.Id}");
            yield return null;
            int playerId = 0;
            int energy = 0;
            if (endorsement)
            {
                require(!button("Start Business Plan").IsInteractable(), "An endorsement requires a player.");
                var player = league.AllPlayerMembers.First(m => business.StartBlock(0, product, m.Id, day).Length == 0);
                playerId = player.Id;
                energy = player.Draft.Endurance;
                var portrait = button($"Endorser {playerId}");
                require(portrait.GetComponentsInChildren<Text>().Any(t => t.name == "name" &&
                    t.text == player.Draft.PlayerIdentity.Nickname && t.cachedTextGenerator.characterCountVisible > 0),
                    "The name under a selectable portrait must be visible.");
                press($"Endorser {playerId}");
                foreach (var step in capture("Profile")) yield return step;
                press("Close Team Member");
                yield return null;
                require(button($"Endorser {playerId}").transform.Find("Bg/select").gameObject.activeInHierarchy,
                    "The selected player survives visiting the profile.");
            }
            foreach (var step in capture("Quote")) yield return step;
            require(button("Start Business Plan").IsInteractable() && cash == league.Balance, "Review charges nothing.");
            press("Start Business Plan");
            foreach (var step in capture("Started")) yield return step;
            if (!endorsement) cash -= product.Cost;
            var plan = business.ActiveIn(0);
            require(plan?.Product == product && plan.member == playerId && plan.Start == day && league.Balance == cash &&
                (!endorsement || league.AllPlayerMembers.Single(p => p.Id == playerId).Draft.Endurance == energy - product.Cost),
                "Confirm exactly one investment cost or stamina deduction.");
            if (endorsement)
                require(home.GetComponentsInChildren<Text>().Any(label => label.name == "name" &&
                    label.text == plan.nickname && label.cachedTextGenerator.characterCountVisible > 0),
                    "Active endorsement must show the selected player.");
            press("Open Business Payments");
            foreach (var step in capture("Installments")) yield return step;
            press("Back To Business Plans");
            yield return null;
            press("Endorsement Sponsors Tab");
            foreach (var step in capture("Return")) yield return step;
            var restored = recoverySave.Load().Restore().League;
            require(league.Balance == cash && day == home.CurrentDate && restored.Balance == cash &&
                restored.LeagueSponsors.ContractOn(day).Offer.Key == offer.Key && restored.Publicity.Active.Expense == expense &&
                restored.Endorsements.IsUnlocked(product) && restored.Communication.AvailableCredit == credits - product.Credit,
                "Recovery must contain the current league sponsor, campaign and credit purchase.");
            require(restored.Endorsements.ActiveIn(0)?.Product == product &&
                restored.Endorsements.ActiveIn(0).member == playerId &&
                (!endorsement || restored.AllPlayerMembers.Single(p => p.Id == playerId).Draft.Endurance == energy - product.Cost),
                "Restored plan keeps the selected player and the actual cost.");
            press("Close Business");
            yield return null;
        }

        private IEnumerable InspectSponsorBrands(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            string[] names = { "Online 8", LegacyTitleGameSettings.Localize("海越", "hai yue"),
                "basketball fire", "JIATONG", "YUNTI", "JIATONG" };
            int[] logos = { 11, 18, 1, 8, 17, 8 };
            long balance = league.Balance;
            Button Logo(int i) => home.GetComponentsInChildren<RectTransform>()
                .Single(row => row.name == $"Cup Sponsor Mail Brand Row {i / 3}").GetChild(i % 3).GetComponent<Button>();
            void Brand(int i, Image icon, Text label)
            {
                require(icon.sprite?.name == "sponsorname" + logos[i] && label.text == names[i] &&
                    label.cachedTextGenerator.vertexCount > 0, "Unexpected sponsor name or icon at " + i);
            }
            void CheckRow(int i, bool selected)
            {
                Transform row = button("Compare Cup Sponsor " + i % 3).transform;
                Brand(i, row.Find("product/icon").GetComponent<Image>(), row.Find("product/name").GetComponent<Text>());
                require(row.Find("select").gameObject.activeInHierarchy == selected,
                    "Comparison must highlight the clicked offer only.");
            }

            if (button("Close Mailbox") == null)
            {
                var mail = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email");
                ClickStandalone(mail.GetComponentInChildren<Button>());
            }
            foreach (var step in capture("Mail")) yield return step;
            for (int i = 0; i < names.Length; i++)
                Brand(i, Logo(i).GetComponent<Image>(), Logo(i).transform.GetChild(0).GetComponent<Text>());
            ClickStandalone(Logo(5));
            foreach (var step in capture("Repeat")) yield return step;
            for (int i = 3; i < 6; i++) CheckRow(i, i == 5);
            press("Switch Cup Sponsor Contract");
            foreach (var step in capture("First")) yield return step;
            for (int i = 0; i < 3; i++) CheckRow(i, i == 0);
            press("Switch Cup Sponsor Contract");
            yield return null;
            CheckRow(5, true);
            press("Back To Cup Sponsors");
            foreach (var step in capture("Business")) yield return step;
            press("Close Business");
            foreach (var step in capture("Acknowledged")) yield return step;
            require(Logo(3).IsInteractable() && Logo(5).IsInteractable() && league.CupSponsors.AvailableOfferCount == 6,
                "Looking at both sets of offers should only acknowledge the letter.");
            ClickStandalone(Logo(3));
            foreach (var step in capture("Second")) yield return step;
            CheckRow(3, true);
            CheckRow(5, false);
            press("Confirm Cup Sponsor Contract");
            foreach (var step in capture("Signed")) yield return step;
            var contract = league.CupSponsors.Active(1);
            require(contract.Offer is { Id: 22, BrandId: 8, SponsorId: 1 } && contract.Remaining == 1 &&
                league.Balance == balance && league.CupSponsors.Active(0).Offer == null,
                "Signing must preserve the sponsor and contract even with duplicate logos.");
            press("Close Business");
            foreach (var step in capture("SignedMail")) yield return step;
            Text Status(int index) => Logo(index).transform.Find("Offer Status").GetComponent<Text>();
            require(Logo(3).IsInteractable() && !Logo(5).IsInteractable() && !Status(0).gameObject.activeSelf &&
                Status(3).text == LegacyTitleGameSettings.Localize("已签约", "Signed") &&
                Status(5).text == LegacyTitleGameSettings.Localize("不可选", "Unavailable") &&
                Status(3).cachedTextGenerator.vertexCount > 0 && Status(5).cachedTextGenerator.vertexCount > 0 &&
                Logo(5).image.color.a < Logo(3).image.color.a, "Distinguish active, signed and unavailable offers.");
            ClickStandalone(Logo(3));
            foreach (var step in capture("Terms")) yield return step;
            require(!button("Compare Cup Sponsor 0").IsInteractable() && button("Confirm Cup Sponsor Contract") == null,
                "Do not sign a second time from the same letter.");
            Debug.Log("Standalone cup brands passed: six names and logos, two JIATONG offers, re-opened contract 22.");
        }
    }
}
#endif
