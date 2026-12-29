using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using Entry = ESportsClub.Club.LegacyOpeningLeagueSponsors.Entry;
using Funding = ESportsClub.Club.LegacyOpeningLeagueSponsors.Funding;
using Notice = ESportsClub.Club.LegacyOpeningLeagueSponsors.Notice;
using Offer = ESportsClub.Club.LegacyOpeningLeagueSponsors.Offer;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningLeagueSponsorView
    {
        private readonly RectTransform root, panel, tabs;
        private readonly Text heading, status, settlement, paymentAmount, terms, paymentPosition;
        private readonly Text[] tabLabels, amounts;
        private readonly Text[] differences = new Text[3];
        private readonly Button[] contracts;
        private readonly Button claim, previous, next, confirm, nextUnpaid, review, page, openMail, teamResult, ledger;
        private readonly Button seasonPayments, offerMail;
        private readonly RectTransform renewalTemplate;
        private readonly List<Button> renewalRows = new();
        private Entry? renewalSigning;
        private DateTime[] futureRenewals = Array.Empty<DateTime>();
        private readonly Image payer;
        private Offer selected, signed;
        private Offer[] quotes = Array.Empty<Offer>();
        private Entry[] payments = Array.Empty<Entry>();
        private int paymentIndex, firstCard, returnPage;
        private Offer returnSelection;
        private bool reviewing, forPlayoff;
        private DateTime reviewStart;
        private readonly Action changed;
        private LegacyOpeningLeague league;
        private DateTime day;

        internal event Action<LegacyOpeningLeagueSponsors.Notice> PaymentMailRequested;
        internal event Action<Notice, int> OfferMailRequested;
        internal event Action<LegacyOpeningLeagueResultMail.TeamSeason> TeamResultRequested;
        internal event Action<Entry> LedgerRequested;

        internal bool IsOpen => root.gameObject.activeInHierarchy;

        internal LegacyOpeningLeagueSponsorView(Transform parent, Font font, Action changed, Action back, Action close)
        {
            this.changed = changed;
            root = Rect("League Sponsors", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = Color.clear;
            panel = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/business_publicity_shell",
                root, "League Sponsor Panel", font).transform;
            panel.anchoredPosition = Vector2.zero;
            panel.gameObject.SetActive(true);
            panel.Find("Time").gameObject.SetActive(false);
            LegacyOpeningCareerMenu.Bind(panel, "Btn_Close", "Close League Sponsors", () => close());
            heading = panel.Find("Title/Text").GetComponent<Text>();
            heading.name = "League Sponsor Heading";
            tabs = (RectTransform)panel.Find("TabsBg");
            tabLabels = Enumerable.Range(0, 3).Select(i => tabs.Find($"1 ({i})/Text").GetComponent<Text>()).ToArray();
            tabs.Find("1 (3)").gameObject.SetActive(false);
            tabs.Find("1 (4)").gameObject.SetActive(false);
            LegacyOpeningCareerMenu.Bind(tabs, "1 (0)", "Open Cup Sponsors", () => back());
            PrepareCards(panel);

            const string folder = "UI/Club/SponsorMail/";
            var content = LegacyOpeningCareerMenu.Instantiate(folder + "Content_LeagueSponsorGet", panel,
                "Content_LeagueSponsorGet", font);
            content.SetActive(false);
            // Keep the original six cards, showing one row at a time above the payment controls.
            contracts = content.transform.Find("sponsors").GetComponentsInChildren<Button>(true);
            amounts = new Text[contracts.Length];
            for (int i = 0; i < contracts.Length; i++)
            {
                int index = i;
                var card = (RectTransform)contracts[i].transform;
                card.SetParent(panel, false);
                card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
                card.anchoredPosition = new Vector2((i % 3 - 1) * 350, 100);
                card.localScale = new Vector3(0.94f, 0.94f, 1);
                card.name = $"Sign League Sponsor {i}";
                PrepareCards(card);
                contracts[i].onClick.RemoveAllListeners();
                contracts[i].onClick.AddListener(() => Select(index));
                var wheel = new EventTrigger.Entry { eventID = EventTriggerType.Scroll };
                wheel.callback.AddListener(data => ScrollOffers((PointerEventData)data));
                card.gameObject.AddComponent<EventTrigger>().triggers.Add(wheel);
                amounts[i] = Label("League Quote Amount " + i, card, font, "", 18,
                    new Vector2(0, -0.19f), new Vector2(1, -0.01f));
            }

            var controls = LegacyOpeningCareerMenu.Instantiate(folder + "SponsorMailControls", panel,
                "SponsorMailControls", font);
            controls.SetActive(false);
            var template = controls.GetComponentInChildren<Button>(true);
            Button ActionButton(string name, float x, float y, float width, Action action)
            {
                var button = UnityEngine.Object.Instantiate(template, panel, false);
                button.name = name;
                var rect = (RectTransform)button.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2(x, y);
                rect.sizeDelta = new Vector2(width, 42);
                PrepareCards(rect);
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() =>
                {
                    LegacyTitleSettingsView.PlayClick();
                    action();
                });
                return button;
            }

            status = Label("League Sponsor Status", panel, font, "", 21,
                new Vector2(0.03f, 0.83f), new Vector2(0.64f, 0.927f), TextAnchor.MiddleLeft);
            page = ActionButton("More League Offers", 239, 330, 165, FlipPage);
            offerMail = ActionButton("Compare League Offers In Mail", 43, 330, 202, OpenOfferMail);
            confirm = ActionButton("Confirm League Sponsor", 427, 330, 185, Sign);
            seasonPayments = ActionButton("League Contract Season Payments", 427, 330, 185, () =>
            {
                if (seasonPayments.gameObject.activeInHierarchy)
                    ReviewRenewals(reviewing ? reviewStart : league.LeagueSponsors.ContractOn(day).Starts, true);
            });
            terms = Label("League Sponsor Terms", panel, font, "", 18,
                new Vector2(0.03f, 0.22f), new Vector2(0.97f, 0.335f));
            for (int column = 0; column < differences.Length; column++)
            {
                float left = .03f + column * .94f / 3;
                differences[column] = Label("League Offer Difference " + column, panel, font, "", 17,
                    new Vector2(left, .22f), new Vector2(left + .94f / 3, .335f));
            }
            payer = Rect("League Payment Logo", panel, new Vector2(0.03f, 0.102f),
                new Vector2(0.11f, 0.202f)).gameObject.AddComponent<Image>();
            payer.preserveAspect = true;
            payer.raycastTarget = false;
            var finance = LegacyOpeningCareerMenu.Instantiate("UI/Club/mail_content_finance_risk", panel,
                "League Payment Content_Finance", font);
            finance.SetActive(false);
            var row = (RectTransform)finance.transform.Find("Items/item");
            renewalTemplate = UnityEngine.Object.Instantiate(row, finance.transform, false);
            row.SetParent(panel, false);
            row.name = "League Payment Row";
            row.gameObject.SetActive(true);
            PrepareCards(row);
            void Place(RectTransform rect, float left, float bottom, float right, float top)
            {
                rect.anchorMin = new Vector2(left, bottom);
                rect.anchorMax = new Vector2(right, top);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            Place(row, .12f, .1f, .54f, .205f);
            settlement = row.Find("title").GetComponent<Text>();
            settlement.name = "League Sponsor Settlement";
            settlement.alignment = TextAnchor.MiddleLeft;
            Place(settlement.rectTransform, 0, .32f, 1, 1);
            paymentAmount = row.Find("value").GetComponent<Text>();
            paymentAmount.name = "League Payment Amount";
            paymentAmount.alignment = TextAnchor.MiddleLeft;
            Place(paymentAmount.rectTransform, 0, 0, 1, .32f);
            openMail = ActionButton("Open League Payment Mail", -64, -387, 234, OpenPaymentMail);
            teamResult = ActionButton("Open League Payment Team Result", 195, -387, 250, OpenTeamResult);
            previous = ActionButton("Previous League Payment", 77, -304, 48, () => MovePayment(-1));
            Caption(previous, "<");
            paymentPosition = Label("League Payment Position", panel, font, "", 17,
                new Vector2(0.595f, 0.1f), new Vector2(0.745f, 0.205f));
            next = ActionButton("Next League Payment", 295, -304, 48, () => MovePayment(1));
            Caption(next, ">");
            claim = ActionButton("Claim League Sponsor Payment", 427, -304, 185, Claim);
            ledger = ActionButton("Open League Payment Ledger", 427, -304, 185, () =>
            {
                if (IsOpen && !forPlayoff && ledger.gameObject.activeInHierarchy && paymentIndex >= 0 &&
                    payments[paymentIndex].paid)
                    LedgerRequested?.Invoke(payments[paymentIndex]);
            });
            nextUnpaid = ActionButton("Next Unclaimed League Payment", 427, -387, 185, JumpToUnpaid);
            review = ActionButton("Review League Payment Contract", -318, -387, 240, ToggleReview);
            Close();
        }

        private static void Caption(Button button, string text) => button.GetComponentInChildren<Text>(true).text = text;

        internal void BindBusinessTabs(Font font, Action publicity, Action endorsements)
        {
            LegacyOpeningCareerMenu.Bind(tabs, "1 (1)", "Open Business Endorsements", () => endorsements());
            LegacyOpeningCareerMenu.Bind(tabs, "1 (2)", "Open Business Publicity", () => publicity());
        }

        internal void Show(LegacyOpeningLeague state, DateTime date) => Display(state, date, false);

        // Stay over match preparation so closing the contract preserves the selected map and lineup.
        internal void ShowForPlayoff(LegacyOpeningLeague state, DateTime date) => Display(state, date, true);

        private void Display(LegacyOpeningLeague state, DateTime date, bool playoff)
        {
            forPlayoff = playoff;
            root.GetComponent<Image>().color = playoff ? new Color(.025f, .038f, .06f, .88f) : Color.clear;
            tabs.gameObject.SetActive(!forPlayoff);
            heading.text = forPlayoff ? Localize("晋级附加赛 · 联赛赞助", "Promotion playoff · League sponsors") :
                Localize("商业经营 · 联赛赞助", "League sponsors");
            heading.resizeTextForBestFit = true;
            heading.resizeTextMinSize = 14;
            heading.resizeTextMaxSize = 23;
            tabLabels[0].text = Localize("赞助总览", "All sponsors");
            tabLabels[1].text = Localize("投资代言", "Endorsements");
            tabLabels[2].text = Localize("公关推广", "Publicity");
            league = state;
            day = date.Date;
            league.LeagueSponsors.Advance(day);
            Refresh();
            Reveal();
        }

        internal void ResumeTab()
        {
            // A trip through a publicity report can include signing an offer in the inbox.
            // Keep the pending selection unless that batch has actually been signed.
            if (!reviewing && signed == null && league.LeagueSponsors.ContractOn(day) is { Offer: not null } active &&
                active.Ends >= day)
                Refresh();
            else if (paymentIndex >= 0)
            {
                // A payment may have been collected in the inbox while another tab was open.
                LoadPayments(payments[paymentIndex]);
                ShowPayment();
            }
            Reveal();
        }

        private void Reveal()
        {
            var size = root.rect.size;
            float scale = size.x > 0 && size.y > 0 ? Mathf.Min(1, size.x / 1280f, size.y / 910f) : 1;
            panel.localScale = new Vector3(scale, scale, 1);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            if (forPlayoff)
                return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(tabs);
            var highlight = (RectTransform)tabs.Find("Btn_Select");
            highlight.GetComponent<Image>().raycastTarget = false;
            var current = (RectTransform)tabLabels[0].transform.parent;
            highlight.anchoredPosition = current.anchoredPosition;
            highlight.sizeDelta = current.sizeDelta;
        }

        internal void Close() => root.gameObject.SetActive(false);

        private void Refresh()
        {
            renewalSigning = null;
            reviewing = false;
            returnSelection = null;
            payments = league.LeagueSponsors.PaymentsOn(day);
            paymentIndex = Array.FindIndex(payments, item => !item.paid);
            if (paymentIndex < 0)
                paymentIndex = payments.Length - 1;
            ShowContract();
            ShowPayment();
        }

        private void ShowContract()
        {
            var sponsors = league.LeagueSponsors;
            var active = sponsors.ContractOn(reviewing ? reviewStart : day);
            signed = reviewing || day <= active.Ends ? active.Offer : null;
            selected = null;
            quotes = signed == null ? sponsors.OffersOn(day).ToArray() : sponsors.SignedOffers(active.Starts);
            firstCard = signed == null ? 0 : Array.FindIndex(quotes, offer => offer.Key == signed.Key) / 3 * 3;
            confirm.gameObject.SetActive(signed == null && quotes.Length > 0);
            Caption(confirm, Localize("确认签约", "Sign contract"));
            bool canCompare = OfferNotice().HasValue;
            offerMail.gameObject.SetActive(canCompare);
            Caption(offerMail, Localize("在原信比较", "Compare in mail"));
            status.rectTransform.anchorMax = new Vector2(canCompare ? .43f : .64f, .927f);
            futureRenewals = signed == null ? Array.Empty<DateTime>() : sponsors.RenewalDates(signed, active.Starts, day);
            seasonPayments.gameObject.SetActive(!forPlayoff && signed != null && !renewalSigning.HasValue &&
                (futureRenewals.Length > 0 || sponsors.ContractPayments(active.Starts, day).Any(p => p.kind == Funding.NextSeason)));
            Caption(seasonPayments, Localize("续季款明细", "Season payments"));
            terms.text = Localize("新赛季转会窗口开启时，合同剩余超过 30 天才有续季款。升入上级联赛或夺得超级联赛冠军可获合同约定的成绩奖金。",
                "Season payments require over 30 days left when the transfer window opens. Promotion or a top-flight title earns the listed season bonus.");
            if (signed == null)
            {
                status.text = (active.Offer == null ? "" : active.Offer.DisplayName +
                    Localize($" · 已于 {FormatDate(active.Ends)} 到期\n", $" · Expired {FormatDate(active.Ends)}\n")) +
                    Localize("选择报价后确认签约，首期款立即到账。", "Select an offer and confirm to receive the signing payment.");
            }
            else
            {
                status.text = signed.DisplayName + " · " + FormatDate(active.Starts) + " – " + FormatDate(active.Ends) +
                    (reviewing ? Localize("\n所查款项对应的合同", "\nContract for this payment") : "");
                string amount = FormatMoney(sponsors.SignedAmount(signed, active.Starts));
                terms.text = Localize($"签约款 {amount} 已到账", $"Signing payment received {amount}") +
                    "\n" + Schedule(signed, active.Starts) + "\n" + terms.text;
            }
            for (int i = 0; i < quotes.Length; i++)
            {
                var offer = quotes[i];
                contracts[i].interactable = signed == null;
                LegacyOpeningMailbox.BindLeagueCard(contracts[i].transform, offer, sponsors, offer.DisplayName,
                    signed == null ? (DateTime?)null : active.Starts);
                if (signed != null)
                    amounts[i].text = signed == offer ? Localize("已签约", "Signed") : Localize("未选用", "Not selected");
                else
                {
                    int count = sponsors.RenewalDates(offer, day, day).Length;
                    string renewal = count == 0 ? Localize("无", "None") : $"{FormatMoney(sponsors.RenewalAmount(offer))} × {count}";
                    string amount = FormatMoney(sponsors.SigningAmount(offer));
                    amounts[i].text = Localize($"签约款 {amount}\n剩余续季款 {renewal}",
                        $"On signing {amount}\nFuture season payments {renewal}");
                }
            }
            ShowCards();
        }

        private void ShowCards()
        {
            // The original mail shows both rows together. Keep the draft while inspecting the other row.
            int index = Array.IndexOf(quotes, selected);
            bool comparing = index >= 0 && (index < firstCard || index >= firstCard + 3);
            confirm.interactable = index >= 0 && !comparing && signed == null;
            terms.gameObject.SetActive(!comparing);
            page.gameObject.SetActive(!renewalSigning.HasValue && quotes.Length > 3);
            Caption(page, comparing ? Localize("返回所选", "Back to selection") :
                firstCard == 0 ? Localize("下一页  1/2", "Next  1/2") : Localize("上一页  2/2", "Previous  2/2"));
            for (int column = 0; column < differences.Length; column++)
            {
                int other = firstCard + column;
                var label = differences[column];
                label.gameObject.SetActive(comparing && other < quotes.Length);
                if (label.gameObject.activeSelf)
                    label.text = ComparePayments(quotes[other], selected);
            }
            for (int i = 0; i < contracts.Length; i++)
            {
                bool visible = i < quotes.Length && (renewalSigning.HasValue ? quotes[i] == signed :
                    i >= firstCard && i < firstCard + 3);
                contracts[i].gameObject.SetActive(visible);
                if (!visible)
                    continue;
                ((RectTransform)contracts[i].transform).anchoredPosition =
                    new Vector2(renewalSigning.HasValue ? -350 : (i % 3 - 1) * 350, 100);
                var frame = contracts[i].transform.Find("select");
                frame.gameObject.SetActive(quotes[i] == (signed ?? selected));
                frame.GetChild(0).gameObject.SetActive(quotes[i] == signed);
            }
        }

        private string ComparePayments(Offer candidate, Offer baseline)
        {
            var sponsors = league.LeagueSponsors;
            long Future(Offer offer) => sponsors.RenewalAmount(offer) * sponsors.RenewalDates(offer, day, day).Length;
            string signing = FormatMoney(sponsors.SigningAmount(candidate) - sponsors.SigningAmount(baseline), true);
            string renewal = FormatMoney(Future(candidate) - Future(baseline), true);
            return Localize($"与所选报价相比\n签约款 {signing}\n续季款合计 {renewal}",
                $"Compared with your selection\nOn signing {signing}\nSeason payments total {renewal}");
        }

        private void ScrollOffers(PointerEventData pointer)
        {
            // Scrolling over a quote only browses the other row. A second notch in
            // the same direction must not wrap back or confirm the draft.
            float delta = pointer.scrollDelta.y;
            if (!page.isActiveAndEnabled || delta == 0 || (delta < 0) != (firstCard == 0))
                return;
            pointer.Use();
            FlipPage();
        }

        private void FlipPage()
        {
            if (renewalSigning.HasValue || quotes.Length <= 3)
                return;
            firstCard = firstCard == 0 ? 3 : 0;
            ShowCards();
        }

        private string Schedule(Offer offer, DateTime start)
        {
            var dates = league.LeagueSponsors.RenewalDates(offer, start, day);
            if (dates.Length == 0)
                return Localize("此后无续季款", "No further season payments");
            long total = dates.Length * league.LeagueSponsors.RenewalAmount(offer);
            return Localize($"剩余续季款合计 {FormatMoney(total)}", $"Future season payments total {FormatMoney(total)}") +
                " · " + string.Join(", ", dates.Select(date => FormatDate(date)));
        }

        private void Select(int index)
        {
            if (signed != null || index >= quotes.Length || index < firstCard || index >= firstCard + 3)
                return;
            selected = quotes[index];
            ShowCards();
            string amount = FormatMoney(league.LeagueSponsors.SigningAmount(selected));
            string end = FormatDate(day.AddMonths(selected.Months));
            terms.text = Schedule(selected, day) + "\n" + selected.BonusTerms;
            status.text = selected.DisplayName + Localize($" · 至 {end}\n确认后到账 {amount}", $" · Expires {end}\nReceive {amount} on confirmation");
        }

        private void MovePayment(int delta)
        {
            if (paymentIndex + delta < 0 || paymentIndex + delta >= payments.Length)
                return;
            paymentIndex += delta;
            ShowPayment();
        }

        private void JumpToUnpaid()
        {
            for (int step = 1; step < payments.Length; step++)
            {
                int index = (paymentIndex + step) % payments.Length;
                if (!payments[index].paid)
                {
                    MovePayment(index - paymentIndex);
                    return;
                }
            }
        }

        internal void ReviewFirstUnclaimed()
        {
            // The current statement may be filtered to a different, fully paid contract.
            foreach (var pending in league.LeagueSponsors.Pending(day))
            {
                SetReview(pending, true);
                return;
            }
        }

        internal void ReviewContractPayment(Entry payment)
        {
            if (!IsOpen || forPlayoff)
                return;
            var contract = league.LeagueSponsors.ContractOn(day);
            if (contract.Offer == null || contract.Ends < day || contract.Offer.Key != payment.contract)
                return;
            foreach (var current in league.LeagueSponsors.ContractPayments(contract.Starts, day))
                if (current.kind == payment.kind && current.dayTicks == payment.dayTicks && current.seasonId == payment.seasonId)
                {
                    SetReview(current, true);
                    return;
                }
        }

        private void ToggleReview()
        {
            if (renewalSigning is { } signing)
                SetReview(paymentIndex < 0 ? signing : payments[paymentIndex], true);
            else if (paymentIndex >= 0)
                SetReview(payments[paymentIndex], !reviewing);
        }

        internal void ReviewRenewals(DateTime start, bool fromContract = false)
        {
            if (!IsOpen || forPlayoff)
                return;
            var sponsors = league.LeagueSponsors;
            var contract = sponsors.ContractOn(fromContract && reviewing ? reviewStart : day);
            if (contract.Offer == null || contract.Starts != start || (!fromContract && day > contract.Ends))
                return;
            var records = sponsors.ContractPayments(start, day);
            if (records.Length == 0 || (!records.Any(p => p.kind == Funding.NextSeason) &&
                    sponsors.RenewalDates(contract.Offer, start, day).Length == 0))
                return;
            // The overview shortcut prioritizes outstanding payments even after visiting a paid row.
            var focus = fromContract && paymentIndex >= 0 && payments[paymentIndex].kind == Funding.NextSeason &&
                records.Any(p => p.SamePayment(payments[paymentIndex])) ? payments[paymentIndex] : records[0];
            SetReview(focus, true, records[0]);
        }

        private void SetReview(Entry current, bool showContract, Entry? signing = null)
        {
            if (!reviewing && showContract)
            {
                returnSelection = selected;
                returnPage = firstCard;
            }
            reviewing = showContract;
            renewalSigning = signing;
            if (reviewing)
                reviewStart = league.LeagueSponsors.ContractOn(new DateTime(current.dayTicks)).Starts;
            LoadPayments(current);
            ShowContract();
            if (!reviewing)
            {
                int index = Array.IndexOf(quotes, returnSelection);
                if (index >= 0 && signed == null)
                {
                    firstCard = index / 3 * 3;
                    Select(index);
                }
                if (returnPage != firstCard)
                    FlipPage();
                returnSelection = null;
            }
            ShowPayment();
        }

        private void LoadPayments(Entry current)
        {
            var sponsors = league.LeagueSponsors;
            payments = reviewing ? sponsors.ContractPayments(reviewStart, day) : sponsors.PaymentsOn(day);
            if (renewalSigning.HasValue)
                payments = payments.Where(item => item.kind == Funding.NextSeason).ToArray();
            // Paid and mailRead change on collection. Keep the cursor on the same transaction.
            paymentIndex = Array.FindIndex(payments, item => item.SamePayment(current));
            if (renewalSigning.HasValue && paymentIndex < 0)
            {
                paymentIndex = Array.FindIndex(payments, item => !item.paid);
                if (paymentIndex < 0)
                    paymentIndex = payments.Length - 1;
            }
        }

        private void OpenTeamResult()
        {
            if (!IsOpen || forPlayoff || paymentIndex < 0 || !teamResult.gameObject.activeInHierarchy)
                return;
            if (league.LeagueResultMail.TeamResultForBonus(payments[paymentIndex], day) is { } season)
                TeamResultRequested?.Invoke(season);
        }

        private Notice? OfferNotice()
        {
            // A comparison must never trigger automatic acceptance of the first card.
            if (forPlayoff || signed != null || quotes.Length == 0 || OfferMailRequested == null ||
                league.Settings.IsEmailAutoConfirmed(LegacyOpeningSettings.EmailType.LeagueSponsorGet))
                return null;
            foreach (var notice in league.LeagueSponsors.Notices(day))
                if (notice is { Payment: null, Signed: null, Cup: null })
                    return notice;
            return null;
        }

        private void OpenOfferMail()
        {
            if (offerMail.gameObject.activeInHierarchy && OfferNotice() is { } notice)
                OfferMailRequested?.Invoke(notice, (selected ?? quotes[firstCard]).Key);
        }

        internal void ResumeOffer(int? key)
        {
            // The first contract has no payment cursor until the inbox actually signs it.
            ResumeTab();
            if (signed != null)
            {
                paymentIndex = Array.FindLastIndex(payments, entry => entry.kind == Funding.Signing);
                ShowPayment();
            }
            else if (key.HasValue)
            {
                int index = Array.FindIndex(quotes, offer => offer.Key == key.Value);
                if (index < 0)
                    return;
                firstCard = index / 3 * 3;
                Select(index);
            }
        }

        private void OpenPaymentMail()
        {
            if (!IsOpen || paymentIndex < 0)
                return;
            if (LegacyOpeningMailbox.StatementMail(league, day, payments[paymentIndex]) is { } notice)
                PaymentMailRequested?.Invoke(notice);
            else
                ShowPayment();
        }

        internal void PaymentNotFound()
        {
            ledger.interactable = false;
            Caption(ledger, Localize("未找到对应流水", "Transaction not found"));
        }

        internal void ResumePayment()
        {
            if (paymentIndex < 0)
                return;
            LoadPayments(payments[paymentIndex]);
            // Another offer may have been signed while browsing the inbox.
            if (!reviewing && signed == null && league.LeagueSponsors.ContractOn(day) is { Offer: not null } active &&
                active.Ends >= day)
                ShowContract();
            ShowPayment();
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
        }

        private void ShowPayment()
        {
            previous.gameObject.SetActive(payments.Length > 1);
            next.gameObject.SetActive(payments.Length > 1);
            previous.interactable = paymentIndex > 0;
            next.interactable = paymentIndex + 1 < payments.Length;
            claim.gameObject.SetActive(paymentIndex >= 0 && !payments[paymentIndex].paid);
            Caption(claim, Localize("领取此款", "Claim payment"));
            ledger.gameObject.SetActive(!forPlayoff && LedgerRequested != null && paymentIndex >= 0 &&
                payments[paymentIndex].paid && league.LeagueSponsors.Amount(payments[paymentIndex]) > 0);
            ledger.interactable = true;
            Caption(ledger, Localize("查看入账流水", "View transaction"));
            payer.gameObject.SetActive(paymentIndex >= 0);
            review.gameObject.SetActive(renewalSigning.HasValue || paymentIndex >= 0);
            Caption(review, renewalSigning.HasValue ? Localize("本合同明细", "Contract details") :
                reviewing ? Localize("返回当前赞助", "Back to sponsorship")
                : Localize("查看此款对应合同", "View payment contract"));
            int unpaid = payments.Count(item => !item.paid);
            nextUnpaid.gameObject.SetActive(unpaid > (claim.gameObject.activeSelf ? 1 : 0));
            Caption(nextUnpaid, Localize("下一笔待领", "Next unclaimed"));
            paymentPosition.text = "";
            paymentAmount.gameObject.SetActive(paymentIndex >= 0);
            openMail.gameObject.SetActive(paymentIndex >= 0 && !forPlayoff);
            var season = paymentIndex >= 0 && !forPlayoff && TeamResultRequested != null
                ? league.LeagueResultMail.TeamResultForBonus(payments[paymentIndex], day) : null;
            teamResult.gameObject.SetActive(season != null);
            if (season != null)
                Caption(teamResult, LegacyOpeningMailbox.TeamPrizeAction(league, season));
            foreach (var row in renewalRows)
                row.gameObject.SetActive(false);
            if (renewalSigning.HasValue)
                ShowRenewals();
            if (paymentIndex < 0)
            {
                settlement.text = renewalSigning.HasValue ? Localize("尚未发放续季款", "No season payments issued yet") :
                    Localize("暂无联赛赞助款", "No league sponsor payments");
                return;
            }
            var sponsors = league.LeagueSponsors;
            var payment = payments[paymentIndex];
            LegacyOpeningMailbox.SetFinanceAmount(paymentAmount, sponsors.Amount(payment));
            var mail = LegacyOpeningMailbox.StatementMail(league, day, payment);
            openMail.interactable = mail.HasValue;
            Caption(openMail, mail is not { } notice ? Localize("原信不可用", "Mail unavailable") :
                payment.paid ? Localize("查看回执", "View receipt") :
                league.Settings.IsEmailAutoConfirmed(notice.MailType) ? Localize("打开并领取", "Open & claim") :
                Localize("查看原信", "View original mail"));
            if (reviewing && !renewalSigning.HasValue)
            {
                string paid = FormatMoney(payments.Where(item => item.paid).Sum(sponsors.Amount));
                string pending = FormatMoney(payments.Where(item => !item.paid).Sum(sponsors.Amount));
                terms.text = Localize($"本合同已到账 {paid} · 待领取 {pending}",
                    $"Contract payments · Paid {paid} · Unclaimed {pending}") +
                    "\n" + Schedule(signed, reviewStart);
            }
            payer.sprite = LegacyOpeningMailbox.SponsorLogo(sponsors.PaymentContract(payment).Icon);
            paymentPosition.text = $"{paymentIndex + 1} / {payments.Length}\n" +
                Localize($"待领 {unpaid} 笔", $"{unpaid} unclaimed");
            string kind = sponsors.PaymentDescription(payment);
            var date = payment.LedgerDay;
            settlement.text = FormattableString.Invariant(
                $"{(payment.paid ? Localize("已到账", "Paid") : Localize("待领取", "Unclaimed"))} · {kind}\n{sponsors.PaymentContract(payment).DisplayName} · {FormatDate(date)}");
        }

        private Button CreateRenewalRow(int index)
        {
            var row = UnityEngine.Object.Instantiate(renewalTemplate, panel, false);
            row.name = "League Season Payment " + index;
            row.anchorMin = row.anchorMax = row.pivot = new Vector2(.5f, .5f);
            PrepareCards(row);
            Text Column(string path, float left, float right, TextAnchor alignment)
            {
                var label = row.Find(path).GetComponent<Text>();
                var rect = label.rectTransform;
                rect.anchorMin = new Vector2(left, 0);
                rect.anchorMax = new Vector2(right, 1);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                label.alignment = alignment;
                return label;
            }
            var button = row.gameObject.AddComponent<Button>();
            var strip = Resources.Load<GameObject>("UI/Club/fps_pregame_cup")
                .transform.Find("SponsorInfo/Sponsor1/item/Current/Current");
            var highlight = (RectTransform)UnityEngine.Object.Instantiate(strip, row, false);
            highlight.name = "Current";
            highlight.SetAsFirstSibling();
            highlight.anchorMin = Vector2.zero;
            highlight.anchorMax = Vector2.one;
            highlight.offsetMin = highlight.offsetMax = Vector2.zero;
            highlight.GetComponent<Image>().raycastTarget = false;
            button.targetGraphic = Column("title", 0, .66f, TextAnchor.MiddleLeft);
            Column("value", .66f, 1, TextAnchor.MiddleRight);
            button.onClick.AddListener(() =>
            {
                if (!renewalSigning.HasValue || !button.isActiveAndEnabled || index >= payments.Length)
                    return;
                LegacyTitleSettingsView.PlayClick();
                MovePayment(index - paymentIndex);
            });
            return button;
        }

        private void ShowRenewals()
        {
            // Only issued 905 entries belong to the payment cursor. A forecast is never a claim.
            var sponsors = league.LeagueSponsors;
            long basis = sponsors.RenewalAmount(signed);
            string paid = FormatMoney(payments.Where(p => p.paid).Sum(sponsors.Amount));
            string pending = FormatMoney(payments.Where(p => !p.paid).Sum(sponsors.Amount));
            string future = FormatMoney(basis * futureRenewals.Length);
            status.text = signed.DisplayName + Localize(" · 续季款明细", " · Season payments") +
                "\n" + FormatDate(reviewStart) + " – " + FormatDate(reviewStart.AddMonths(signed.Months));
            terms.text = Localize($"续季款已到账 {paid} · 待领取 {pending} · 预计后续 {future}",
                $"Season payments · Paid {paid} · Unclaimed {pending} · Projected {future}") +
                "\n" + Localize("转会窗口开启时合同剩余超过 30 天才会发放。选择已发放的款项可领取或查账。",
                    "Over 30 days must remain when the transfer window opens. Select an issued payment to claim it or view its transaction.");
            int count = payments.Length + futureRenewals.Length;
            float step = Mathf.Min(98, 334f / Math.Max(1, count));
            for (int i = 0; i < count; i++)
            {
                if (i == renewalRows.Count)
                    renewalRows.Add(CreateRenewalRow(i));
                var button = renewalRows[i];
                var row = (RectTransform)button.transform;
                row.anchoredPosition = new Vector2(173, 247 - i * step);
                row.sizeDelta = new Vector2(652, step - 6);
                var title = (Text)button.targetGraphic;
                var value = row.Find("value").GetComponent<Text>();
                bool issued = i < payments.Length;
                row.Find("Current").gameObject.SetActive(i == paymentIndex);
                button.enabled = button.interactable = issued;
                title.raycastTarget = value.raycastTarget = issued;
                if (issued)
                {
                    var entry = payments[i];
                    string date = FormatDate(new DateTime(entry.dayTicks));
                    string posted = FormatDate(entry.PostingDay(day));
                    title.text = (i == paymentIndex ? "> " : "") + Localize($"发放 {date}", $"Issued {date}") +
                        "\n" + (entry.paid ? Localize($"已入账 {posted}", $"Posted {posted}") :
                            Localize($"待领取 · 领取后入账 {posted}", $"Unclaimed · Claim to post on {posted}"));
                    LegacyOpeningMailbox.SetFinanceAmount(value, sponsors.Amount(entry));
                }
                else
                {
                    string date = FormatDate(futureRenewals[i - payments.Length]);
                    title.text = Localize($"预计发放 {date}", $"Projected for {date}");
                    value.color = title.color;
                    value.text = FormatMoney(basis);
                }
                row.gameObject.SetActive(true);
            }
        }

        private void Sign()
        {
            if (!IsOpen || selected == null || !confirm.interactable || !league.LeagueSponsors.TrySign(selected.Key, day))
                return;
            Refresh();
            paymentIndex = payments.Length - 1;
            ShowPayment();
            changed();
        }

        private void Claim()
        {
            if (!IsOpen || paymentIndex < 0 || !claim.gameObject.activeInHierarchy)
                return;
            bool collected = league.LeagueSponsors.TryClaim(payments[paymentIndex], day);
            LoadPayments(payments[paymentIndex]);
            ShowPayment();
            if (collected)
                changed();
        }
    }
}
