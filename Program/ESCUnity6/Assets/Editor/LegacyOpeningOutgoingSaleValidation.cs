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
                dialog.transform.Find("Panel/btn/BtnOK").GetComponent<Button>().onClick.Invoke();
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
            }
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
            ValidateOutgoingSaleMail(league, delivery, receipt);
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

        private static void ValidateOutgoingSaleMail(LegacyOpeningLeague league, DateTime delivery, long price)
        {
            long balanceBeforeReceipt = league.Balance;
            var canvas = new GameObject("Migration Mail QA", typeof(Canvas));
            try
            {
                var mailbox = Object.Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), canvas.transform, false);
                InvokeRetirement(mailbox, "Awake");
                mailbox.Show(league, delivery);
                var groups = (IDictionary)mailbox.GetType().GetField("outgoingSaleGroups", Internal).GetValue(mailbox);
                var group = (LegacyOpeningMailGroup)groups[delivery.Ticks];
                var row = (RectTransform)RetireProperty(group, "Row");
                Require(row.gameObject.activeInHierarchy, "The transfer receipt must appear in the normal inbox.");
                row.GetComponent<Button>().onClick.Invoke();
                var paper = (RectTransform)mailbox.GetType().GetField("outgoingSalePaper", Internal).GetValue(mailbox);
                var history = paper.Find("Transfer History Viewport").GetChild(0);
                var feeHeading = history.Find("title/fee");
                feeHeading.GetComponent<Button>().onClick.Invoke();
                var soldRow = history.Find("TeamMember").GetChild(1);
                int profileClicks = 0;
                Action<LegacyOpeningLeague.LeagueMember> openProfile = _ => profileClicks++;
                mailbox.GetType().GetEvent("SoldProfileRequested", Internal).GetAddMethod(true).Invoke(mailbox, new object[] { openProfile });
                soldRow.GetComponent<Button>().onClick.Invoke();
                Require(feeHeading.GetChild(0).gameObject.activeSelf && soldRow.gameObject.activeInHierarchy && profileClicks == 1,
                    "The original transfer table must render a sortable row linked to its player profile.");
                var confirm = SaleButton(mailbox, "btnOK (1)");
                confirm.onClick.Invoke();
                confirm.onClick.Invoke();
                Require(league.Balance == balanceBeforeReceipt + price && !confirm.gameObject.activeSelf,
                    "The original receipt UI must credit the listed amount exactly once and hide its button.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }
    }
}
