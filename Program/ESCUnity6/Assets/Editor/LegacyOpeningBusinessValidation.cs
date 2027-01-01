using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateLeagueSponsorBusiness() => ValidateLeagueSponsorFlow(fromMail: false);
        internal static IEnumerator ValidateLeagueSponsorMail()
        {
            var league = ValidateLeagueSponsorFlow(fromMail: true);
            while (league.MoveNext())
                yield return league.Current;
            var cup = ValidateCupSponsorMail();
            while (cup.MoveNext())
                yield return cup.Current;
        }

        private static (LegacyOpeningLeague League, object Offer, Func<LegacyOpeningLeague> Restart)
            TwoSeasonSponsorClub(bool fromMail) => FindSponsorClub(fromMail, offer =>
                (int)ReadRegionalCup(offer, "Months") == 12 && (int)ReadRegionalCup(offer, "PromotionBonus") > 0);

        private static (LegacyOpeningLeague League, object Offer, Func<LegacyOpeningLeague> Restart)
            FindSponsorClub(bool fromMail, Func<object, bool> matches)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2,
                fromMail ? LegacyOpeningConfig.Finance.Rich : LegacyOpeningConfig.Finance.Normal);
            LegacyOpeningLeague league = null;
            object chosen = null;
            int chosenSeed = 0;
            var identity = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            LegacyOpeningLeague OpenClub(int seed)
            {
                var state = new LegacyOpeningLeague(config, identity, seed, 38467);
                state.SelectLeague(config.LeagueId);
                state.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
                state.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.CupSponsorRemind, false);
                state.ConfirmTeam();
                return state;
            }
            for (int seed = 17729; seed < 17829 && chosen == null; seed++)
            {
                chosenSeed = seed;
                league = OpenClub(seed);
                var offers = InvokeRegionalCup(ReadRegionalCup(league, "LeagueSponsors"), "OffersOn",
                    league.OpeningDate.AddDays(1));
                var candidates = RegionalCupItems(offers).ToArray();
                if (!fromMail || candidates.Length == 3)
                    chosen = candidates.FirstOrDefault(matches);
            }
            Require(chosen != null, "The original sponsor pool must offer the requested terms.");
            return (league, chosen, () => OpenClub(chosenSeed));
        }

        private static IEnumerator ValidateLeagueSponsorFlow(bool fromMail)
        {
            var (league, chosen, restart) = TwoSeasonSponsorClub(fromMail);
            var signedDay = league.OpeningDate.AddDays(1);
            if (!fromMail)
                InvokeRegionalCup(ReadRegionalCup(league, "CupSponsors"), "ProcessCalendarDay", signedDay);
            int key = (int)ReadRegionalCup(chosen, "Key");
            int promotion = (int)ReadRegionalCup(chosen, "PromotionBonus");
            long renewal = Convert.ToInt64((int)ReadRegionalCup(chosen, "Money") * (fromMail ? 1.5f : 1f));
            long signing = (long)InvokeRegionalCup(ReadRegionalCup(league, "LeagueSponsors"), "SigningAmount", chosen);
            var options = RegionalCupItems(InvokeRegionalCup(ReadRegionalCup(league, "LeagueSponsors"), "OffersOn", signedDay));
            int offerIndex = Array.FindIndex(options.ToArray(), offer => (int)ReadRegionalCup(offer, "Key") == key);
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            var homeType = typeof(LegacyOpeningHomeView);
            Button ButtonNamed(string name) => home.GetComponentsInChildren<Button>().Single(button => button.name == name);

            const string pendingShortcut = "Review Unclaimed League Payment";
            void Open(DateTime date, bool pending = false)
            {
                homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, date });
                var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>()
                    .Single(item => item.name == (fromMail ? "email" : "business"));
                ((Button)typeof(LegacyOpeningHomeNav).GetField("button", Internal).GetValue(nav)).onClick.Invoke();
                if (fromMail)
                {
                    var inbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
                    ((Dropdown)typeof(LegacyOpeningMailbox).GetField("category", Internal).GetValue(inbox)).value = 4;
                }
                else
                    ButtonNamed(pending ? pendingShortcut : "Open League Sponsors").onClick.Invoke();
            }

            try
            {
                if (fromMail)
                {
                    league = restart();
                    homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, league.OpeningDate });
                    var advance = (Button)homeType.GetField("continueButton", Internal).GetValue(home);
                    var calendar = ContinueSummer2019Calendar(home, advance, signedDay);
                    while (calendar.MoveNext())
                        yield return calendar.Current;
                    var notices = RegionalCupItems(InvokeRegionalCup(league, "LeagueSponsorNotices", signedDay)).ToArray();
                    Require(notices.Length == 1 && (DateTime)ReadRegionalCup(notices[0], "Day") == league.OpeningDate.AddDays(1) &&
                        (bool)ReadRegionalCup(notices[0], "Pending") && ButtonNamed("Confirm League Sponsor Mail").IsInteractable(),
                        "The first Continuing day must issue and open the required sponsor proposal before the opening friendly.");
                }
                (league, _) = Reload(league, signedDay);
                Open(signedDay);
                string signButton = fromMail ? "Sign Sponsor Mail Offer" : "Sign League Sponsor";
                string claimButton = fromMail ? "Claim Sponsor Mail" : "Claim League Sponsor Payment";
                const string statusLabel = "League Sponsor Settlement";
                string Settlement() => home.GetComponentsInChildren<Text>().Single(label => fromMail
                    ? label.name == "information" && label.transform.parent.name == "Sponsor Content_Finance"
                    : label.name == statusLabel).text;
                const string originalMail = "Open League Payment Mail";
                void ReturnFromMail()
                {
                    var inbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
                    Require(inbox != null && ((Dropdown)ReadRegionalCup(inbox, "category")).value == 4 &&
                        CareerButton(home, originalMail) == null, "The payment must open the Sponsor inbox over Business.");
                    ((Button)ReadRegionalCup(inbox, "close")).onClick.Invoke();
                    Require(!inbox.gameObject.activeSelf && CareerButton(home, originalMail) != null,
                        "Closing the inbox must return to the selected payment.");
                }
                long cash = league.Balance;
                Button OfferButton(int index)
                {
                    string name = $"{signButton} {index}";
                    if (!fromMail && !home.GetComponentsInChildren<Button>().Any(button => button.name == name))
                        ButtonNamed("More League Offers").onClick.Invoke();
                    return ButtonNamed(name);
                }
                var selected = OfferButton(offerIndex);
                selected.onClick.Invoke();
                if (fromMail)
                {
                    Canvas.ForceUpdateCanvases();
                    var card = selected.transform;
                    var hint = card.Find("Image1").GetComponent<LegacySponsorSigningHint>();
                    hint.OnPointerEnter(null);
                    var detail = card.Find("Sponsor Signing Hint/content/content").GetComponent<Text>();
                    Require(detail.gameObject.activeInHierarchy && detail.text.Contains("签约报价 " + PublicityTestMoney(signing)) &&
                        detail.text.Contains("每赛季基础款 " + PublicityTestMoney(renewal)) && league.Balance == cash,
                        "Mail and Business must quote the same base and signing payment.");
                    hint.OnPointerExit(null);
                    var visibleCards = home.GetComponentsInChildren<Button>().Where(button =>
                        button.name.StartsWith(signButton, StringComparison.Ordinal)).ToArray();
                    Require(visibleCards.Length == 3 && visibleCards.All(button =>
                            button.transform.Find("product/icon").GetComponent<Image>().sprite) &&
                        league.Balance == cash && card.Find("select").gameObject.activeInHierarchy &&
                        !card.Find("select").GetChild(0).gameObject.activeSelf &&
                        card.Find("product/icon").GetComponent<Image>().sprite?.name.StartsWith("sponsorname", StringComparison.Ordinal) == true &&
                        card.Find("Image1/money").GetComponent<Text>().text == "每赛季基础款" &&
                        card.Find("Image1/money/moneyValue").GetComponent<Text>().text == PublicityTestMoney(renewal) &&
                        card.Find("Image2/bonus/bonusValue").GetComponent<Text>().text == PublicityTestMoney(promotion) &&
                        card.Find("Image2/bonus").GetComponent<Text>().text == "赛季成绩奖金" &&
                        card.Find("Image3/time").GetComponent<Text>().text == "合同时间",
                        "An original league card with a logo and three live contract terms must select without settling cash.");
                    ButtonNamed("Confirm League Sponsor Mail").onClick.Invoke();
                    Require(card.Find("select").GetChild(0).gameObject.activeInHierarchy &&
                        home.GetComponentsInChildren<Text>().Any(label => label.text.Contains("签订了赞助合同")),
                        "Confirm must stamp the selected card and preserve the original signing copy.");
                }
                else
                {
                    var confirm = ButtonNamed("Confirm League Sponsor");
                    Require(league.Balance == cash && confirm.IsInteractable() &&
                        selected.transform.Find("select").gameObject.activeInHierarchy &&
                        selected.transform.Find("Image2/bonus/bonusValue").GetComponent<Text>().text == PublicityTestMoney(promotion),
                        "Choosing a quote must show the actual promotion reward before signing.");
                    ButtonNamed("Open Cup Sponsors").onClick.Invoke();
                    confirm.onClick.Invoke();
                    Require(league.Balance == cash && ButtonNamed("Sign Cup Sponsor 0 0").IsInteractable(),
                        "A hidden league confirmation must not sign while comparing cup offers.");
                    ButtonNamed("Open League Sponsors").onClick.Invoke();
                    Require(confirm.IsInteractable() && selected.transform.Find("select").gameObject.activeInHierarchy,
                        "Returning from the overview must restore the unsigned card and its page.");
                    ButtonNamed("Open Business Publicity").onClick.Invoke();
                    var leagueTab = ButtonNamed("Return to Business Sponsors");
                    Require(leagueTab.transform.Find("Text").GetComponent<Text>().text == "联赛赞助",
                        "Publicity must identify the league quote as the return destination.");
                    leagueTab.onClick.Invoke();
                    Require(confirm.gameObject.activeInHierarchy && confirm.IsInteractable() &&
                        selected.transform.Find("select").gameObject.activeInHierarchy && league.Balance == cash,
                        "Switching tabs must keep the unsigned quote without collecting any money.");
                    OfferButton((offerIndex + 1) % options.Length).onClick.Invoke();
                    ButtonNamed("Close League Sponsors").onClick.Invoke();
                    Open(signedDay);
                    Require(!ButtonNamed("Confirm League Sponsor").IsInteractable() && league.Balance == cash,
                        "Switching offers and closing the panel must discard the unsigned selection.");
                    OfferButton(offerIndex).onClick.Invoke();
                    confirm = ButtonNamed("Confirm League Sponsor");
                    confirm.onClick.Invoke();
                    confirm.onClick.Invoke();
                    Require(home.GetComponentsInChildren<Text>().Any(label => label.name == statusLabel && label.text.Contains("已到账")),
                        "The Business view must display its original signing settlement.");
                    ButtonNamed(originalMail).onClick.Invoke();
                    Require(ButtonNamed($"Sign Sponsor Mail Offer {offerIndex}").transform.Find("select").gameObject.activeInHierarchy &&
                        !ButtonNamed("Confirm League Sponsor Mail").IsInteractable(),
                        "The signing receipt must select the signed brand and disallow signing again.");
                    var details = ButtonNamed("Sponsor Mail Contract Details");
                    Require(details.transform.position != ButtonNamed("Confirm League Sponsor Mail").transform.position &&
                        home.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Any(group =>
                            group.name == "League Sponsor Mail Row" && (string)ReadRegionalCup(group, "Subject") == "联赛赞助签约回执"),
                        "A signed offer must identify the receipt and keep the statement action clear of confirmation.");
                    details.onClick.Invoke();
                    Require(details.GetComponentInChildren<Text>().text == "返回签约信" &&
                        CareerButton(home, "Claim Sponsor Mail") == null &&
                        home.GetComponentsInChildren<Text>().Any(label => label.name == "information" &&
                            label.text.Contains("已到账 " + PublicityTestMoney(signing))),
                        "A first-day statement must include the signing deposit without a claim button.");
                    details.onClick.Invoke();
                    Require(ButtonNamed($"Sign Sponsor Mail Offer {offerIndex}").transform.Find("select").GetChild(0).gameObject.activeInHierarchy &&
                        league.Balance == cash + signing, "Back must restore the original stamp without reposting.");
                    ReturnFromMail();
                }
                Require(league.Balance == cash + signing, "The signed offer must post its original signing amount once.");
                (league, _) = Reload(league, signedDay);
                Open(signedDay);
                Require(league.Balance == cash + signing &&
                    home.GetComponentsInChildren<Button>().Where(button => button.name.StartsWith(signButton, StringComparison.Ordinal))
                        .All(button => !button.IsInteractable()) &&
                    ButtonNamed($"{signButton} {offerIndex}").transform.Find("select").GetChild(0).gameObject.activeInHierarchy,
                    "Reload must preserve the selected contract card and prevent re-signing an active deal.");

                var close = league.RegularSeasonEndDate;
                // Continue started the opening transfer window in the mail route. Resolve its real
                // next-day AI deliveries before the controlled season jumps to the closing date.
                if (fromMail)
                    for (var date = signedDay.AddDays(1); date <= close; date = date.AddDays(1))
                        InvokeRegionalCup(league, "AdvanceAiReserveDeals", date);
                SettleControlledSeason(league, league.RegularFixtures, 1);
                InvokeRegionalCup(league, "AdvanceLeagueSponsors", close);
                InvokeRegionalCup(league, "AdvanceLeagueSponsors", close);
                (league, _) = Reload(league, close);
                Open(close);
                Require(Settlement().Contains("成绩奖金") && (bool)ReadRegionalCup(league, "HasPendingSponsorMail"),
                    "A real champion promoted from the original lower division must receive the configured bonus.");
                if (fromMail)
                {
                    ButtonNamed(claimButton).onClick.Invoke();
                    Require(league.Balance == cash + signing + promotion && CareerButton(home, claimButton) == null &&
                        Settlement().Contains("已到账") && !(bool)ReadRegionalCup(league, "HasPendingSponsorMail"),
                        "A promotion bonus must settle exactly once at the quoted amount.");
                }
                else
                    Require(league.Balance == cash + signing, "Leave the bonus unclaimed until the next season.");

                var july = league.NextSeasonStartDate;
                (league, _) = Reload(league, july);
                InvokeRegionalCup(league, "AdvanceLeagueSponsors", july);
                (league, _) = Reload(league, july);
                Open(july, pending: !fromMail);
                var currentSponsor = ReadRegionalCup(league, "LeagueSponsors");
                var outstanding = RegionalCupItems(InvokeRegionalCup(currentSponsor, "Pending", july));
                Require(outstanding.Length == (fromMail ? 1 : 2),
                    "Only the outstanding payments should be actionable across both entry points.");
                if (!fromMail)
                {
                    Require(Settlement().Contains("成绩奖金") && league.Balance == cash + signing &&
                        home.GetComponentsInChildren<Text>().Any(label => label.name == "League Sponsor Terms" &&
                            label.text.Contains("本合同已到账")), "After reload, open the unpaid bonus in its signed contract.");
                    ButtonNamed("Review League Payment Contract").onClick.Invoke();
                    Require(home.GetComponentsInChildren<Text>().Any(label => label.name == "League Payment Position" &&
                        label.text.Contains("待领 2 笔")), "Both unpaid installments must survive the season boundary.");
                    ButtonNamed("Open Cup Sponsors").onClick.Invoke();
                    var overview = ButtonNamed("Open League Sponsors");
                    var pendingButton = ButtonNamed(pendingShortcut);
                    Require(pendingButton.GetComponentInChildren<Text>().text.Contains("共 2 笔") &&
                        pendingButton.transform.position != overview.transform.position &&
                        league.Balance == cash + signing, "Viewing both sponsors must not claim outstanding payments.");
                    var schedule = ButtonNamed("Review League Season Payments");
                    Require(schedule.GetComponentInChildren<Text>().text == "续季款 · 待领 1 笔" &&
                        schedule.transform.position != pendingButton.transform.position &&
                        schedule.transform.position != overview.transform.position, "Separate 905 from the pending bonus.");
                    schedule.onClick.Invoke();
                    Require(Settlement().Contains("续季赞助款") && CareerButton(home, "Next Unclaimed League Payment") == null &&
                        ButtonNamed(originalMail).IsInteractable(), "The schedule must exclude the older bonus.");
                    ButtonNamed(originalMail).onClick.Invoke();
                    ReturnFromMail();
                    Require(ButtonNamed("League Season Payment 0").transform.Find("Current").gameObject.activeInHierarchy &&
                        league.Balance == cash + signing, "Opening a manual 905 must preserve the schedule and both balances.");
                    ButtonNamed("Review League Payment Contract").onClick.Invoke();
                    ButtonNamed("Review League Payment Contract").onClick.Invoke();
                    ButtonNamed("Previous League Payment").onClick.Invoke();
                    ButtonNamed("Open Cup Sponsors").onClick.Invoke();
                    overview.onClick.Invoke();
                    var renewalType = LegacyOpeningSettings.EmailType.LeagueSponsorNextSeason;
                    league.Settings.SetEmailAutoConfirmed(renewalType, true);
                    ButtonNamed("Next League Payment").onClick.Invoke();
                    var staleClaim = ButtonNamed(claimButton);
                    ButtonNamed("Open Cup Sponsors").onClick.Invoke();
                    Require(!staleClaim.gameObject.activeInHierarchy, "The overview must hide the contract claim.");
                    staleClaim.onClick.Invoke();
                    ButtonNamed("Open League Sponsors").onClick.Invoke();
                    Require(Settlement().Contains("续季赞助款") && league.Balance == cash + signing,
                        "Returning from the overview must preserve the renewal row without a hidden claim.");
                    ButtonNamed("Open Cup Sponsors").onClick.Invoke();
                    pendingButton.onClick.Invoke();
                    Require(Settlement().Contains("成绩奖金") && league.Balance == cash + signing &&
                        home.GetComponentsInChildren<Text>().Any(label => label.name == "League Sponsor Terms" &&
                            label.text.Contains("待领取 " + PublicityTestMoney(renewal + promotion))),
                        "The shortcut must open the earliest unpaid contract without collecting either payment.");
                    ButtonNamed("Review League Payment Contract").onClick.Invoke();
                    ButtonNamed("Next League Payment").onClick.Invoke();
                    ButtonNamed("Open Business Endorsements").onClick.Invoke();
                    ButtonNamed("Endorsement Sponsors Tab").onClick.Invoke();
                    Require(Settlement().Contains("续季赞助款") &&
                        RegionalCupItems(InvokeRegionalCup(currentSponsor, "Pending", july)).Length == 2,
                        "Returning to the renewal must keep both installments pending even with auto-confirm on.");
                    Require(ButtonNamed(originalMail).GetComponentInChildren<Text>().text == "打开并领取" &&
                        league.Balance == cash + signing, "Browsing must disclose automatic collection without triggering it.");
                    league.Settings.SetEmailAutoConfirmed(renewalType, false);
                    ButtonNamed("Previous League Payment").onClick.Invoke();
                    ButtonNamed("Next League Payment").onClick.Invoke();
                    ButtonNamed(originalMail).onClick.Invoke();
                    Require(home.GetComponentsInChildren<Text>().Any(label => label.name == "information" &&
                        label.transform.parent.name == "Sponsor Content_Finance" && label.text.Contains("续季赞助款")) &&
                        league.Balance == cash + signing, "The renewal must open directly without claiming the older bonus.");
                    ReturnFromMail();
                }
                Require(Settlement().Contains("续季赞助款"),
                    "The opening transfer day must queue the original payment for a contract with more than 30 days remaining.");
                var claim = ButtonNamed(claimButton);
                claim.onClick.Invoke();
                Require(!(bool)InvokeRegionalCup(currentSponsor, "TryClaim", outstanding.Last(), july),
                    "Reusing the same pending payment from the other screen must not post it twice.");
                if (!fromMail)
                {
                    claim.onClick.Invoke();
                    Require(league.Balance == cash + signing + renewal && CareerButton(home, claimButton) == null,
                        "Double clicking a renewal must leave the older performance payment untouched.");
                    ButtonNamed("Next Unclaimed League Payment").onClick.Invoke();
                    Require(home.GetComponentsInChildren<Text>().Any(label =>
                            label.name == statusLabel && label.text.Contains("成绩奖金")) &&
                        CareerButton(home, "Next Unclaimed League Payment") == null && league.Balance == cash + signing + renewal,
                        "Jumping past the signing receipt must wrap to the only outstanding payment without claiming it.");
                    ButtonNamed("Next League Payment").onClick.Invoke();
                    ButtonNamed("Open Cup Sponsors").onClick.Invoke();
                    var remaining = ButtonNamed(pendingShortcut);
                    Require(remaining.GetComponentInChildren<Text>().text.Contains("共 1 笔"),
                        "Only the performance payment should remain on the overview.");
                    var signingLink = ButtonNamed("Requirement");
                    Require(signingLink.isActiveAndEnabled && signingLink.GetComponent<Text>().text == "查看签约款 >" &&
                        signingLink.transform.Find("Requirement (1)").GetComponent<Text>().raycastTarget,
                        "The signed overview must link the original title and amount to the signing receipt.");
                    signingLink.onClick.Invoke();
                    Require(Settlement().Contains("签约款") && ButtonNamed("Open League Payment Ledger").GetComponentInChildren<Text>().text ==
                        "查看入账流水", "A signing links to its own transaction even when a performance bonus is pending.");
                    ButtonNamed("Open League Payment Ledger").onClick.Invoke();
                    Require(home.GetComponentsInChildren<Text>().Any(text => text.name == "Finance Season Period" &&
                        text.text.Contains("春季")) && home.GetComponentsInChildren<Text>().Any(text =>
                            text.name == "Finance Transaction 0 2" && text.text == "> 联赛赞助签约款"),
                        "Locate the spring signing from summer without touching the pending bonus.");
                    ButtonNamed("Close Finance").onClick.Invoke();
                    Require(Settlement().Contains("签约款") && league.Balance == cash + signing + renewal,
                        "Close the ledger to return to the signing, not the unclaimed payment.");
                    ButtonNamed("Open Cup Sponsors").onClick.Invoke();
                    var bonusLink = ButtonNamed("TimePrize");
                    Require(bonusLink.IsInteractable() && bonusLink.GetComponent<Text>().text == "查看待领奖金 >" &&
                        bonusLink.transform.Find("Requirement (1)").GetComponent<Text>().raycastTarget,
                        "The signed league card must link directly to its outstanding performance payment.");
                    bonusLink.onClick.Invoke();
                    Require(Settlement().Contains("成绩奖金") && CareerButton(home, "Open League Payment Ledger") == null &&
                        league.Balance == cash + signing + renewal,
                        "The shortcut must leave the paid renewal and locate the remaining bonus.");
                    Require(ButtonNamed($"{signButton} {offerIndex}").transform.Find("select").GetChild(0).gameObject.activeInHierarchy &&
                        CareerButton(home, "Confirm League Sponsor") == null, "A payment must resolve to its locked contract.");
                    var totals = home.GetComponentsInChildren<Text>().Single(label => label.name == "League Sponsor Terms");
                    Require(totals.text.Contains("待领取 " + PublicityTestMoney(promotion)),
                        "Only the remaining promotion payment should be outstanding for this contract.");
                    var staleClaim = ButtonNamed(claimButton);
                    Require(ButtonNamed(originalMail).GetComponentInChildren<Text>().text == "查看原信",
                        "Manual collection must distinguish opening a letter from collecting its payment.");
                    ButtonNamed(originalMail).onClick.Invoke();
                    Require(home.GetComponentsInChildren<Text>().Any(label => label.name == "information" &&
                        label.transform.parent.name == "Sponsor Content_Finance" && label.text.Contains("成绩奖金")) &&
                        league.Balance == cash + signing + renewal,
                        "Opening the pending bonus must target its own notice without claiming another payment.");
                    staleClaim.onClick.Invoke();
                    Require(league.Balance == cash + signing + renewal, "Hidden Business controls must not settle mail.");
                    var mailClaim = ButtonNamed("Claim Sponsor Mail");
                    mailClaim.onClick.Invoke();
                    mailClaim.onClick.Invoke();
                    ReturnFromMail();
                    staleClaim.onClick.Invoke();
                    Require(league.Balance == cash + signing + renewal + promotion &&
                        CareerButton(home, claimButton) == null && Settlement().Contains("已到账") && Settlement().Contains("成绩奖金") &&
                        totals.gameObject.activeInHierarchy && totals.text.Contains("本合同已到账 " + PublicityTestMoney(signing + renewal + promotion)) &&
                        totals.text.Contains("待领取 " + PublicityTestMoney(0)),
                        "Claiming inside a contract must refresh its totals immediately.");
                    ButtonNamed("Review League Payment Contract").onClick.Invoke();
                    Require(CareerButton(home, claimButton) == null && CareerButton(home, "Next Unclaimed League Payment") == null,
                        "Returning to the current sponsor must keep the payment settled.");
                    ButtonNamed("Open Cup Sponsors").onClick.Invoke();
                    remaining.onClick.Invoke();
                    Require(CareerButton(home, pendingShortcut) == null && ButtonNamed("Open League Sponsors").IsInteractable() &&
                        league.Balance == cash + signing + renewal + promotion,
                        "A stale shortcut must stay closed after the final payment.");
                    Require(bonusLink.GetComponent<Text>().text == "查看奖金回执 >", "The same card must now point to the receipt.");
                    bonusLink.onClick.Invoke();
                    Require(Settlement().Contains("已到账") && Settlement().Contains("成绩奖金") &&
                        CareerButton(home, claimButton) == null && league.Balance == cash + signing + renewal + promotion,
                        "The bonus receipt must not reopen collection or jump to the newer renewal.");
                    ButtonNamed("Open Cup Sponsors").onClick.Invoke();
                }
                (league, _) = Reload(league, july);
                InvokeRegionalCup(league, "AdvanceLeagueSponsors", july);
                Require(league.Balance == cash + signing + promotion + renewal &&
                    !RegionalCupItems(InvokeRegionalCup(ReadRegionalCup(league, "LeagueSponsors"), "Pending", july)).Any(),
                    "Signing, promotion and continuation payments must reload once each.");
                var springRows = FinanceRows(FinanceReport(league, league.OpeningDate, july))
                    .Where(row => FinanceKind(row) == "Sponsorship").ToArray();
                var summerRows = FinanceRows(FinanceReport(league, july, july))
                    .Where(row => FinanceKind(row) == "Sponsorship").ToArray();
                Require(springRows.Length == 2 && summerRows.Length == 1 &&
                    springRows.Any(row => (DateTime)ReadRegionalCup(row, "Day") == signedDay && Amount(row, "amount") == signing) &&
                    springRows.Any(row => (DateTime)ReadRegionalCup(row, "Day") == close && Amount(row, "amount") == promotion) &&
                    Amount(summerRows[0], "amount") == renewal,
                    "Claim order must not move a prior-season bonus into the new season or duplicate a ledger entry.");

                SettleControlledSeason(league, league.GetNextSeasonFixtures(july), 12);
                var expires = signedDay.AddMonths(12);
                (league, _) = Reload(league, expires);
                var sponsors = ReadRegionalCup(league, "LeagueSponsors");
                var paid = RegionalCupItems(InvokeRegionalCup(sponsors, "ContractPayments", signedDay, july));
                Require(paid.Length == 3 && paid.All(item => (bool)ReadRegionalCup(item, "paid")) &&
                    springRows.Concat(summerRows).All(item => InvokeRegionalCup(sponsors, "RecordedPayment", item) != null),
                    "All three dated rows must resolve to this contract after reloading, even at expiry.");
                Require(!RegionalCupItems(InvokeRegionalCup(sponsors, "OffersOn", expires)).Any() &&
                    RegionalCupItems(InvokeRegionalCup(sponsors, "OffersOn", expires.AddDays(1))).Any(),
                    "The original six-month season multiplier must reopen offers on the day after contract expiration.");
                if (!fromMail)
                {
                    long beforeReview = league.Balance;
                    var reopened = expires.AddDays(1);
                    var offers = RegionalCupItems(InvokeRegionalCup(sponsors, "OffersOn", reopened));
                    int last = offers.Length - 1;
                    Open(reopened);
                    OfferButton(last).onClick.Invoke();
                    Require(!ButtonNamed(originalMail).IsInteractable(),
                        "An expired paid notice must not redirect to an unrelated letter.");
                    var review = ButtonNamed("Review League Payment Contract");
                    review.onClick.Invoke();
                    Require(ButtonNamed($"{signButton} {offerIndex}").transform.Find("select").GetChild(0).gameObject.activeInHierarchy &&
                        CareerButton(home, "Confirm League Sponsor") == null &&
                        RegionalCupItems(InvokeRegionalCup(sponsors, "SignedOffers", signedDay))
                            .Select(item => (int)ReadRegionalCup(item, "Key"))
                            .SequenceEqual(options.Select(item => (int)ReadRegionalCup(item, "Key"))),
                        "After expiry the payment must still show the signed batch, not the new offers.");
                    ButtonNamed("League Contract Season Payments").onClick.Invoke();
                    Require(ButtonNamed("League Season Payment 0").transform.Find("title").GetComponent<Text>().text
                            .Contains("已入账 " + TeamPrizeDate(july)) &&
                        !ButtonNamed(originalMail).IsInteractable() && ButtonNamed("Open League Payment Ledger").IsInteractable() &&
                        CareerButton(home, claimButton) == null && league.Balance == beforeReview,
                        "With an expired letter the old renewal must retain the posting date and ledger route.");
                    review.onClick.Invoke();
                    review.onClick.Invoke();
                    Require(ButtonNamed($"{signButton} {last}").transform.Find("select").gameObject.activeInHierarchy &&
                        ButtonNamed("Confirm League Sponsor").IsInteractable() && league.Balance == beforeReview,
                        "Returning from the old receipt must preserve the new selection without signing it.");
                    long newAmount = (long)InvokeRegionalCup(sponsors, "SigningAmount", offers[last]);
                    ButtonNamed("Confirm League Sponsor").onClick.Invoke();
                    (league, _) = Reload(league, reopened);
                    Open(reopened);
                    ButtonNamed("Previous League Payment").onClick.Invoke();
                    ButtonNamed("Review League Payment Contract").onClick.Invoke();
                    Require(ButtonNamed($"{signButton} {offerIndex}").transform.Find("select").GetChild(0).gameObject.activeInHierarchy &&
                        league.Balance == beforeReview + newAmount && CareerButton(home, claimButton) == null,
                        "After signing a replacement and reloading, the old receipt must remain locked to its own contract.");
                    var nextPayment = ButtonNamed("Next League Payment");
                    string oldReceipt = Settlement();
                    Require(!nextPayment.IsInteractable(), "The old contract must end before the replacement signing.");
                    nextPayment.onClick.Invoke();
                    Require(Settlement() == oldReceipt && home.GetComponentsInChildren<Text>().Any(label =>
                        label.name == "League Sponsor Terms" &&
                        label.text.Contains("本合同已到账 " + PublicityTestMoney(signing + renewal + promotion))),
                        "Even a stale click must not cross the contract boundary or include replacement income.");
                    ButtonNamed("Review League Payment Contract").onClick.Invoke();
                    Require(nextPayment.IsInteractable(), "Back must restore navigation through all payments.");
                    nextPayment.onClick.Invoke();
                    Require(Settlement().Contains("签约款") && home.GetComponentsInChildren<Text>().Any(label =>
                        label.name == "League Payment Amount" && label.text == PublicityTestMoney(newAmount)) &&
                        league.Balance == beforeReview + newAmount, "The next receipt must be the new signing, paid only once.");
                }
                Debug.Log($"League sponsors passed through {(fromMail ? "the inbox" : "Business")}: signing, promotion, transfer-window payment and expiry without duplicate income.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
            yield return null;
        }

        private static IEnumerator ValidateCupSponsorMail()
        {
            var league = CreateLeague();
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.CupSponsorRemind, true);
            var day = league.OpeningDate.AddDays(1);
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            Button Action(string name) => home.GetComponentsInChildren<Button>()
                .Single(button => button.name == name);
            void Show() => InvokeRegionalCup(home, "Show", league, day);
            try
            {
                InvokeRegionalCup(home, "Show", league, league.OpeningDate);
                var advance = (Button)typeof(LegacyOpeningHomeView).GetField("continueButton", Internal).GetValue(home);
                var calendar = ContinueSummer2019Calendar(home, advance, day);
                while (calendar.MoveNext())
                    yield return calendar.Current;
                var source = ReadRegionalCup(league, "CupSponsors");
                var letters = RegionalCupItems(InvokeRegionalCup(source, "Reminders", day)).ToArray();
                Require(letters.Length == 1 && (bool)ReadRegionalCup(source, "HasPendingMail") &&
                    ((int[])ReadRegionalCup(letters[0], "sponsorIds")).Length == 6,
                    "The first January calendar day must deliver the six actual original cup-sponsor options.");
                Canvas.ForceUpdateCanvases();
                var rows = home.GetComponentsInChildren<RectTransform>().Where(rect =>
                    rect.name.StartsWith("Cup Sponsor Mail Brand Row ", StringComparison.Ordinal)).ToArray();
                var logoNames = rows.SelectMany(row => row.Cast<Transform>()).Select(brand => brand.GetComponent<Image>().sprite?.name).ToArray();
                Require(rows.Length == 2 && rows.All(row => row.childCount == 3) &&
                    logoNames.All(name => name?.StartsWith("sponsorname", StringComparison.Ordinal) == true) &&
                    logoNames.Distinct().Count() == 6 &&
                    Action("Confirm Cup Sponsor Mail").IsInteractable() && Action("Choose Cup Sponsor").IsInteractable(),
                    "The original two rows must display six distinct actual brand logos and both footer actions.");
                long balance = league.Balance;
                var (pending, _) = Reload(league, day);
                Action("Confirm Cup Sponsor Mail").onClick.Invoke();
                Require(!Action("Confirm Cup Sponsor Mail").IsInteractable() && league.Balance == balance &&
                    !(bool)ReadRegionalCup(source, "HasPendingMail"),
                    "Acknowledging the cup notice must leave every contract unsigned.");
                (league, _) = Reload(league, day);
                Show();
                var email = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(item => item.name == "email");
                ((Button)typeof(LegacyOpeningHomeNav).GetField("button", Internal).GetValue(email)).onClick.Invoke();
                Require(!Action("Confirm Cup Sponsor Mail").IsInteractable(), "Reload must preserve the cup notice response.");
                (league, _) = Reload(pending, day);
                Show();
                Action("Choose Cup Sponsor").onClick.Invoke();
                Require(home.GetComponentsInChildren<Button>().Any(button => button.name == "Open League Sponsors") &&
                    !(bool)ReadRegionalCup(ReadRegionalCup(league, "CupSponsors"), "HasPendingMail") && league.Balance == balance,
                    "Choose sponsor must acknowledge the pending notice and open Business without signing.");
                Action("Close Business").onClick.Invoke();
                Require(!Action("Confirm Cup Sponsor Mail").IsInteractable(),
                    "Closing Business must reopen the same acknowledged cup letter.");

                Button Brand(int index) => home.GetComponentsInChildren<RectTransform>()
                    .Single(row => row.name == $"Cup Sponsor Mail Brand Row {index / 3}")
                    .GetChild(index % 3).GetComponent<Button>();
                object CupSource() => ReadRegionalCup(league, "CupSponsors");
                object Contract(int slot) => RegionalCupItems(ReadRegionalCup(InvokeRegionalCup(CupSource(), "Capture"),
                    "contracts")).ElementAt(slot);
                var offer = RegionalCupItems(InvokeRegionalCup(CupSource(), "Offers", 1)).ElementAt(2);
                int offerId = (int)ReadRegionalCup(offer, "Id");
                int uses = (int)ReadRegionalCup(offer, "Uses");
                (league, _) = Reload(pending, day);
                Show();
                Brand(5).onClick.Invoke();
                Action("Switch Cup Sponsor Contract").onClick.Invoke();
                Action("Compare Cup Sponsor 1").onClick.Invoke();
                Action("Switch Cup Sponsor Contract").onClick.Invoke();
                Require(Action("Compare Cup Sponsor 2").transform.Find("select").gameObject.activeInHierarchy &&
                    !(bool)ReadRegionalCup(CupSource(), "HasPendingMail") &&
                    (int)ReadRegionalCup(Contract(1), "id") == 0,
                    "The last logo must preselect the third offer in slot two without signing.");
                Action("Back To Cup Sponsors").onClick.Invoke();
                Action("Close Business").onClick.Invoke();
                Require(Brand(4).IsInteractable() && Brand(5).IsInteractable(),
                    "Returning without signing must leave the original offers available.");
                Brand(5).onClick.Invoke();
                var sign = Action("Confirm Cup Sponsor Contract");
                sign.onClick.Invoke();
                sign.onClick.Invoke();
                Action("Close Business").onClick.Invoke();
                Require((int)ReadRegionalCup(Contract(0), "id") == 0 &&
                    (int)ReadRegionalCup(Contract(1), "id") == offerId &&
                    (int)ReadRegionalCup(Contract(1), "remaining") == uses &&
                    Brand(0).IsInteractable() && !Brand(3).IsInteractable() && !Brand(4).IsInteractable() &&
                    Brand(5).IsInteractable() && league.Balance == balance,
                    "Signing must only retire competing offers in that slot without charging a use or paying cash.");
                Brand(5).onClick.Invoke();
                Require(!sign.gameObject.activeInHierarchy && !Action("Compare Cup Sponsor 0").IsInteractable(),
                    "The signed brand must reopen read-only terms.");
                Action("Back To Cup Sponsors").onClick.Invoke();
                Action("Close Business").onClick.Invoke();
                (league, _) = Reload(league, day);
                var savedLetter = RegionalCupItems(InvokeRegionalCup(CupSource(), "Reminders", day)).Single();
                Require((int)ReadRegionalCup(Contract(1), "id") == offerId &&
                    (int)ReadRegionalCup(Contract(1), "remaining") == uses &&
                    (bool)ReadRegionalCup(savedLetter, "acknowledged") &&
                    InvokeRegionalCup(CupSource(), "MailTarget", savedLetter, offerId, day) != null,
                    "Reload must keep the signed contract linked to the acknowledged original letter.");
                Show();
                ((Button)typeof(LegacyOpeningHomeNav).GetField("button", Internal).GetValue(email)).onClick.Invoke();
                Require(Brand(5).IsInteractable() && !Brand(4).IsInteractable() &&
                    !Action("Confirm Cup Sponsor Mail").IsInteractable(),
                    "Reopening the inbox must restore the signed logo and disable competing offers.");
                var nextMonth = new DateTime(day.Year, day.Month, 1).AddMonths(1);
                InvokeRegionalCup(CupSource(), "ProcessCalendarDay", nextMonth);
                Require(InvokeRegionalCup(CupSource(), "MailTarget", savedLetter, offerId, nextMonth) == null &&
                    (int)ReadRegionalCup(Contract(1), "remaining") == uses && league.Balance == balance,
                    "Last month's letter must not link into a later draw even when the same contract ID exists.");

                (league, _) = Reload(pending, day);
                league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.CupSponsorRemind, true);
                (league, _) = Reload(league, day);
                Show();
                double deadline = Time.realtimeSinceStartupAsDouble + 3;
                while (Action("Confirm Cup Sponsor Mail").IsInteractable() && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Require(!Action("Confirm Cup Sponsor Mail").IsInteractable() && Action("Choose Cup Sponsor").IsInteractable() &&
                    league.Balance == balance, "A saved automatic reply must acknowledge the original notice without opening Business or signing.");
                Debug.Log("Original sponsor mail validated: January calendar, six logos, both cup actions, automatic response and checkpoint recovery.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        internal static IEnumerator ValidateCupSponsorBusiness()
        {
            var league = CreateLeague();
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.CupSecretaryEnd, false);
            var registration = new DateTime(2017, 2, 1);
            RegisterRegionalCup(league, registration, 6);
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            var homeType = typeof(LegacyOpeningHomeView);
            void Show(DateTime day) => homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, day });
            Button ButtonNamed(string name) => home.GetComponentsInChildren<Button>().Single(button => button.name == name);
            object Sponsors() => ReadRegionalCup(league, "CupSponsors");
            int Uses(int slot)
            {
                var state = InvokeRegionalCup(Sponsors(), "Capture");
                return (int)ReadRegionalCup(RegionalCupItems(ReadRegionalCup(state, "contracts")).ElementAt(slot), "remaining");
            }

            try
            {
                InvokeRegionalCup(Sponsors(), "ProcessCalendarDay", registration);
                Show(registration);
                var navigation = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(item => item.name == "business");
                var business = (Button)typeof(LegacyOpeningHomeNav).GetField("button", Internal).GetValue(navigation);
                var badge = (Text)typeof(LegacyOpeningHomeNav).GetField("unread", Internal).GetValue(navigation);
                bool ShowsOffers(int count) => badge.transform.parent.gameObject.activeSelf == (count > 0) &&
                    badge.text == count.ToString();
                Require(ShowsOffers(6), "Business must count both unsigned slots before the first visit.");
                Require(business.IsInteractable(), "The original business navigation item must open a working panel.");
                business.onClick.Invoke();
                const string statements = "Review Cup Sponsor Results", mail = "Open Cup Statement Mail";
                bool Visible(string name) => home.GetComponentsInChildren<Button>().Any(button => button.name == name);
                string Statement(string field) => home.GetComponentsInChildren<Text>()
                    .Single(text => text.name == "Cup Statement " + field).text;
                void CloseInbox() => ((Button)ReadRegionalCup(home.GetComponentInChildren<LegacyOpeningMailbox>(), "close")).onClick.Invoke();
                Require(!Visible(statements), "Offers and unsigned slots must not create settlement history.");
                var firstOffers = RegionalCupItems(InvokeRegionalCup(Sponsors(), "Offers", 0)).ToArray();
                var secondOffers = RegionalCupItems(InvokeRegionalCup(Sponsors(), "Offers", 1)).ToArray();
                Require(firstOffers.Length == 3 && secondOffers.Length == 3 &&
                    firstOffers.Concat(secondOffers).Select(offer => ReadRegionalCup(offer, "Id")).Distinct().Count() == 6,
                    "The first original tier must offer three distinct contracts in each of the two slots.");
                var desired = secondOffers.Select((offer, index) => (Offer: offer, Index: index))
                    .First(item => ((int[])ReadRegionalCup(item.Offer, "Ranks"))[0] > 0);
                int bonus = ((int[])ReadRegionalCup(desired.Offer, "Prizes"))[0];
                Require(bonus > 0, "The selected original MINI contract must have a configured cash bonus.");
                ButtonNamed("Sign Cup Sponsor 0 0").onClick.Invoke();
                Require(home.GetComponentsInChildren<Text>().Any(t => t.name == "Cup Sponsor Comparison Hint" &&
                    t.text.Contains("确认领取奖金")), "With auto-confirm off the comparison must explain manual collection.");
                ButtonNamed("Back To Cup Sponsors").onClick.Invoke();
                Require(Uses(0) == 0 && Uses(1) == 0, "Closing a comparison must not accept either contract.");
                ButtonNamed("Sign Cup Sponsor 0 0").onClick.Invoke();
                var switchContract = ButtonNamed("Switch Cup Sponsor Contract");
                switchContract.onClick.Invoke();
                ButtonNamed($"Compare Cup Sponsor {desired.Index}").onClick.Invoke();
                switchContract.onClick.Invoke();
                Require(ButtonNamed("Compare Cup Sponsor 0").transform.Find("select").gameObject.activeSelf &&
                    ShowsOffers(6) && Uses(0) == 0 && Uses(1) == 0,
                    "Browsing both slots must restore the first highlight without signing either offer.");
                var confirm = ButtonNamed("Confirm Cup Sponsor Contract");
                confirm.onClick.Invoke();
                confirm.onClick.Invoke();
                Require(ShowsOffers(3), "Signing twice must retire only the first slot's offers.");
                ButtonNamed("Sign Cup Sponsor 1 0").onClick.Invoke();
                switchContract.onClick.Invoke();
                Require(!confirm.gameObject.activeSelf && !ButtonNamed("Compare Cup Sponsor 0").IsInteractable(),
                    "The other signed slot must open read-only from a live quote.");
                switchContract.onClick.Invoke();
                Require(confirm.gameObject.activeSelf &&
                    ButtonNamed($"Compare Cup Sponsor {desired.Index}").transform.Find("select").gameObject.activeSelf,
                    "Returning from signed terms must restore the highlighted unsigned brand.");
                confirm.onClick.Invoke();
                Require(ShowsOffers(0), "The badge must disappear when both slots are signed.");
                ButtonNamed("Review Cup Sponsor 1").onClick.Invoke();
                Require(!confirm.gameObject.activeInHierarchy &&
                    ButtonNamed("Compare Cup Sponsor 0").transform.Find("mini/moneyValue").GetComponent<Text>().text == PublicityTestMoney(bonus),
                    "A signed contract can be inspected without signing again.");
                ButtonNamed("Back To Cup Sponsors").onClick.Invoke();
                ButtonNamed("Close Business").onClick.Invoke();
                int firstUses = Uses(0), secondUses = Uses(1);
                Require(firstUses > 0 && secondUses == (int)ReadRegionalCup(desired.Offer, "Uses"),
                    "Signing through Home must preserve the configured duration for both contracts.");

                var kickoff = RegionalCupFirstMatch(league, 2017, 6).Date.Date;
                (league, _) = Reload(league, kickoff);
                Show(kickoff);
                Require(ShowsOffers(0), "Reload must not restore retired offers on the home badge.");
                Require(home.TryShowMatchDay(kickoff, _ => false), "The original MINI semifinal must open in pregame.");
                ButtonNamed("Open Match Cup Sponsors").onClick.Invoke();
                Require(!Visible(statements), "Pregame must retain its sponsor selection and never redirect to the inbox.");
                var signedSlot = ButtonNamed("Review Cup Sponsor 1").transform.parent;
                Require(!signedSlot.Find("Num").gameObject.activeSelf && signedSlot.Find("item").gameObject.activeSelf &&
                    signedSlot.Find("item/contractTime/time/seasonCount").GetComponent<Text>().text == secondUses.ToString(),
                    "The reopened contract must replace the offer count with remaining uses.");
                ButtonNamed("Review Cup Sponsor 1").onClick.Invoke();
                switchContract.onClick.Invoke();
                switchContract.onClick.Invoke();
                ButtonNamed("Back To Cup Sponsors").onClick.Invoke();
                Require(!signedSlot.Find("item/select").gameObject.activeSelf, "Back must preserve the first slot selection.");
                ButtonNamed("Review Cup Sponsor 1").onClick.Invoke();
                confirm.onClick.Invoke();
                confirm.onClick.Invoke();
                Require(signedSlot.Find("item/select").gameObject.activeSelf && Uses(1) == secondUses,
                    "Confirming twice must select once without consuming a use.");
                ButtonNamed("Review Cup Sponsor 1").onClick.Invoke();
                confirm.onClick.Invoke();
                Require(!signedSlot.Find("item/select").gameObject.activeSelf && Uses(1) == secondUses,
                    "The selected contract can be deselected from its details before the cup starts.");
                ButtonNamed("Select Cup Sponsor 1").onClick.Invoke();
                ButtonNamed("Open Business Publicity").onClick.Invoke();
                ButtonNamed("Open Endorsements from Publicity").onClick.Invoke();
                var sponsorsTab = ButtonNamed("Endorsement Sponsors Tab");
                Require(sponsorsTab.transform.Find("Text").GetComponent<Text>().text == "杯赛赞助",
                    "Endorsements must point back to this cup.");
                sponsorsTab.onClick.Invoke();
                Require(signedSlot.Find("item/select").gameObject.activeInHierarchy &&
                    ButtonNamed("Select Cup Sponsor 1").IsInteractable() && Uses(1) == secondUses,
                    "The cup selection must survive both business tabs without spending a use.");
                ButtonNamed("Select Cup Sponsor 0").onClick.Invoke();
                Require(!signedSlot.Find("item/select").gameObject.activeSelf, "Switch sponsors after returning.");
                ButtonNamed("Select Cup Sponsor 1").onClick.Invoke();
                ButtonNamed("Close Business").onClick.Invoke();
                var card = home.GetComponentsInChildren<Transform>().Single(t => t.name == "MOBA Cup")
                    .Find("SponsorInfo/Sponsor2/BtnSelect");
                var use = card.GetComponent<Button>();
                Require(use.IsInteractable() && card.Find("Image").gameObject.activeSelf,
                    "Business selection must immediately update the cup page.");
                use.onClick.Invoke();
                Require(!card.Find("Image").gameObject.activeSelf && Uses(1) == secondUses,
                    "Deselect directly without spending a use.");
                use.onClick.Invoke();
                Require(card.Find("Image").gameObject.activeSelf && Uses(1) == secondUses,
                    "Select the second sponsor directly before locking the cup.");

                PlayRegionalGame(league, kickoff, native: false, win: true);
                var oldCheckpoint = InvokeRegionalCup(league, "CaptureCheckpoint", kickoff);
                oldCheckpoint.GetType().GetField("cupSponsors").SetValue(oldCheckpoint, null);
                var decoded = JsonUtility.FromJson(JsonUtility.ToJson(oldCheckpoint), oldCheckpoint.GetType());
                var (oldLeague, _) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(decoded, "Restore");
                var oldFinal = oldLeague.GetDuePlayerFixture(kickoff, _ => false);
                Require(oldFinal != null && !(bool)InvokeRegionalCup(ReadRegionalCup(oldLeague, "CupSponsors"), "CanSelect", oldFinal),
                    "Loading an older mid-cup checkpoint must not reopen sponsor choice for an already started cup.");

                (league, _) = Reload(league, kickoff);
                var final = league.GetDuePlayerFixture(kickoff, _ => false);
                Require(final is { IsCup: true, BestOf: 1 } &&
                    (int)InvokeRegionalCup(Sponsors(), "Selected", final) == 1 &&
                    !(bool)InvokeRegionalCup(Sponsors(), "CanSelect", final) && Uses(1) == secondUses,
                    "Saving after the semifinal must lock the selected contract without consuming it before the cup finishes.");

                Show(kickoff);
                Require(home.TryShowMatchDay(kickoff, _ => false), "The same-day final must still open on the restored date.");
                ButtonNamed("Open Match Cup Sponsors").onClick.Invoke();
                Require(!ButtonNamed("Select Cup Sponsor 0").IsInteractable() &&
                    !ButtonNamed("Select Cup Sponsor 1").IsInteractable(),
                    "The pregame sponsor controls must honor the restored lock.");
                ButtonNamed("Review Cup Sponsor 1").onClick.Invoke();
                Require(!confirm.gameObject.activeInHierarchy, "Restored locked terms must be read-only.");
                ButtonNamed("Back To Cup Sponsors").onClick.Invoke();
                ButtonNamed("Close Business").onClick.Invoke();
                PlayRegionalGame(league, kickoff, native: false, win: true);

                var delivery = kickoff.AddDays(1);
                InvokeRegionalCup(league, "AdvanceOpeningCupThrough", delivery);
                (league, _) = Reload(league, delivery);
                Show(delivery);
                long balance = league.Balance;
                int points = league.CupPoints;
                Require(Uses(0) == firstUses && Uses(1) == secondUses - 1 &&
                    home.GetComponentsInChildren<Text>().Any(label => label.name == "Cup Reward Prize" && label.text == "+" + PublicityTestMoney(14000)) &&
                    home.GetComponentsInChildren<Text>().Any(label => label.name == "Cup Reward Sponsor" && label.text == "+" + PublicityTestMoney(bonus)) &&
                    home.GetComponentsInChildren<Text>().Any(label => label.name == "Cup Reward Total" && label.text == "+" + PublicityTestMoney(14000 + bonus)) &&
                    home.GetComponentsInChildren<Text>().Any(label => label.name == "Cup Sponsor Result" &&
                        label.text.StartsWith((string)ReadRegionalCup(desired.Offer, "DisplayName")) && label.text.Contains("· 达标 · 已用 1 次")),
                    "The actual finish must consume only the selected contract and display its cash in the prize letter.");
                CloseInbox();
                business.onClick.Invoke();
                Require(ButtonNamed(statements).GetComponentInChildren<Text>().text.Contains("1 笔待领"),
                    "The original overview must count pending results separately from the offer badge.");
                ButtonNamed(statements).onClick.Invoke();
                var openMail = ButtonNamed(mail);
                var panel = openMail.transform.parent;
                Require(Statement("Status").StartsWith("待领取") && Statement("Target").Contains("达标") &&
                    panel.Find("item/product/name").GetComponent<Text>().text == (string)ReadRegionalCup(desired.Offer, "DisplayName") &&
                    panel.Find("item/mini").GetComponent<Image>().enabled &&
                    panel.Find("Cup Statement Amount 1/value").GetComponent<Text>().text == PublicityTestMoney(bonus) &&
                    openMail.GetComponentInChildren<Text>().text == "查看奖励信" && !Visible("Confirm Cup Sponsor Contract") &&
                    league.Balance == balance && Uses(1) == secondUses - 1,
                    "Opening the historical offer must not sign it, consume it again or collect the award.");
                openMail.onClick.Invoke();
                openMail.onClick.Invoke();
                Require(league.Balance == balance && !Visible(mail) &&
                    home.GetComponentsInChildren<Text>().Single(t => t.name == "Cup Reward Breakdown").text == "奖金明细",
                    "Opening a manual reward letter from the statement must still wait for confirmation.");
                var collect = ButtonNamed("Confirm Cup Reward");
                collect.onClick.Invoke();
                collect.onClick.Invoke();
                ButtonNamed("Cup Reward Bonus Ledger").onClick.Invoke();
                Require(ButtonNamed("Finance Transaction 0 2").GetComponent<Text>().text.StartsWith("> ") &&
                    home.GetComponentsInChildren<Text>().Single(t => t.name == "Finance Transaction 0 1").text == "赞助收入",
                    "The sponsor amount must open the bonus, not the tournament prize.");
                ButtonNamed("Close Finance").onClick.Invoke();
                CloseInbox();
                Require(Statement("Status").StartsWith("已入账") && ButtonNamed(mail).GetComponentInChildren<Text>().text == "查看回执",
                    "Closing the letter must return to the paid edition.");
                ButtonNamed("Cup Statement Amount 0").onClick.Invoke();
                Require(ButtonNamed("Finance Transaction 0 2").GetComponent<Text>().text.StartsWith("> ") &&
                    home.GetComponentsInChildren<Text>().Single(t => t.name == "Finance Transaction 0 1").text == "赛事奖金",
                    "Business must link the base prize to the tournament category.");
                ButtonNamed("Close Finance").onClick.Invoke();
                Require(Statement("Target").Contains("达标") && Uses(1) == secondUses - 1,
                    "Returning to the edition must not consume the contract again.");
                ButtonNamed(mail).onClick.Invoke();
                Require(!Visible("Confirm Cup Reward"), "Reopening a receipt cannot claim twice.");
                CloseInbox();
                ButtonNamed("Back From Cup Statements").onClick.Invoke();
                Require(!ButtonNamed(statements).GetComponentInChildren<Text>().text.Contains("待领") && ShowsOffers(0),
                    "Collection must clear the pending count without drawing new offers.");
                ButtonNamed("Close Business").onClick.Invoke();
                Require(league.Balance == balance + 14000 + bonus && league.CupPoints == points + 5,
                    "The MINI cash and original sponsor bonus must be paid together exactly once.");
                (league, _) = Reload(league, delivery);
                InvokeRegionalCup(league, "AdvanceOpeningCupThrough", delivery);
                var journal = FinanceRows(FinanceReport(league, league.OpeningDate, delivery))
                    .Where(row => (DateTime)ReadRegionalCup(row, "Day") == delivery).ToArray();
                Require(Amount(journal.Single(row => FinanceKind(row) == "Sponsorship"), "amount") == bonus &&
                    Amount(journal.Single(row => FinanceKind(row) == "TournamentPrize"), "amount") == 14000,
                    "The restored ledger must have exactly one sponsor payment and one tournament prize on the delivery date.");
                Require(league.Balance == balance + 14000 + bonus && Uses(1) == secondUses - 1 &&
                    (int)InvokeRegionalCup(Sponsors(), "Score", delivery) == 5 &&
                    (int)InvokeRegionalCup(Sponsors(), "Score", delivery.AddMonths(4)) == 0,
                    "Reload must preserve payment and contract uses, and the original rolling score must expire.");
                Show(delivery);
                InvokeRegionalCup(home, "OpenFinance");
                ButtonNamed("Open Season Finance").onClick.Invoke();
                foreach (string category in new[] { "Sponsorship", "TournamentPrize" })
                {
                    ButtonNamed("Finance Income " + category).onClick.Invoke();
                    var transaction = ButtonNamed("Finance Transaction 0 2");
                    Require(transaction.enabled && transaction.GetComponent<Text>().text.EndsWith(">"),
                        "Both cash rows must link to the same verified edition.");
                    transaction.onClick.Invoke();
                    Require(!Visible(mail) && Statement("Status").StartsWith("已入账") &&
                        Statement("Target").Contains("达标") && !Visible("Confirm Cup Reward"),
                        "Journal drill-down is read-only.");
                    ButtonNamed("Back From Cup Statements").onClick.Invoke();
                    Require(transaction.gameObject.activeInHierarchy, "Back restores the transaction page.");
                    ButtonNamed("Back To Finance Overview").onClick.Invoke();
                }
                Show(delivery.AddDays(31));
                business.onClick.Invoke();
                ButtonNamed(statements).onClick.Invoke();
                openMail.onClick.Invoke();
                Require(!Visible(mail) && Statement("Status").Contains("原信已归档") &&
                    league.Balance == balance + 14000 + bonus && Uses(1) == secondUses - 1,
                    "The archived statement remains readable without opening another letter or consuming a use.");
                Debug.Log("Cup sponsors passed: six original offers, Home signing, pregame selection and lock, same-day restore, original prize, one consumption and rolling score.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
            yield return null;
        }
    }
}
