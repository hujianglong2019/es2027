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
        private static void ValidateWinterTransferMail()
        {
            var league = CreateLeague();
            var day = new DateTime(2019, 1, 1);
            InvokeRegionalCup(league, "ProcessWinterTransferWindow", day);
            var canvas = new GameObject("Winter mail QA", typeof(Canvas));
            try
            {
                var mailbox = Object.Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), canvas.transform, false);
                mailbox.gameObject.SetActive(true);
                if (!Application.isPlaying)
                    InvokeRetirement(mailbox, "Awake");
                string range = null;
                foreach (int language in new[] { 0, 1, 0 })
                {
                    PlayerPrefs.SetInt("ESC2027.Language", language);
                    mailbox.Show(league, day);
                    var group = ReadRegionalCup(mailbox, "winterTransferGroup");
                    InvokeRegionalCup(group, "Open");
                    bool english = language == 1;
                    string heading = english ? "Winter transfer window open" : "冬季转会窗口已开放";
                    var dates = ((Text)ReadRegionalCup(mailbox, "winterTransferDates")).text.Split('\n');
                    range ??= dates[1];
                    var market = (Button)ReadRegionalCup(mailbox, "openWinterMarket");
                    var confirm = (Button)ReadRegionalCup(mailbox, "acknowledgeWinterTransfer");
                    Require((string)ReadRegionalCup(group, "Subject") == heading &&
                        ((Text)ReadRegionalCup(mailbox, "winterTransferTitle")).text == heading &&
                        dates[0] == (english ? "Listed transfer dates" : "挂牌转会开放日期") && dates[1] == range &&
                        market.IsInteractable() && market.GetComponentInChildren<Text>().text == (english ? "Transfer center" : "去转会中心") &&
                        confirm.GetComponentInChildren<Text>().text == (english ? "Confirm" : "确认") &&
                        (bool)ReadRegionalCup(league, "HasPendingWinterTransfer"),
                        "Reopening a translated winter notice must retain the dates and leave acknowledgement to the manager.");
                }
                ((Button)ReadRegionalCup(mailbox, "acknowledgeWinterTransfer")).onClick.Invoke();
                Require(!(bool)ReadRegionalCup(league, "HasPendingWinterTransfer"), "The winter notice must acknowledge once.");
                PlayerPrefs.SetInt("ESC2027.Language", 1);
                mailbox.Show(league, day);
                InvokeRegionalCup(ReadRegionalCup(mailbox, "winterTransferGroup"), "Open");
                Require(!((Button)ReadRegionalCup(mailbox, "acknowledgeWinterTransfer")).gameObject.activeSelf &&
                    ((Text)ReadRegionalCup(mailbox, "winterTransferTitle")).text == "Winter transfer window open" &&
                    !(bool)ReadRegionalCup(league, "HasPendingWinterTransfer"),
                    "Reopening the acknowledged notice in English must not request confirmation again.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        internal static void ValidateTransferReceipts()
        {
            const string key = "ESC2027.Language";
            bool hadKey = PlayerPrefs.HasKey(key);
            int previous = PlayerPrefs.GetInt(key);
            try
            {
                ValidateWinterTransferMail();
                PlayerPrefs.SetInt(key, 0);
                ValidateOutgoingSales();
            }
            finally
            {
                if (hadKey)
                    PlayerPrefs.SetInt(key, previous);
                else
                    PlayerPrefs.DeleteKey(key);
            }
        }

        public static void ValidateOutgoingSales()
        {
            var league = CreateLeague();
            var initial = RetirementLineup(league).First();
            Require(!PostSale(league, initial, league.OpeningDate, 0),
                "The original 100-day ownership restriction must block opening-day sales.");
            SettleControlledRegularSeason(league, runnerUp: false);
            DateTime window = league.NextSeasonStartDate;
            league.AdvanceAiMatchesThrough(window);

            Require(!PostSale(league, initial, window.AddDays(-1), 0),
                "The open transfer window is required even when the ownership restriction has expired.");
            var canvas = new GameObject("Migration QA", typeof(Canvas));
            try
            {
                var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
                InvokeRetirement(home, "Awake");
                InvokeRetirement(home, "Show", league, window);
                InvokeRetirement(home, "OpenRecruitment");
                SaleButton(home, "Open Contract Renewals").onClick.Invoke();
                SaleButton(home, "Contract Candidate").onClick.Invoke();
                var action = SaleButton(home, "Manage Player Listing");
                Require(action.IsInteractable(), "The normal contract view must open the listing dialog in the summer window.");
                action.onClick.Invoke();
                var view = home.GetType().GetField("contractMarketView", Internal).GetValue(home);
                var dialog = (GameObject)view.GetType().GetField("listingDialog", Internal).GetValue(view);
                Require(dialog.activeInHierarchy, "Opening the listing must display the original dialog.");
                var prices = dialog.transform.Find("Panel/content/Buttons");
                var buttons = Enumerable.Range(0, 4).Select(i => prices.Find(i.ToString()).GetComponent<Button>()).ToArray();
                Require(!buttons[0].interactable && buttons[3].interactable &&
                    buttons.Select(button => button.GetComponentInChildren<Text>().text).Distinct().Count() == 4,
                    "The original dialog must display its four distinct configured prices and preselect tier 0.");
                buttons[1].onClick.Invoke();
                dialog.transform.Find("Panel/btn/BtnOK").GetComponent<Button>().onClick.Invoke();
                var posted = InvokeRetirement(league, "ActiveListing", initial.Id);
                Require(posted != null && (int)SaleField(posted, "tier") == 1, "The selected price tier must reach the model.");
                action.onClick.Invoke();
                var withdrawal = (GameObject)view.GetType().GetField("listingDialog", Internal).GetValue(view);
                Require(!dialog.activeSelf && withdrawal.activeInHierarchy, "Withdrawal uses the common confirmation dialog.");
                dialog.transform.Find("Panel/btn/BtnOK").GetComponent<Button>().onClick.Invoke();
                Require(withdrawal.activeInHierarchy && InvokeRetirement(league, "ActiveListing", initial.Id) == posted,
                    "A stale price confirmation must not withdraw a listing.");
                withdrawal.transform.Find("Animation/btn/btnConfirm").GetComponent<Button>().onClick.Invoke();
                Require(InvokeRetirement(league, "ActiveListing", initial.Id) == null, "The original confirmation button withdraws the listing.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }

            var players = RetirementLineup(league);
            foreach (var player in players.Take(4))
                Require(PostSale(league, player, window, 0), "The four low-price postings must be accepted.");
            DateTime close = window.AddDays(29);
            int lastId = players[^1].Id;
            (league, _) = Reload(league, window);
            long balanceBeforeSales = league.Balance;
            bool reviewed = false;
            for (DateTime day = window.AddDays(1); day <= close.AddDays(1); day = day.AddDays(1))
            {
                if (day == close)
                {
                    var remaining = RetirementLineup(league).Single(player => player.Id == lastId);
                    Require(PostSale(league, remaining, close, 3), "The final window day still accepts listings.");
                    var lastListing = InvokeRetirement(league, "ActiveListing", lastId);
                    Require((long)SaleField(lastListing, "offerTicks") == 0 &&
                        !(bool)InvokeRetirement(league, "TryWithdrawListing", remaining, close.AddDays(1)),
                        "No offer can be scheduled after close, and withdrawal also freezes.");
                }
                InvokeRetirement(league, "AdvanceOutgoingSales", day);
                if (!reviewed)
                    reviewed = LegacyOpeningContractMarketValidation.ValidatePendingSale(league, day);
            }
            Require(reviewed, "The first MOBA buyer must be visible before settlement.");
            Require(InvokeRetirement(league, "ActiveListing", players[^1].Id) == null &&
                RetirementLineup(league).Any(player => player.Id == players[^1].Id),
                "A last-day listing must lapse without detaching the player.");
            var receipts = ((IEnumerable)RetireProperty(league, "OutgoingSaleReceipts")).Cast<IEnumerable>()
                .Select(batch => batch.Cast<object>().ToArray()).ToArray();
            var saleEntries = ((IEnumerable)InvokeRetirement(league, "CaptureOutgoingSales")).Cast<object>();
            Require(receipts.Length > 0, "Eligible buyers must purchase at least one player. " + string.Join("; ",
                saleEntries.Select(item => $"{SaleField(item, "memberId")}: offer {SaleField(item, "offerTicks")}, buyer {SaleField(item, "buyerId")}")));
            Require(league.Balance == balanceBeforeSales, "Sales must wait for receipt confirmation to credit funds.");
            var first = receipts[0][0];
            int soldId = (int)SaleField(first, "memberId");
            var delivery = new DateTime((long)SaleField(first, "closedTicks"));
            var buyerId = (int)SaleField(first, "buyerId");
            Require(delivery.Ticks == (long)SaleField(first, "offerTicks") + TimeSpan.TicksPerDay &&
                ((LegacyOpeningLeague.LeagueTeam)InvokeRetirement(league, "GetMatchTeam", buyerId)).Members.Any(player => player.Id == soldId) &&
                RetirementLineup(league).All(player => player.Id != soldId),
                "The buyer must add the sold player on the day after bidding.");
            DateTime checkpoint = close.AddDays(1);
            (league, _) = Reload(league, checkpoint);
            Require((int)RetireProperty(league, "UnpaidOutgoingSaleReceipts") == receipts.Length &&
                ((LegacyOpeningLeague.LeagueTeam)InvokeRetirement(league, "GetMatchTeam", buyerId)).Members.Any(player => player.Id == soldId),
                "The buyer roster and unclaimed sale batches must survive a serialized save.");
            long receipt = receipts[0].Sum(item => (long)SaleField(item, "price"));
            ValidateOutgoingSaleMail(league, delivery, receipt, receipts[0].Length, checkpoint);
            (league, _) = Reload(league, checkpoint);
            Require(league.Balance == balanceBeforeSales + receipt &&
                (int)RetireProperty(league, "UnpaidOutgoingSaleReceipts") == receipts.Length - 1,
                "The same receipt may only be credited once across saves.");
            Debug.Log("Outgoing sale validation passed for original listing controls, AI buyers and mailbox settlement.");
        }

        private static bool PostSale(LegacyOpeningLeague league, LegacyOpeningLeague.LeagueMember member, DateTime day, int tier) =>
            (bool)InvokeRetirement(league, "TryPostListing", member, day, tier);

        private static object SaleField(object sale, string name) => sale.GetType().GetField(name).GetValue(sale);

        private static Button SaleButton(Component parent, string name) =>
            parent.GetComponentsInChildren<Button>().First(button => button.name == name);

        private static void ValidateOutgoingSaleMail(LegacyOpeningLeague league, DateTime delivery, long price, int count, DateTime checkpoint)
        {
            long balanceBeforeReceipt = league.Balance;
            var canvas = new GameObject("Migration Mail QA", typeof(Canvas));
            try
            {
                var mailbox = Object.Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), canvas.transform, false);
                mailbox.gameObject.SetActive(true);
                if (!Application.isPlaying)
                    InvokeRetirement(mailbox, "Awake");
                int marketClicks = 0;
                Action openMarket = () => marketClicks++;
                mailbox.GetType().GetEvent("SaleMarketRequested", Internal).GetAddMethod(true).Invoke(mailbox, new object[] { openMarket });
                mailbox.Show(league, delivery);
                var groups = (IDictionary)mailbox.GetType().GetField("outgoingSaleGroups", Internal).GetValue(mailbox);
                var group = (LegacyOpeningMailGroup)groups[delivery.Ticks];
                var row = (RectTransform)RetireProperty(group, "Row");
                Require(row.gameObject.activeInHierarchy, "The transfer receipt must appear in the normal inbox.");
                row.GetComponent<Button>().onClick.Invoke();
                var paper = (RectTransform)mailbox.GetType().GetField("outgoingSalePaper", Internal).GetValue(mailbox);
                var history = paper.Find("Transfer History Viewport").GetChild(0);
                var feeHeading = history.Find("title/fee");
                string amount = ((Text)ReadRegionalCup(mailbox, "outgoingSaleAmount")).text;
                var status = (Text)ReadRegionalCup(mailbox, "outgoingSaleStatus");
                var recruit = (Button)ReadRegionalCup(mailbox, "recruitAfterSale");
                const string languageKey = "ESC2027.Language";
                bool hadLanguage = PlayerPrefs.HasKey(languageKey);
                int previous = PlayerPrefs.GetInt(languageKey);
                try
                {
                    foreach (int language in new[] { 0, 1, 0 })
                    {
                        PlayerPrefs.SetInt(languageKey, language);
                        mailbox.Show(league, delivery);
                        InvokeRegionalCup(group, "Open");
                        bool english = language == 1;
                        var columns = new[] { "date", "name", "clubin", "clubout", "fee" }
                            .Select(key => history.Find("title/" + key).GetComponent<Text>().text);
                        string subject = count == 1 ? "Listed player sold" : "Listed players sold";
                        Require((string)ReadRegionalCup(group, "Subject") == (english ? subject : "挂牌选手已成功交易") &&
                            columns.SequenceEqual(english ? new[] { "Date", "Player", "To", "From", "Fee" } :
                                new[] { "日期", "选手", "转入俱乐部", "转出俱乐部", "费用" }) &&
                            history.Find("description").GetComponent<Text>().text.Contains(english ? "transferred" : "已成功交易") &&
                            ((Text)ReadRegionalCup(mailbox, "outgoingSaleFee")).text == (english ? "Transfer fee" : "转会费") &&
                            ((Text)ReadRegionalCup(mailbox, "outgoingSaleAmount")).text == amount &&
                            SaleButton(mailbox, "btnOK (1)").GetComponentInChildren<Text>().text == (english ? "Collect fee" : "确认收款") &&
                            status.text.Contains(english ? "Not yet credited" : "待收款") && !recruit.gameObject.activeSelf &&
                            league.Balance == balanceBeforeReceipt, "Translating the receipt must not pay it or change its amount.");
                    }
                    feeHeading.GetComponent<Button>().onClick.Invoke();
                    var soldRow = history.Find("TeamMember").GetChild(1);
                    int profileClicks = 0;
                    LegacyOpeningLeague.LeagueMember clicked = null;
                    Action<LegacyOpeningLeague.LeagueMember> openProfile = player => { clicked = player; profileClicks++; };
                    mailbox.GetType().GetEvent("SoldProfileRequested", Internal).GetAddMethod(true).Invoke(mailbox, new object[] { openProfile });
                    soldRow.GetComponent<Button>().onClick.Invoke();
                    Require(feeHeading.GetChild(0).gameObject.activeSelf && soldRow.gameObject.activeInHierarchy && profileClicks == 1,
                        "The original transfer table must render a sortable row linked to its player profile.");
                    var (other, _) = Reload(league, checkpoint);
                    mailbox.Show(other, checkpoint);
                    InvokeRegionalCup(group, "Open");
                    soldRow.GetComponent<Button>().onClick.Invoke();
                    var otherSale = ((IEnumerable)RetireProperty(other, "OutgoingSaleReceipts")).Cast<IEnumerable>()
                        .SelectMany(batch => batch.Cast<object>()).Single(item => (long)SaleField(item, "closedTicks") == delivery.Ticks &&
                            (int)SaleField(item, "memberId") == clicked.Id);
                    Require(profileClicks == 2 && ReferenceEquals(clicked, InvokeRetirement(other, "SoldPlayerProfile", otherSale)),
                        "A reused receipt row must open the current slot's buyer contract, even for identical sale IDs and dates.");
                    mailbox.Show(league, delivery);
                    InvokeRegionalCup(group, "Open");
                    var confirm = SaleButton(mailbox, "btnOK (1)");
                    confirm.onClick.Invoke();
                    confirm.onClick.Invoke();
                    Require(league.Balance == balanceBeforeReceipt + price && !confirm.gameObject.activeSelf &&
                        other.Balance == balanceBeforeReceipt && status.text.Contains("已入账") && recruit.gameObject.activeInHierarchy,
                        "The original receipt UI must credit the listed amount exactly once and hide its button.");
                    recruit.onClick.Invoke();
                    Require(marketClicks == 1 && league.Balance == balanceBeforeReceipt + price, "Recruiting after a sale must not credit it again.");
                    PlayerPrefs.SetInt(languageKey, 1);
                    mailbox.Show(league, delivery);
                    InvokeRegionalCup(group, "Open");
                    Require(!confirm.gameObject.activeSelf && paper.gameObject.activeInHierarchy &&
                        status.text.Contains("Credited on") && recruit.GetComponentInChildren<Text>().text == "Find replacements" &&
                        ((Text)ReadRegionalCup(mailbox, "outgoingSaleFee")).text == "Transfer fee" &&
                        ((Text)ReadRegionalCup(mailbox, "outgoingSaleAmount")).text == amount &&
                        league.Balance == balanceBeforeReceipt + price,
                        "A paid sale must stay paid after reopening the English receipt.");
                }
                finally
                {
                    if (hadLanguage)
                        PlayerPrefs.SetInt(languageKey, previous);
                    else
                        PlayerPrefs.DeleteKey(languageKey);
                }
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }
    }
}
