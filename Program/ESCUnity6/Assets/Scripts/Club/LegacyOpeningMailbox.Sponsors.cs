using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using SponsorEntry = ESportsClub.Club.LegacyOpeningLeagueSponsors.Entry;
using Funding = ESportsClub.Club.LegacyOpeningLeagueSponsors.Funding;
using Notice = ESportsClub.Club.LegacyOpeningLeagueSponsors.Notice;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private const int SponsorCategory = 4;
        private readonly Dictionary<(long Day, Funding Kind, int Season), LegacyOpeningMailGroup> sponsorGroups = new();
        private const string SponsorMailResources = "UI/Club/SponsorMail/";
        private static Dictionary<string, Sprite> sponsorLogos;
        private RectTransform sponsorPanel, sponsorFooter, sponsorLeagueContent, sponsorCupContent, sponsorCupItems;
        private readonly List<Transform> sponsorCupRows = new();
        private Button[] sponsorChoices;
        private RectTransform sponsorFinanceContent;
        private Text sponsorConfirmationText;
        private Button sponsorConfirmation, chooseCupSponsor, nextSponsorPayment, sponsorStatement;
        private Button returnToTeamSeason, confirmStatementPayment, locateLeagueOffer;
        private SponsorEntry? statementSelection;
        private (LegacyOpeningLeagueResultMail.TeamSeason Season, int Filter, float Position)? teamSeasonOrigin;
        private bool showingSponsorStatement;
        private Notice? sponsorStatementOrigin;
        private float sponsorStatementPosition;
        private float signedOfferPosition;
        private ScrollRect sponsorScroll;
        private Notice? displayedSponsor;
        private int selectedSponsor;
        // Keep a manual choice across filters and other letters, only for this inbox visit.
        private (DateTime Issued, int Key)? leagueOfferDraft;

        internal event Action SponsorMailChanged;
        internal Func<SponsorEntry, Action, bool> SponsorLedgerRequested { private get; set; }
        internal event Action<LegacyOpeningCupSponsors.Reminder, int> CupSponsorBusinessRequested;
        internal event Action<RectTransform> FirstLeagueSponsorTutorialRequested;

        private Notice? RefreshSponsorGroups()
        {
            foreach (var group in sponsorGroups.Values)
                group.gameObject.SetActive(false);
            if (category.value is not (0 or SponsorCategory))
                return null;

            var visible = league.LeagueSponsorNotices(currentDate)
                .OrderByDescending(notice => notice.Pending).ThenByDescending(notice => notice.Day).ThenBy(notice => notice.IsRead).ToArray();
            foreach (var notice in visible)
            {
                var key = notice.Key;
                if (!sponsorGroups.TryGetValue(key, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = notice.Cup != null ? "Cup Sponsor Mail Row" : "League Sponsor Mail Row";
                    var rect = (RectTransform)group.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                    group.Initialize("赞助", () =>
                    {
                        if (FindSponsorNotice(key) is { } current)
                            OpenSponsorNotice(current);
                    });
                    sponsorGroups.Add(key, group);
                }

                group.gameObject.SetActive(true);
                string date = SponsorMailDate(notice);
                group.SetCategoryLabel(Localize("赞助", "Sponsor"));
                if (notice.Payment is { } payment)
                {
                    var offer = league.LeagueSponsors.PaymentContract(payment);
                    group.Show(true, date, notice.Subject, SponsorName(offer.SponsorId), SponsorLogo(offer.Icon));
                }
                else
                    group.Show(true, date, notice.Subject, SecretaryName, SecretaryPortrait);
                group.SetReadState(notice.IsRead, displayedSponsor?.Key == key);
            }
            return visible.Length > 0 ? visible[0] : null;
        }

        private string SponsorMailDate(Notice notice) => notice.Day == currentDate.Date ? todayLabel :
            string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - notice.Day).Days);

        private Notice? FindSponsorNotice((long Day, Funding Kind, int Season) key) =>
            league.LeagueSponsorNotices(currentDate).Where(notice => notice.Key == key)
                .Select(notice => (Notice?)notice).FirstOrDefault();

        private void LayoutSponsorGroups(ref float y, float gap, bool immediate)
        {
            foreach (var entry in sponsorGroups.OrderByDescending(pair => pair.Key.Day).ThenBy(pair => pair.Key.Kind))
            {
                var group = entry.Value;
                if (!group.gameObject.activeSelf)
                    continue;
                ((RectTransform)group.transform).anchoredPosition = new Vector2(0, -y);
                y += group.StepLayout(immediate) + gap;
            }
        }

        private void HideSponsor()
        {
            if (displayedSponsor is { } notice && sponsorGroups.TryGetValue(notice.Key, out var group))
                group.SetReadState(notice.IsRead, selected: false);
            displayedSponsor = null;
            sponsorStatementOrigin = null;
            SetTeamSeasonReturn(null);
            if (sponsorPanel != null)
                sponsorPanel.gameObject.SetActive(false);
        }

        private void SetTeamSeasonReturn((LegacyOpeningLeagueResultMail.TeamSeason Season, int Filter, float Position)? origin)
        {
            teamSeasonOrigin = origin;
            if (returnToTeamSeason == null)
                return;
            var related = !origin.HasValue && displayedSponsor?.Payment is { } payment
                ? league.LeagueResultMail.TeamResultForBonus(payment, currentDate) : null;
            returnToTeamSeason.gameObject.SetActive(origin.HasValue || related != null);
            if (origin.HasValue)
                returnToTeamSeason.GetComponentInChildren<Text>(true).text =
                    Localize("返回战队赛季结果", "Back to team results");
            else if (related != null)
                returnToTeamSeason.GetComponentInChildren<Text>(true).text = TeamPrizeAction(league, related);
        }

        private void OpenSponsorNotice(Notice notice, Notice? statementOrigin = null, bool restoreStatement = false)
        {
            var source = statementOrigin.HasValue || restoreStatement || displayedSponsor?.Key == notice.Key
                ? teamSeasonOrigin : null;
            HidePlayerReports();
            HideSponsor();
            HideWinterTransfer();
            HideRegistration();
            HideCupReward();
            HidePayroll();
            message.SetActive(false);
            showingFacility = false;
            if (facilityReceipt != null)
                facilityReceipt.transform.parent.gameObject.SetActive(false);
            if (facilityGroup != null && league.FacilityMail is { } facility)
                facilityGroup.SetReadState(facility.ReportRead, selected: false);
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(league.WelcomeMail.IsRead, selected: false);

            if (sponsorPanel == null)
                CreateSponsorPanel();

            bool changed = notice.Cup is { } reminder ? league.CupSponsors.MarkMailRead(reminder) :
                league.LeagueSponsors.MarkMailRead(notice);
            displayedSponsor = FindSponsorNotice(notice.Key) ?? notice;
            sponsorStatementOrigin = statementOrigin;
            if (displayedSponsor is { Signed: not null } signedNotice)
                sponsorGroups[notice.Key].Show(true, SponsorMailDate(signedNotice), signedNotice.Subject, SecretaryName, SecretaryPortrait);
            sponsorGroups[notice.Key].SetReadState(read: true, selected: true);
            sponsorPanel.gameObject.SetActive(true);
            sponsorFooter.gameObject.SetActive(true);
            ShowSponsorContent(displayedSponsor.Value, restoreStatement);
            SetTeamSeasonReturn(source);
            if (restoreStatement)
                sponsorScroll.verticalNormalizedPosition = sponsorStatementPosition;
            RefreshUnreadCount();
            if (changed)
                SponsorMailChanged?.Invoke();
            if (!restoreStatement && notice.Pending && league.Settings.IsEmailAutoConfirmed(notice.MailType))
                StartCoroutine(AutoConfirmSponsor(notice.Key));
            else if (notice is { Pending: true, Cup: null, Payment: null, Signed: null } &&
                notice.Day == league.OpeningDate.AddDays(1) && league.ManagerTutorial.ShouldShow(LegacyManagerTutorial.Sequence.Sponsor))
                FirstLeagueSponsorTutorialRequested?.Invoke(sponsorLeagueContent.Find("sponsors/item1") as RectTransform);
        }

        private IEnumerator AutoConfirmSponsor((long Day, Funding Kind, int Season) key)
        {
            var owner = league;
            yield return null;
            if (league == owner && displayedSponsor is { Pending: true } current && current.Key == key &&
                league.Settings.IsEmailAutoConfirmed(current.MailType) && league.Settings.IsEmailEnabled(current.MailType))
                ConfirmSponsorMail();
        }

        private static string SponsorName(int id) => LegacyOpeningLeagueSponsors.SponsorLabel(id);

        internal static Sprite SponsorLogo(string icon)
        {
            sponsorLogos ??= Resources.LoadAll<Sprite>("UI/UISponsorLogo/SponsorLogo").ToDictionary(sprite => sprite.name);
            return sponsorLogos[icon];
        }

        private static string LeagueBrand(LegacyOpeningLeagueSponsors.Offer offer) => offer.DisplayName;

        private void ShowSponsorContent(Notice notice, bool statement = false)
        {
            // A signed offer is filed on issue day, which can precede the contract by several days.
            var receipt = notice.Payment;
            if (notice.Signed is { } signed)
            {
                var entries = league.LeagueSponsors.ContractPayments(new DateTime(signed.signedTicks), currentDate);
                if (entries.Length > 0 && entries[0].contract == signed.selected)
                    receipt = entries[0];
            }
            statement &= receipt.HasValue;
            showingSponsorStatement = statement;
            statementSelection = null;
            confirmStatementPayment.gameObject.SetActive(false);
            confirmStatementPayment.onClick.RemoveAllListeners();
            bool returning = sponsorStatementOrigin.HasValue;
            bool manualPayment = notice.Payment is { paid: false } && !league.Settings.IsEmailAutoConfirmed(notice.MailType);
            sponsorStatement.gameObject.SetActive(statement || returning || manualPayment || receipt is { paid: true });
            // The released receipt keeps its disabled confirmation on the right after collection.
            var nextPayment = !returning && notice.Payment.HasValue ? NextSponsorPayment(notice) : null;
            ((RectTransform)sponsorStatement.transform).anchoredPosition =
                ((RectTransform)sponsorConfirmation.transform).anchoredPosition -
                (!statement && notice.Payment.HasValue ? new Vector2(nextPayment.HasValue ? 360 : 180, 0) :
                    !statement && !returning && notice.Signed != null ? new Vector2(180, 0) : Vector2.zero);
            sponsorStatement.GetComponentInChildren<Text>(true).text = returning
                ? Localize("返回明细", "Back to details") : statement && notice.Signed != null
                ? Localize("返回签约信", "Back to offer") : statement
                ? Localize("返回收款信", "Back to mail") : Localize("本合同明细", "Contract details");
            sponsorCupContent.gameObject.SetActive(notice.Cup != null);
            bool finance = statement || notice.Payment.HasValue;
            sponsorLeagueContent.gameObject.SetActive(!finance && notice.Cup == null);
            locateLeagueOffer.gameObject.SetActive(false);
            sponsorFinanceContent.gameObject.SetActive(finance);
            nextSponsorPayment.gameObject.SetActive(nextPayment.HasValue);
            nextSponsorPayment.GetComponentInChildren<Text>(true).text =
                nextPayment is { } next && league.Settings.IsEmailAutoConfirmed(next.MailType)
                    ? Localize("打开并领取下一笔", "Open & claim next") : Localize("下一笔待领", "Next unclaimed");
            chooseCupSponsor.gameObject.SetActive(notice.Cup != null);
            chooseCupSponsor.GetComponentInChildren<Text>(true).text = Localize("杯赛赞助", "Cup sponsors");
            sponsorConfirmation.name = notice.Cup != null ? "Confirm Cup Sponsor Mail" :
                notice.Payment is { paid: true } ? "Paid Sponsor Mail" :
                notice.Payment.HasValue ? "Claim Sponsor Mail" : "Confirm League Sponsor Mail";
            var confirm = notice.Pending;
            sponsorConfirmation.gameObject.SetActive(!statement && (notice.Payment.HasValue || !returning));
            sponsorConfirmation.interactable = confirm;
            sponsorConfirmationText.text = confirm ? Localize("确定", "Confirm") :
                notice.Payment.HasValue ? Localize("已领取", "Claimed") : Localize("已确定", "Confirmed");
            if (confirm && notice.Cup == null)
                sponsorConfirmationText.text = notice.Payment.HasValue
                    ? Localize("领取此款", "Claim payment") : Localize("确认签约", "Sign contract");
            sponsorConfirmation.transform.GetChild(1).gameObject.SetActive(confirm);

            if (notice.Cup is { } reminder)
                ShowCupSponsorBrands(reminder);
            else if (finance)
                ShowSponsorPayment(notice, receipt.Value);
            else
                ShowLeagueSponsorChoices(notice);

            var activeContent = notice.Cup != null ? sponsorCupContent :
                finance ? sponsorFinanceContent : sponsorLeagueContent;
            var scrollContent = sponsorScroll.content;
            LayoutRebuilder.ForceRebuildLayoutImmediate(activeContent);
            scrollContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, activeContent.rect.height);
            sponsorScroll.StopMovement();
            if (locateLeagueOffer.gameObject.activeSelf)
                RevealLeagueOffer();
            else
                sponsorScroll.verticalNormalizedPosition = 1;
        }

        private Notice? StatementMail(LegacyOpeningLeagueSponsors.Entry entry) =>
            StatementMail(league, currentDate, entry);

        internal static Notice? StatementMail(LegacyOpeningLeague league, DateTime currentDate,
            LegacyOpeningLeagueSponsors.Entry entry)
        {
            // Signed offers are filed by issue date. A delayed deposit also keeps its original notice date.
            foreach (var mail in league.LeagueSponsorNotices(currentDate))
            {
                if (mail.Payment is { } payment && payment.SamePayment(entry) && payment.paid == entry.paid)
                    return mail;
                if (entry.kind == Funding.Signing && mail.Signed?.signedTicks == entry.dayTicks &&
                    mail.Signed.selected == entry.contract)
                    return mail;
            }
            return null;
        }

        private void ShowSponsorPayment(Notice notice, LegacyOpeningLeagueSponsors.Entry receipt)
        {
            var sponsors = league.LeagueSponsors;
            var offer = sponsors.PaymentContract(receipt);
            var info = sponsorFinanceContent.Find("information").GetComponent<Text>();
            var heading = sponsorFinanceContent.Find("title/Text").GetComponent<Text>();
            var items = sponsorFinanceContent.Find("Items");
            var line = items.GetChild(0);
            // The first statement row doubles as the single receipt line.
            foreach (Transform item in items)
            {
                item.gameObject.SetActive(item == line);
                if (item.Find("Sponsor Statement Action") is { } action)
                {
                    action.gameObject.SetActive(false);
                    action.GetComponent<Button>().onClick.RemoveAllListeners();
                }
                StatementLineWidths(item, false);
                if (item.Find("title").TryGetComponent<Button>(out var oldLink))
                {
                    oldLink.onClick.RemoveAllListeners();
                    oldLink.enabled = false;
                    oldLink.targetGraphic.raycastTarget = false;
                }
            }
            if (showingSponsorStatement)
            {
                var contract = sponsors.ContractOn(new DateTime(receipt.dayTicks));
                var payments = sponsors.ContractPayments(contract.Starts, currentDate);
                string paid = Money(payments.Where(entry => entry.paid).Sum(sponsors.Amount));
                string pending = Money(payments.Where(entry => !entry.paid).Sum(sponsors.Amount));
                info.text = $"{LeagueBrand(offer)} · {LegacyTitleGameSettings.FormatDate(contract.Starts)} – " +
                    LegacyTitleGameSettings.FormatDate(contract.Ends) + "\n" +
                    Localize($"已到账 {paid} · 待领取 {pending}", $"Paid {paid} · Unclaimed {pending}");
                heading.text = Localize("本合同明细", "Contract details");
                // Clone before binding the signing link so inert rows never inherit a live button.
                while (items.childCount < payments.Length)
                    Instantiate(line, items, false);
                for (int i = 0; i < payments.Length; i++)
                {
                    var row = items.GetChild(i);
                    row.gameObject.SetActive(true);
                    var entry = payments[i];
                    bool current = entry.SamePayment(receipt);
                    string marker = current ? "> " : "";
                    string state = entry.paid ? Localize("已到账", "Paid") : Localize("待领取", "Unclaimed");
                    if (!current && StatementMail(entry) is { } mail &&
                        sponsorGroups.TryGetValue(mail.Key, out var target) && target.gameObject.activeSelf)
                    {
                        state = entry.paid ? Localize("查看回执 >", "View receipt >") :
                            league.Settings.IsEmailAutoConfirmed(mail.MailType)
                            ? Localize("打开并领取 >", "Open & claim >") : Localize("查看待领 >", "Open notice >");
                        var titleNode = row.Find("title");
                        var link = titleNode.GetComponent<Button>() ?? titleNode.gameObject.AddComponent<Button>();
                        link.targetGraphic = titleNode.GetComponent<Text>();
                        link.targetGraphic.raycastTarget = true;
                        link.enabled = true;
                        link.onClick.RemoveAllListeners();
                        link.onClick.AddListener(() =>
                        {
                            if (!showingSponsorStatement || displayedSponsor?.Key != notice.Key ||
                                StatementMail(entry) is not { } live || live.Key != mail.Key || !target.gameObject.activeSelf)
                                return;
                            OpenStatementNotice(notice, live);
                        });
                    }
                    string title = marker + LegacyTitleGameSettings.FormatDate(entry.LedgerDay) +
                        $" · {sponsors.PaymentDescription(entry)} · {state}";
                    SetFinanceAmount(SetFinanceLine(row, title), sponsors.Amount(entry));
                    BindStatementAction(row, notice, entry);
                }
                return;
            }
            string date = LegacyTitleGameSettings.FormatDate(notice.Day);
            if (receipt.LedgerDay != notice.Day)
                date += Localize(" · 入账 ", " · Posted ") + FormatDate(receipt.LedgerDay);
            string status = receipt.paid ? Localize("已到账", "Paid") : Localize("待领取", "Unclaimed");
            info.text = $"{notice.Subject} · {date} · {status}\n" + (receipt.paid
                ? Localize($"当前余额 {Money(league.Balance)}", $"Current balance {Money(league.Balance)}")
                : Localize("请领取此款后再继续日程。", "Claim this payment to continue."));
            heading.text = Localize("财政结算", "Finance report");
            var amount = SetFinanceLine(line, $"{LeagueBrand(offer)} · {sponsors.PaymentDescription(receipt)}");
            SetFinanceAmount(amount, sponsors.Amount(receipt));
        }

        // Reserve a separate button between the original title link and right-aligned amount.
        // Blocking 904/905 removes the mail link, never the underlying contract payment.
        private static void StatementLineWidths(Transform row, bool withAction)
        {
            var title = (RectTransform)row.Find("title");
            var value = (RectTransform)row.Find("value");
            title.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, withAction ? 535 : 640);
            value.anchoredPosition = new Vector2(withAction ? -245 : -330, 0);
            value.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, withAction ? 215 : 300);
        }

        private void BindStatementAction(Transform row, Notice origin, SponsorEntry entry)
        {
            if (entry.paid ? SponsorLedgerRequested == null || league.LeagueSponsors.Amount(entry) <= 0
                : !CanReviewPayment(entry))
                return;

            var button = row.Find("Sponsor Statement Action")?.GetComponent<Button>();
            if (button == null)
            {
                button = Instantiate(sponsorConfirmation, row, false);
                button.name = "Sponsor Statement Action";
                button.transform.GetChild(1).gameObject.SetActive(false);
                var rect = (RectTransform)button.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, .5f);
                rect.anchoredPosition = new Vector2(-257, 0);
                rect.sizeDelta = new Vector2(187, 38);
            }
            StatementLineWidths(row, true);
            button.gameObject.SetActive(true);
            button.interactable = true;
            button.onClick.RemoveAllListeners();
            var caption = button.GetComponentInChildren<Text>(true);
            caption.text = entry.paid ? Localize("查看流水", "View transaction") :
                Localize("核对待领款", "Review payment");
            button.onClick.AddListener(() =>
            {
                if (!button.isActiveAndEnabled || !showingSponsorStatement || displayedSponsor?.Key != origin.Key)
                    return;
                if (entry.paid)
                    OpenStatementLedger(origin, entry);
                else
                    ReviewStatementPayment(origin, entry, caption);
            });
        }

        private bool CanReviewPayment(SponsorEntry entry)
        {
            var type = LegacyOpeningLeagueSponsors.PaymentMailType(entry.kind);
            return !entry.paid && entry.kind != Funding.Signing &&
                (!league.Settings.IsEmailEnabled(type) || !league.Settings.IsEmailAutoConfirmed(type));
        }

        private void RefreshStatement(Notice origin)
        {
            float position = sponsorScroll.verticalNormalizedPosition;
            ShowSponsorContent(origin, true);
            sponsorScroll.verticalNormalizedPosition = position;
        }

        private void ReviewStatementPayment(Notice origin, SponsorEntry entry, Text caption)
        {
            bool cancel = statementSelection?.SamePayment(entry) == true;
            RefreshStatement(origin);
            if (cancel || !CanReviewPayment(entry) ||
                !league.LeagueSponsors.Pending(currentDate).Any(candidate => candidate.SamePayment(entry)))
                return;

            statementSelection = entry;
            caption.text = Localize("取消", "Cancel");
            var sponsors = league.LeagueSponsors;
            string amount = Money(sponsors.Amount(entry));
            string postingDate = FormatDate(entry.PostingDay(currentDate));
            sponsorFinanceContent.Find("information").GetComponent<Text>().text =
                $"{LeagueBrand(sponsors.PaymentContract(entry))} · {sponsors.PaymentDescription(entry)} · {amount}\n" +
                Localize($"确认后只领取此款，入账日期为 {postingDate}。", $"Claim only this payment. Posting date {postingDate}.");
            nextSponsorPayment.gameObject.SetActive(false);
            confirmStatementPayment.gameObject.SetActive(true);
            confirmStatementPayment.GetComponentInChildren<Text>(true).text = Localize($"领取 {amount}", $"Claim {amount}");
            confirmStatementPayment.onClick.AddListener(() =>
            {
                if (!confirmStatementPayment.isActiveAndEnabled || !showingSponsorStatement ||
                    displayedSponsor?.Key != origin.Key || statementSelection?.SamePayment(entry) != true)
                    return;
                var notice = StatementMail(entry);
                if (!CanReviewPayment(entry) || !sponsors.TryCollectPayment(entry, currentDate, out var posted))
                {
                    RefreshStatement(origin);
                    return;
                }
                bool rebuild = false;
                if (notice is { } letter && sponsorGroups.TryGetValue(letter.Key, out var group))
                {
                    // A newly settled notice can leave the inbox immediately after day 30.
                    if (letter.Key == origin.Key)
                    {
                        origin = new Notice(letter.Day, posted, true);
                        displayedSponsor = origin;
                    }
                    else
                    {
                        group.SetReadState(true, false);
                        rebuild = FindSponsorNotice(letter.Key) == null && FindSponsorNotice(origin.Key) != null;
                    }
                }
                if (rebuild)
                {
                    var team = teamSeasonOrigin;
                    sponsorStatementPosition = sponsorScroll.verticalNormalizedPosition;
                    RefreshInbox(false, sponsor: origin, restoreSponsorStatement: true);
                    SetTeamSeasonReturn(team);
                }
                else
                    RefreshStatement(origin);
                RefreshUnreadCount();
                SponsorMailChanged?.Invoke();
            });
        }

        private void OpenStatementLedger(Notice origin, SponsorEntry entry)
        {
            var team = teamSeasonOrigin;
            float statement = sponsorScroll.verticalNormalizedPosition;
            float cards = signedOfferPosition;
            ShowSponsorLedger(entry, located =>
            {
                sponsorStatementPosition = statement;
                signedOfferPosition = cards;
                // Finance can settle another payment. An old, newly paid notice may have
                // left the inbox. Only fall back to the signing receipt of this contract.
                var target = FindSponsorNotice(origin.Key);
                if (!target.HasValue)
                {
                    var sponsors = league.LeagueSponsors;
                    var contract = sponsors.ContractOn(new DateTime(entry.dayTicks));
                    var payments = sponsors.ContractPayments(contract.Starts, currentDate);
                    if (payments.Length > 0)
                        target = StatementMail(payments[0]);
                }
                RefreshInbox(false, sponsor: target, restoreSponsorStatement: true);
                if (displayedSponsor.HasValue)
                    SetTeamSeasonReturn(team);
                if (!located && showingSponsorStatement && displayedSponsor.HasValue)
                    sponsorFinanceContent.Find("information").GetComponent<Text>().text = CupLedgerUnavailable;
            });
        }

        private void ShowSponsorLedger(SponsorEntry entry, Action<bool> restorePaper)
        {
            var locate = SponsorLedgerRequested;
            if (locate == null || !entry.paid)
                return;
            ShowMailLedger(back => locate(entry, back), restorePaper);
        }

        private void ShowMailLedger(Func<Action, bool> open, Action<bool> restorePaper)
        {
            // The same mailbox can be reused for a 903 opened from the ledger.
            var sponsorLedger = SponsorLedgerRequested;
            var draft = leagueOfferDraft;
            var prizeLedger = TeamPrizeLedgerRequested;
            var resume = returnToSponsor;
            var source = RestoreEndorsementSource;
            var cup = ReturnToCupSponsors;
            bool cupLedger = allowCupLedger;
            bool endorsements = allowEndorsementActions;
            int filter = category.value;
            float inbox = list.verticalNormalizedPosition;
            void ReturnToMail(bool located)
            {
                gameObject.SetActive(true);
                transform.SetAsLastSibling();
                SetPreparationOverlay(cup != null);
                returnToSponsor = resume;
                RestoreEndorsementSource = source;
                ReturnToCupSponsors = cup;
                SponsorLedgerRequested = sponsorLedger;
                leagueOfferDraft = draft;
                TeamPrizeLedgerRequested = prizeLedger;
                allowCupLedger = cupLedger;
                allowEndorsementActions = endorsements;
                category.SetValueWithoutNotify(filter);
                restorePaper(located);
                list.verticalNormalizedPosition = inbox;
            }

            if (!open(() => ReturnToMail(true)))
                ReturnToMail(false);
        }

        private void OpenStatementNotice(Notice origin, Notice target)
        {
            sponsorStatementPosition = sponsorScroll.verticalNormalizedPosition;
            OpenSponsorNotice(target, origin);
        }

        private Notice? NextSponsorPayment(Notice current)
        {
            var pending = league.LeagueSponsorNotices(currentDate)
                .Where(item => item.Payment is { paid: false }).OrderByDescending(item => item.Day).ToArray();
            if (pending.Length == 0)
                return null;
            int index = Array.FindIndex(pending, item => item.Key == current.Key);
            var next = pending[(index + 1) % pending.Length];
            return next.Key != current.Key && sponsorGroups.TryGetValue(next.Key, out var group) &&
                group.gameObject.activeSelf ? next : null;
        }

        private void ShowLeagueSponsorChoices(Notice notice)
        {
            var sponsors = league.LeagueSponsors;
            var choices = sponsors.MailOffers(notice);
            selectedSponsor = notice.Signed?.selected ?? (choices.Count == 0 ? 0 : choices[0].Key);
            if (DraftOfferKey(notice) is int draft && choices.Any(offer => offer.Key == draft))
                selectedSponsor = draft;
            locateLeagueOffer.gameObject.SetActive(choices.Count > 3);
            locateLeagueOffer.GetComponentInChildren<Text>(true).text = notice.Signed == null
                ? Localize("定位所选报价", "Find selection") : Localize("定位已签报价", "Find signed offer");
            var instructions = sponsorLeagueContent.Find("description").GetComponent<Text>();
            if (notice.Signed != null)
            {
                var signed = choices.Single(offer => offer.Key == selectedSponsor);
                string brand = LeagueBrand(signed);
                string amount = Money(sponsors.SignedAmount(signed, new DateTime(notice.Signed.signedTicks)));
                instructions.text = Localize($"与{brand}签订了赞助合同，签约款 {amount} 已到账。",
                    $"You signed with {brand} and received {amount}.");
            }
            sponsorLeagueContent.Find("sponsors/item2").gameObject.SetActive(choices.Count > 3);
            for (int i = 0; i < sponsorChoices.Length; i++)
            {
                var button = sponsorChoices[i];
                button.gameObject.SetActive(i < choices.Count);
                if (i >= choices.Count)
                    continue;
                int index = i;
                var offer = choices[index];
                button.interactable = notice.Signed == null;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => SelectSponsorChoice(choices, index));
                BindLeagueCard(button.transform, offer, sponsors, SponsorName(offer.SponsorId),
                    notice.Signed == null ? (DateTime?)null : new DateTime(notice.Signed.signedTicks));
            }
            RefreshSponsorChoiceHighlights(choices, notice.Signed != null);
        }

        internal static void BindLeagueCard(Transform card, LegacyOpeningLeagueSponsors.Offer offer,
            LegacyOpeningLeagueSponsors sponsors, string brand, DateTime? signedDay)
        {
            var product = card.Find("product");
            product.Find("icon").GetComponent<Image>().sprite = SponsorLogo(offer.Icon);
            product.Find("name").GetComponent<Text>().text = brand;
            var badge = product.Cast<Transform>().Single(child => child.name.StartsWith("true", StringComparison.Ordinal));
            badge.gameObject.SetActive(offer.SponsorId > 100);
            badge.Find("Text").GetComponent<Text>().text = Localize("真实赞助商", "Real sponsor");

            var row = card.Find("Image1");
            var title = row.Find("money").GetComponent<Text>();
            long basis = sponsors.RenewalAmount(offer);
            long signing = sponsors.QuoteSigningAmount(offer, signedDay);
            // Show the actual difference after rounding. Only signing includes the bonus.
            string extra = Money(signing - basis);
            title.text = Localize("每赛季基础款", "Season base");
            row.Find("money/moneyValue").GetComponent<Text>().text =
                signing > basis ? $"{Money(basis)} (+{extra})" : Money(basis);
            if (!row.TryGetComponent<LegacySponsorSigningHint>(out var hint))
                hint = row.gameObject.AddComponent<LegacySponsorSigningHint>();
            hint.Bind(card, title.font, Localize(
                $"每赛季基础款 {Money(basis)}\n好感加成（仅签约时） +{extra}\n签约报价 {Money(signing)}",
                $"Season base {Money(basis)}\nOne-time relations bonus +{extra}\nSigning offer {Money(signing)}"));
            card.Find("Image2/bonus").GetComponent<Text>().text = LegacyOpeningLeagueSponsors.PaymentLabel(Funding.Promotion);
            card.Find("Image2/bonus/bonusValue").GetComponent<Text>().text = offer.PromotionBonus == 0
                ? Localize("无", "None") : Money(offer.PromotionBonus);
            card.Find("Image3/time").GetComponent<Text>().text = Localize("合同时间", "Term");
            card.Find("Image3/time/seasonCount").GetComponent<Text>().text = offer.TermLabel;
        }

        private void RevealLeagueOffer()
        {
            if (!locateLeagueOffer.gameObject.activeInHierarchy)
                return;
            int index = Array.FindIndex(sponsorChoices, button => button.gameObject.activeSelf &&
                button.transform.Find("select").gameObject.activeSelf);
            if (index < 0)
                return;
            sponsorScroll.StopMovement();
            sponsorScroll.verticalNormalizedPosition = index >= 3 ? 0 : 1;
        }

        internal int? DraftOfferKey(Notice origin) =>
            origin is { Cup: null, Payment: null, Signed: null } && leagueOfferDraft is { } draft &&
            draft.Issued == origin.Day && !league.Settings.IsEmailAutoConfirmed(origin.MailType) ? draft.Key : null;

        internal void FocusDraftOffer(Notice origin, int key)
        {
            if (displayedSponsor is not { Cup: null, Payment: null, Signed: null } current ||
                current.Key != origin.Key || league.Settings.IsEmailAutoConfirmed(current.MailType))
                return;
            var choices = league.LeagueSponsors.MailOffers(origin);
            for (int i = 0; i < choices.Count; i++)
            {
                if (choices[i].Key != key)
                    continue;
                SelectSponsorChoice(choices, i);
                RevealLeagueOffer();
                return;
            }
        }

        private void SelectSponsorChoice(IReadOnlyList<LegacyOpeningLeagueSponsors.Offer> offers, int index)
        {
            if (displayedSponsor is not { Cup: null, Payment: null, Signed: null } notice ||
                !sponsorLeagueContent.gameObject.activeInHierarchy)
                return;
            selectedSponsor = offers[index].Key;
            if (!league.Settings.IsEmailAutoConfirmed(notice.MailType))
                leagueOfferDraft = (notice.Day, selectedSponsor);
            RefreshSponsorChoiceHighlights(offers, false);
        }

        private void RefreshSponsorChoiceHighlights(IReadOnlyList<LegacyOpeningLeagueSponsors.Offer> offers, bool signed)
        {
            for (int index = 0; index < offers.Count; index++)
            {
                bool selected = offers[index].Key == selectedSponsor;
                if (selected && !signed)
                {
                    var sponsors = league.LeagueSponsors;
                    var offer = offers[index];
                    string amount = Money(sponsors.SigningAmount(offer));
                    int count = sponsors.RenewalDates(offer, currentDate, currentDate).Length;
                    string renewal = count == 0 ? Localize("无", "None") : $"{Money(sponsors.RenewalAmount(offer))} × {count}";
                    sponsorLeagueContent.Find("description").GetComponent<Text>().text = Localize(
                        $"已选 {LeagueBrand(offer)} · 签约即得 {amount} · 续季款 {renewal}",
                        $"Selected {LeagueBrand(offer)} · On signing {amount} · Future season payments {renewal}") +
                        "\n" + offer.BonusTerms;
                }
                var frame = sponsorChoices[index].transform.Find("select");
                frame.gameObject.SetActive(selected);
                frame.GetChild(0).gameObject.SetActive(selected && signed);
            }
        }

        private void ShowCupSponsorBrands(LegacyOpeningCupSponsors.Reminder reminder)
        {
            var offers = league.CupSponsors.MailOffers(reminder);
            bool hasTarget = false;
            int rowCount = (offers.Count + 2) / 3;
            while (sponsorCupRows.Count < rowCount)
            {
                var row = Instantiate(sponsorCupItems.GetChild(0), sponsorCupItems, false);
                row.name = "Cup Sponsor Mail Brand Row " + sponsorCupRows.Count;
                sponsorCupRows.Add(row);
            }
            for (int rowIndex = 0; rowIndex < sponsorCupRows.Count; rowIndex++)
            {
                var row = sponsorCupRows[rowIndex];
                row.gameObject.SetActive(rowIndex < rowCount);
                for (int column = 0; column < row.childCount; column++)
                {
                    int index = rowIndex * 3 + column;
                    var brand = row.GetChild(column);
                    brand.gameObject.SetActive(index < offers.Count);
                    if (index >= offers.Count)
                        continue;
                    var offer = offers[index];
                    var logo = brand.GetComponent<Image>();
                    logo.sprite = SponsorLogo(offer.Icon);
                    var target = league.CupSponsors.MailTarget(reminder, offer.Id, currentDate);
                    hasTarget |= target.HasValue;
                    var button = brand.GetComponent<Button>() ?? brand.gameObject.AddComponent<Button>();
                    button.targetGraphic = logo;
                    button.interactable = target.HasValue;
                    button.onClick.RemoveAllListeners();
                    if (target.HasValue)
                        button.onClick.AddListener(() => OpenCupBrand(reminder, offer.Id));
                    var label = brand.GetChild(0).GetComponent<Text>();
                    label.resizeTextMaxSize = 24;
                    label.resizeTextMinSize = 14;
                    label.resizeTextForBestFit = true;
                    label.text = offer.DisplayName;
                    // Offers can share a logo. Mark each contract separately and reset the reused mail row.
                    logo.color = target.HasValue ? Color.white : new Color32(167, 177, 196, 164);
                    label.color = target.HasValue ? Color.white : new Color32(165, 175, 193, 255);
                    var state = brand.Find("Offer Status")?.GetComponent<Text>();
                    if (state == null)
                    {
                        state = Instantiate(label, brand, false);
                        state.name = "Offer Status";
                        state.resizeTextMaxSize = 20;
                        state.rectTransform.anchoredPosition += Vector2.down * 32;
                    }
                    state.gameObject.SetActive(target is not { Signed: false });
                    state.text = target.HasValue ? Localize("已签约", "Signed") : Localize("不可选", "Unavailable");
                    state.color = target.HasValue ? new Color32(114, 230, 190, 255) : label.color;
                    var badge = brand.GetChild(1);
                    badge.gameObject.SetActive(offer.SponsorId > 100);
                    badge.GetComponentInChildren<Text>(true).text = Localize("真实赞助商", "Real sponsor");
                }
            }
            sponsorCupContent.Find("CupInformation").GetComponent<Text>().text = hasTarget
                ? Localize("点击品牌可确认收信并查看条款，不会自动签约。已签约的合同可再次查看。",
                    "Select a logo to acknowledge this mail and view terms without signing. You can review signed contracts.")
                : Localize("这是历史报价。点击「杯赛赞助」查看当前合同与报价。",
                    "This letter lists past offers. Open Cup sponsors for current contracts and offers.");
        }

        private void ConfirmSponsorMail()
        {
            if (displayedSponsor is not { Pending: true } notice || showingSponsorStatement ||
                !sponsorConfirmation.gameObject.activeInHierarchy)
                return;
            bool changed;
            SponsorEntry posted = default;
            if (notice.Cup is { } reminder)
                changed = league.CupSponsors.TryAcknowledge(reminder);
            else if (notice.Payment is { } payment)
                changed = league.LeagueSponsors.TryCollectPayment(payment, currentDate, out posted);
            else
            {
                changed = notice.Signed == null && league.LeagueSponsors.TrySign(selectedSponsor, currentDate);
                if (changed)
                    leagueOfferDraft = null;
            }
            if (!changed)
                return;

            if (FindSponsorNotice(notice.Key) is { } receipt)
                OpenSponsorNotice(receipt, sponsorStatementOrigin);
            else if (posted.paid)
            {
                // Paid notices older than 30 days leave the list. Keep this receipt visible until navigation.
                OpenSponsorNotice(new Notice(notice.Day, posted, true), sponsorStatementOrigin);
            }
            SponsorMailChanged?.Invoke();
        }

        private void OpenCupBrand(LegacyOpeningCupSponsors.Reminder reminder, int id)
        {
            if (displayedSponsor?.Cup != reminder || !sponsorCupContent.gameObject.activeInHierarchy ||
                (id != 0 && !league.CupSponsors.MailTarget(reminder, id, currentDate).HasValue))
                return;
            ConfirmSponsorMail();
            CupSponsorBusinessRequested?.Invoke(reminder, id);
        }

        internal void ReturnToCupSponsorMail(LegacyOpeningCupSponsors.Reminder reminder)
        {
            var key = new Notice(reminder).Key;
            if (!sponsorGroups.TryGetValue(key, out var group) || FindSponsorNotice(key)?.Cup != reminder)
                return;
            if (category.value != 0 && category.value != SponsorCategory)
                category.SetValueWithoutNotify(SponsorCategory);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            RefreshInbox(false, returnGroup: group);
        }

        private RectTransform LoadSponsorPart(string prefab, Transform parent)
        {
            var root = Instantiate(Resources.Load<GameObject>(SponsorMailResources + prefab), parent, false);
            root.name = prefab;
            foreach (var label in root.GetComponentsInChildren<Text>(true))
                label.font = sender.font;
            return (RectTransform)root.transform;
        }

        private void CreateSponsorPanel()
        {
            sponsorPanel = CreateMailPaper("League Sponsor Mail Panel");
            var viewport = Rect("Sponsor Mail Viewport", sponsorPanel, Vector2.zero, Vector2.one);
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = Vector2.zero;
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            sponsorScroll = sponsorPanel.gameObject.AddComponent<ScrollRect>();
            sponsorScroll.viewport = viewport;
            sponsorScroll.horizontal = false;
            sponsorScroll.movementType = ScrollRect.MovementType.Clamped;
            sponsorScroll.scrollSensitivity = 24;
            var scrollContent = Rect("Sponsor Mail Content", viewport, new Vector2(0, 1), Vector2.one);
            scrollContent.pivot = new Vector2(0.5f, 1);
            sponsorScroll.content = scrollContent;

            sponsorLeagueContent = LoadSponsorPart("Content_LeagueSponsorGet", scrollContent);
            sponsorChoices = sponsorLeagueContent.Find("sponsors").GetComponentsInChildren<Button>(true);
            foreach (var label in sponsorLeagueContent.Find("sponsors").GetComponentsInChildren<Text>(true))
            {
                label.resizeTextMaxSize = label.fontSize;
                label.resizeTextMinSize = Math.Min(14, label.fontSize);
                label.resizeTextForBestFit = true;
            }
            for (int i = 0; i < sponsorChoices.Length; i++)
                sponsorChoices[i].name = $"Sign Sponsor Mail Offer {i}";
            sponsorCupContent = LoadSponsorPart("Content_CupSponsorRemind", scrollContent);
            sponsorCupItems = (RectTransform)sponsorCupContent.Find("Items");

            // Original Content_Finance registers both 904 and 905, each with one transaction.
            sponsorFinanceContent = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/mail_content_finance_risk",
                scrollContent, "Sponsor Content_Finance", sender.font).transform;
            var information = sponsorFinanceContent.Find("information").GetComponent<Text>();
            information.resizeTextMaxSize = information.fontSize;
            information.resizeTextMinSize = Math.Min(14, information.fontSize);
            information.resizeTextForBestFit = true;
            var line = sponsorFinanceContent.Find("Items/item");
            line.gameObject.SetActive(true);
            // Keep a gap before the right-aligned amount for long bilingual descriptions.
            ((RectTransform)line.Find("title")).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 640);
            foreach (var label in line.GetComponentsInChildren<Text>(true))
            {
                label.resizeTextMaxSize = label.fontSize;
                label.resizeTextMinSize = 14;
                label.resizeTextForBestFit = true;
            }

            sponsorFooter = LoadSponsorPart("SponsorMailControls", sponsorPanel);
            sponsorFooter.anchorMin = Vector2.zero;
            sponsorFooter.anchorMax = Vector2.right;
            sponsorFooter.sizeDelta = new Vector2(0, 50);
            // The original button panel starts 50.5 units below the 565-unit message viewport.
            sponsorFooter.anchoredPosition = new Vector2(0, -50.5f);
            sponsorConfirmation = sponsorFooter.GetComponentInChildren<Button>();
            sponsorConfirmationText = sponsorConfirmation.GetComponentInChildren<Text>(true);
            sponsorConfirmationText.resizeTextMaxSize = sponsorConfirmationText.fontSize;
            sponsorConfirmationText.resizeTextMinSize = 14;
            sponsorConfirmationText.resizeTextForBestFit = true;
            sponsorConfirmation.onClick.AddListener(ConfirmSponsorMail);
            locateLeagueOffer = Instantiate(sponsorConfirmation, sponsorFooter, false);
            locateLeagueOffer.name = "Locate League Mail Offer";
            ((RectTransform)locateLeagueOffer.transform).anchoredPosition -= new Vector2(360, 0);
            locateLeagueOffer.onClick.RemoveAllListeners();
            locateLeagueOffer.onClick.AddListener(RevealLeagueOffer);
            returnToTeamSeason = Instantiate(sponsorConfirmation, sponsorFooter, false);
            returnToTeamSeason.name = "Return To Team Season";
            var back = (RectTransform)returnToTeamSeason.transform;
            back.anchorMin = back.anchorMax = back.pivot = new Vector2(0, .5f);
            back.anchoredPosition = new Vector2(5, 0);
            back.sizeDelta = new Vector2(245, 36);
            returnToTeamSeason.onClick.RemoveAllListeners();
            returnToTeamSeason.onClick.AddListener(() =>
            {
                if (!returnToTeamSeason.gameObject.activeInHierarchy)
                    return;
                if (teamSeasonOrigin is not { } origin)
                {
                    if (displayedSponsor?.Payment is not { } payment ||
                        league.LeagueResultMail.TeamResultForBonus(payment, currentDate) is not { } season)
                        return;
                    category.SetValueWithoutNotify(TeamCategory);
                    RefreshInbox(false, teamResult: season);
                    return;
                }
                if (!leagueResultGroups.TryGetValue(origin.Season.Id, out var group) ||
                    !league.LeagueResultMail.VisibleTeamSeasons(currentDate).Contains(origin.Season))
                    return;
                category.SetValueWithoutNotify(origin.Filter);
                RefreshInbox(false, returnGroup: group);
                list.verticalNormalizedPosition = origin.Position;
                RevealMailRow(group);
            });
            sponsorStatement = Instantiate(sponsorConfirmation, sponsorFooter, false);
            sponsorStatement.name = "Sponsor Mail Contract Details";
            sponsorStatement.onClick.RemoveAllListeners();
            sponsorStatement.onClick.AddListener(() =>
            {
                if (!sponsorStatement.gameObject.activeInHierarchy)
                    return;
                if (sponsorStatementOrigin is { } origin)
                    OpenSponsorNotice(FindSponsorNotice(origin.Key) ?? origin, restoreStatement: true);
                else if (displayedSponsor is { Signed: not null } signed)
                {
                    if (!showingSponsorStatement)
                        signedOfferPosition = sponsorScroll.verticalNormalizedPosition;
                    ShowSponsorContent(signed, !showingSponsorStatement);
                    if (!showingSponsorStatement)
                        sponsorScroll.verticalNormalizedPosition = signedOfferPosition;
                }
                else if (displayedSponsor is { Payment: not null } current)
                    ShowSponsorContent(current, !showingSponsorStatement);
            });
            chooseCupSponsor = Instantiate(sponsorConfirmation, sponsorFooter, false);
            chooseCupSponsor.name = "Choose Cup Sponsor";
            ((RectTransform)chooseCupSponsor.transform).anchoredPosition -= new Vector2(180, 0);
            chooseCupSponsor.onClick.RemoveAllListeners();
            chooseCupSponsor.onClick.AddListener(() =>
            {
                if (displayedSponsor?.Cup is { } reminder)
                    OpenCupBrand(reminder, 0);
            });
            confirmStatementPayment = Instantiate(chooseCupSponsor, sponsorFooter, false);
            confirmStatementPayment.name = "Claim Statement Payment";
            ((RectTransform)confirmStatementPayment.transform).sizeDelta = new Vector2(295, 36);
            confirmStatementPayment.interactable = true;
            confirmStatementPayment.transform.GetChild(1).gameObject.SetActive(false);
            confirmStatementPayment.gameObject.SetActive(false);
            nextSponsorPayment = Instantiate(chooseCupSponsor, sponsorFooter, false);
            nextSponsorPayment.name = "Next Unclaimed Sponsor Mail";
            nextSponsorPayment.onClick.RemoveAllListeners();
            nextSponsorPayment.onClick.AddListener(() =>
            {
                if (!nextSponsorPayment.gameObject.activeInHierarchy || displayedSponsor is not { Payment: not null } current ||
                    NextSponsorPayment(current) is not { } next)
                    return;
                if (showingSponsorStatement)
                    OpenStatementNotice(current, next);
                else
                    sponsorGroups[next.Key].Open();
            });
        }
    }
}
