using System;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningEndorsementValidation
    {
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateEndorsements();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateEndorsements()
        {
            const string language = "ESC2027.Language";
            bool saved = PlayerPrefs.HasKey(language);
            int previous = PlayerPrefs.GetInt(language);
            try
            {
                PlayerPrefs.SetInt(language, 0);
                VerifyBusinessPayments();
            }
            finally
            {
                if (saved)
                    PlayerPrefs.SetInt(language, previous);
                else
                    PlayerPrefs.DeleteKey(language);
            }
        }

        private static void VerifyBusinessPayments()
        {
            var league = CreateLeague();
            DateTime start = league.OpeningDate;
            long opening = league.Balance;
            var canvas = new GameObject("Business Endorsement QA", typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
                home.gameObject.SetActive(true);
                if (!Application.isPlaying)
                    InvokeRetirement(home, "Awake");
                SetStaffHome(home, league, start);
                InvokeRetirement(home, "CreateNavigation");
                var mailbox = TestStaffMailbox(home);
                InvokeRetirement(home, "BindEndorsementPayments");
                InvokeRetirement(home, "OpenBusiness", new object[] { null });
                SaleButton(home, "Open Business Endorsements").onClick.Invoke();
                Require(!SaleButton(home, "Business Slot 0").interactable && !SaleButton(home, "Business Slot 1").interactable,
                    "The original business overview opens with two empty slots and locked plans.");
                SaleButton(home, "Open Business Plan Unlock").onClick.Invoke();
                var business = RetireProperty(league, "Endorsements");
                var catalog = EndorsementProducts(business);
                Require(catalog.Length == 51, "All shipped investment and player endorsement cards must load.");
                var first = catalog.Single(row => (int)RecruitmentField(row, "Id") == 11001);
                var next = catalog.Single(row => (int)RecruitmentField(row, "Id") == 11002);
                var credit = RetireProperty(league, "Communication");
                int initialCredit = (int)RetireProperty(credit, "AvailableCredit");
                Require(initialCredit >= 4, "The normal club fixture must be able to unlock both investments.");

                Button unlock1 = ProductButton(home, "Unlock Product 11001", "Active/Buy/BtnBuy");
                CheckBusinessCost(unlock1.transform.parent.parent, "CostMoney", PublicityTestMoney(10000));
                CheckBusinessCost(ProductButton(home, "Unlock Product 1102", "Active/Buy/BtnBuy").transform.parent.parent,
                    "CostEndurance", "5 点耐力");
                CheckBusinessCost(ProductButton(home, "Unlock Product 1103", "Active/Buy/BtnBuy").transform.parent.parent,
                    "CostLowEmotion", "可能陷入低落");
                unlock1.onClick.Invoke();
                var creditPane = SaleButton(home, "Confirm Business Plan Unlock").transform.parent;
                Require(creditPane.Find("total/cost").GetComponent<Text>().text == "-2",
                    "The confirmation must show two credits without cash symbols or currency conversion.");
                SaleButton(home, "Cancel Business Plan Unlock").onClick.Invoke();
                Require((int)RetireProperty(credit, "AvailableCredit") == initialCredit && league.Balance == opening,
                    "Canceling the original credit dialog must skip the debit.");
                unlock1.onClick.Invoke();
                var confirmUnlock = SaleButton(home, "Confirm Business Plan Unlock");
                confirmUnlock.onClick.Invoke();
                confirmUnlock.onClick.Invoke();
                Require(!unlock1.interactable && (int)RetireProperty(credit, "AvailableCredit") == initialCredit - 2 &&
                    league.Balance == opening, "The unlock charges exactly two credit once and does not spend cash.");
                ProductButton(home, "Unlock Product 11002", "Active/Buy/BtnBuy").onClick.Invoke();
                SaleButton(home, "Confirm Business Plan Unlock").onClick.Invoke();
                SaleButton(home, "Close Business Plan Unlock").onClick.Invoke();

                BeginInvestment(home, 0, 11001);
                BeginInvestment(home, 1, 11002);
                var activeCard = ActiveBusinessCard(home, 1);
                CheckBusinessCost(activeCard, "CostMoney", PublicityTestMoney(20000));
                var inspect = activeCard.Find("returncycle/Panel").GetComponent<Button>();
                Require(inspect.GetComponentInChildren<Text>().text == "查看期款", "The active plan links to its future payments.");
                inspect.onClick.Invoke();
                Require(home.GetComponentsInChildren<Text>().Count(t => t.name.StartsWith("Business Payment ") &&
                    t.color == (Color)new Color32(166, 240, 101, 255)) == 2 &&
                    !home.GetComponentsInChildren<Button>().Any(b => b.name == "Business Report 1"),
                    "Highlight both installments of this plan and hide the unavailable report.");
                SaleButton(home, "Back To Business Plans").onClick.Invoke();
                void Payments(DateTime date)
                {
                    SetStaffHome(home, league, date);
                    InvokeRetirement(home, "OpenEndorsements");
                    SaleButton(home, "Open Business Payments").onClick.Invoke();
                }
                string Caption(string name) => home.GetComponentsInChildren<Text>().Single(t => t.name == name).text;
                Payments(start);
                Require(Caption("Business Payment 0").Contains("未到期") &&
                    Caption("Business Payment 2").Contains("2/2") &&
                    !home.GetComponentsInChildren<Button>().Any(b => b.name.StartsWith("Business Report ") ||
                        b.name == "Previous Business Payments" || b.name == "Next Business Payments") &&
                    !SaleButton(home, "Repeat Business Plan 0").interactable,
                    "The first two investments have three future payments with no mail or duplicate deal.");
                SaleButton(home, "Back To Business Plans").onClick.Invoke();
                Require(league.Balance == opening - 30000 && (int)RetireProperty(credit, "AvailableCredit") == initialCredit - 4 &&
                    !(bool)InvokeRetirement(business, "TryStart", 2, first, 0, start),
                    "The two original investments debit cash upfront; the next facility slot is locked.");
                (league, _) = Reload(league, start);
                business = RetireProperty(league, "Endorsements");
                Require(league.Balance == opening - 30000 &&
                    (int)RetireProperty(RetireProperty(league, "Communication"), "AvailableCredit") == initialCredit - 4 &&
                    RetireProperty(InvokeRetirement(business, "ActiveIn", 1), "Product") == next,
                    "The outstanding plans and shared credit survive a checkpoint without duplicated expenses.");

                DateTime due = start.AddDays(30);
                league.Settings.SetEmailEnabled(Email.CupSponsorRemind, true);
                var sponsors = RetireProperty(league, "CupSponsors");
                InvokeRetirement(sponsors, "ProcessCalendarDay", start.AddDays(1));
                var reminder = RegionalCupItems(InvokeRetirement(sponsors, "Reminders", due)).Single();
                Require((bool)InvokeRetirement(sponsors, "TryAcknowledge", reminder), "Use a real cup offer letter as the business origin.");
                league.Settings.SetEmailAutoConfirmed(Email.ClubEndorsementResult, false);
                InvokeRetirement(business, "Advance", due.AddDays(-1));
                Require(!RegionalCupItems(InvokeRetirement(business, "Visible", due)).Any(),
                    "An installment cannot be posted before the original due date.");
                InvokeRetirement(business, "Advance", due);
                InvokeRetirement(business, "Advance", due);
                var receipt = RegionalCupItems(InvokeRetirement(business, "Visible", due)).Single();
                Require(RegionalCupItems(RecruitmentField(receipt, "lines")).Count() == 2 &&
                    league.Balance == opening - 30000 && (bool)RetireProperty(business, "HasPending") &&
                    (bool)RetireProperty(league, "MandatoryClubMailPending"),
                    "The two same-day installments are grouped in one native mail and remain pending before confirmation.");
                SetStaffHome(home, league, due);
                InvokeRetirement(home, "OpenBusinessFromCupMail", reminder, 0);
                SaleButton(home, "Open League Sponsors").onClick.Invoke();
                SaleButton(home, "Open Business Endorsements").onClick.Invoke();
                inspect = ActiveBusinessCard(home, 1).Find("returncycle/Panel").GetComponent<Button>();
                Require(inspect.GetComponentInChildren<Text>().text == "查看待领", "Rebind the restored slot to its unclaimed report.");
                inspect.onClick.Invoke();
                Require(home.GetComponentsInChildren<Text>().Single(t => t.name == "Business Payment 0").color == Color.white &&
                    home.GetComponentsInChildren<Text>().Single(t => t.name == "Business Payment 1").color ==
                        (Color)new Color32(166, 240, 101, 255), "Another plan sharing this report must not match the active card.");
                Require(Caption("Business Payment Summary").Contains(PublicityTestMoney(22500)) &&
                    Caption("Business Payment 1").Contains("1/2") && !SaleButton(home, "Repeat Business Plan 1").interactable &&
                    !(bool)ReadRegionalCup(receipt, "read"), "Browsing same-day lines must count one combined report without opening it.");
                SaleButton(home, "Repeat Business Plan 0").onClick.Invoke();
                Require(SaleButton(home, "Start Business Plan").interactable &&
                    SaleButton(home, "Start Business Plan").transform.parent.parent.Find("warning").GetComponent<Text>().text
                        .Contains(PublicityTestMoney(league.Balance - 10000)), "Repeat must preview the new cost before confirmation.");
                SaleButton(home, "Cancel Business Plan").onClick.Invoke();
                Require(league.Balance == opening - 30000 && !(bool)ReadRegionalCup(receipt, "read"),
                    "Canceling a repeat must return to payments without settling or charging.");
                SaleButton(home, "Business Report 1").onClick.Invoke();
                var view = mailbox.GetComponentsInChildren<Transform>().Single(node => node.name == "Content_EndorsementResult");
                Require(ReadRegionalCup(mailbox, "selectedEndorsement") == receipt &&
                    view.Find("Items/item/description").GetComponent<Text>().text.Contains("第 1/1 期") &&
                    view.Find("Items").GetChild(1).Find("description").GetComponent<Text>().text.Contains("第 1/2 期") &&
                    view.Find("msg").GetComponent<Text>().text.Contains(PublicityTestMoney(22500)) &&
                    view.Find("Items/item/ProductItem/Active/product/Icon").GetComponent<Image>().sprite != null,
                    "The native result prefab must show the actual business and original product icon.");
                var claim = SaleButton(mailbox, "Confirm Endorsement Result");
                var locate = SaleButton(mailbox, "Locate Endorsement Payments");
                Require(!mailbox.GetComponentsInChildren<Button>().Any(b =>
                    b.name is "Open Endorsement Ledger" or "Repeat Report Plan"),
                    "An uncollected report has no payment to trace or reuse.");
                Require(locate.GetComponentInChildren<Text>().text == "定位期款", "Report navigation must use the current language.");
                locate.onClick.Invoke();
                Require(!mailbox.gameObject.activeSelf && league.Balance == opening - 30000 &&
                    Caption("Business Payment 0").Contains("待领取") && Caption("Business Payment 1").Contains("待领取"),
                    "Locating an unpaid report must leave both installments pending.");
                SaleButton(home, "Business Report 0").onClick.Invoke();
                claim.onClick.Invoke();
                claim.onClick.Invoke();
                Require(!claim.interactable && league.Balance == opening - 7500 && !(bool)RetireProperty(business, "HasPending") &&
                    view.Find("msg").GetComponent<Text>().text.Contains("已入账"),
                    "Confirmation collects the first 22,500 exactly once.");
                var trace = SaleButton(mailbox, "Open Endorsement Ledger");
                Require(trace.GetComponentInChildren<Text>().text == "查看流水", "The paid report must replace the claim action.");
                trace.onClick.Invoke();
                Require(!mailbox.gameObject.activeSelf && Caption("Finance Transaction 0 1") == "投资与代言" &&
                    Caption("Finance Transaction 0 2") == "> 投资与代言收入",
                    "Locate the combined deposit without showing the two investment debits.");
                SaleButton(home, "Finance Transaction 0 2").onClick.Invoke();
                Require(Caption("League Receipt Total").Contains(PublicityTestMoney(22500)) &&
                    Caption("League Receipt Heading").Contains(TeamPrizeDate(due)),
                    "The ledger must open the paid report for the selected due date.");
                SaleButton(home, "Back To Season Report").onClick.Invoke();
                SaleButton(home, "Close Finance").onClick.Invoke();
                var actions = mailbox.GetComponentsInChildren<Button>().Where(b => b.name == "Repeat Report Plan").ToArray();
                Require(actions.Length == 2 && actions[0].interactable && !actions[1].interactable &&
                    actions[1].GetComponentInChildren<Text>().text == "同款进行中" &&
                    ReadRegionalCup(mailbox, "selectedEndorsement") == receipt,
                    "Return to both original products. Only the finished investment can be repeated.");
                actions[0].onClick.Invoke();
                Require(!mailbox.gameObject.activeSelf && SaleButton(home, "Start Business Plan").interactable &&
                    ProductButton(home, "Assign Product 11001", "").transform.Find("Active/select").gameObject.activeSelf,
                    "A report row must select the corresponding plan without spending.");
                SaleButton(home, "Cancel Business Plan").onClick.Invoke();
                Require(mailbox.gameObject.activeSelf && ReadRegionalCup(mailbox, "selectedEndorsement") == receipt &&
                    league.Balance == opening - 7500 && InvokeRetirement(business, "ActiveIn", 0) == null,
                    "Cancel returns to the same paid report without a second claim or a new charge.");
                locate.onClick.Invoke();
                Require(Caption("Business Payment 0").Contains("未到期") &&
                    Caption("Business Payment 1").Contains("已入账") && Caption("Business Payment 2").Contains("已入账") &&
                    home.GetComponentsInChildren<Text>().Count(t => t.name.StartsWith("Business Payment ") &&
                        t.color == (Color)new Color32(166, 240, 101, 255)) == 2,
                    "Both lines must stay highlighted after settlement moves the upcoming payment to the top.");
                Require(!Caption("Business Payment 0").StartsWith("> ") &&
                    (Caption("Business Payment 1").StartsWith("> ") ^ Caption("Business Payment 2").StartsWith("> ")),
                    "Mark just the originating paid installment after sorting.");
                SaleButton(home, "Back To Business Plans").onClick.Invoke();
                Require(SaleButton(home, "Open Business Payments").interactable, "Back restores the original plan overview.");
                SaleButton(home, "Endorsement Sponsors Tab").onClick.Invoke();
                Require(SaleButton(home, "Open Cup Sponsors").isActiveAndEnabled &&
                    ReadRegionalCup(home, "businessSourceMail") == reminder,
                    "After tracing and canceling, return to the original league sponsor tab and retain the cup letter.");
                SaleButton(home, "Close League Sponsors").onClick.Invoke();
                Require(!SaleButton(mailbox, "Confirm Cup Sponsor Mail").interactable && league.Balance == opening - 7500,
                    "Closing sponsorship restores the acknowledged letter without another deposit.");
                (league, _) = Reload(league, due);
                business = RetireProperty(league, "Endorsements");
                league.Settings.SetEmailAutoConfirmed(Email.ClubEndorsementResult, true);
                DateTime later = start.AddDays(60);
                InvokeRetirement(business, "Advance", later);
                PlayerPrefs.SetInt("ESC2027.Language", 1);
                Payments(later);
                Require(Caption("Business Payment 0").Contains("2/2") && Caption("Business Payment 1").Contains("Paid") &&
                    SaleButton(home, "Business Report 0").GetComponentInChildren<Text>().text == "Open & collect",
                    "After reload only the final installment is pending and must warn about automatic collection.");
                SaleButton(home, "Business Report 1").onClick.Invoke();
                Require(league.Balance == opening - 7500 && (bool)RetireProperty(business, "HasPending"),
                    "Opening a paid report must not auto-collect a different pending one.");
                trace = SaleButton(mailbox, "Open Endorsement Ledger");
                Require(trace.GetComponentInChildren<Text>().text == "View transaction", "Translate the transaction action on reopen.");
                trace.onClick.Invoke();
                Require(Caption("Finance Transaction 0 2").StartsWith("> ") &&
                    Caption("Finance Transaction 0 0").Length > 0, "Locate the prior report after reload.");
                SaleButton(home, "Close Finance").onClick.Invoke();
                Require(league.Balance == opening - 7500 && (bool)RetireProperty(business, "HasPending"),
                    "Returning from the journal cannot auto-claim the next report.");
                var collectNext = SaleButton(mailbox, "Next Unclaimed Endorsement");
                Require(collectNext.GetComponentInChildren<Text>().text == "Collect next report",
                    "The shortcut must disclose automatic collection.");
                collectNext.onClick.Invoke();
                collectNext.onClick.Invoke();
                Require(!collectNext.gameObject.activeSelf, "No further pending report should remain.");
                Require(league.Balance == opening + 4000 && !(bool)RetireProperty(business, "HasPending") &&
                    InvokeRetirement(business, "ActiveIn", 1) == null,
                    "The next installment automatically credits the balance and frees the second slot.");
                (league, _) = Reload(league, later);
                Require(league.Balance == opening + 4000, "The settled business journals must exactly reconcile at reload.");
                VerifyBusinessLedger(league, later, canvas.transform);
                Payments(later);
                SaleButton(home, "Business Report 0").onClick.Invoke();
                var planAgain = SaleButton(mailbox, "Repeat Report Plan");
                Require(planAgain.GetComponentInChildren<Text>().text == "Plan again", "Offer the completed product in English.");
                planAgain.onClick.Invoke();
                planAgain.onClick.Invoke();
                var repeat = SaleButton(home, "Start Business Plan");
                Require(repeat.GetComponentInChildren<Text>().text == "Invest now", "Repeating a plan requires explicit confirmation.");
                repeat.onClick.Invoke();
                repeat.onClick.Invoke();
                (league, _) = Reload(league, later);
                business = RetireProperty(league, "Endorsements");
                Require(league.Balance == opening - 16000 && RetireProperty(InvokeRetirement(business, "ActiveIn", 0), "Product") == next &&
                    (int)RetireProperty(business, "SpentCredit") == 4 &&
                    RegionalCupItems(InvokeRetirement(business, "Schedule", later)).Length == 5,
                    "A new plan reuses the unlock once, keeps both old reports and starts a separate two-payment schedule.");
                PlayerPrefs.SetInt("ESC2027.Language", 0);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }

            VerifyLegacyEndorsements();
            VerifyPlayerEndorsementAndFps();
            Debug.Log("Endorsement validation passed for original business controls, credit, grouping, 204 receipt, new and legacy saves.");
        }

        private static void VerifyBusinessLedger(LegacyOpeningLeague league, DateTime day, Transform parent)
        {
            long balance = league.Balance;
            Action idle = () => { };
            var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningSeasonFinanceView", true);
            var view = Activator.CreateInstance(type, Internal, null,
                new object[] { parent, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), idle, idle }, null);
            InvokeRetirement(view, "SetCareer", league, day);
            InvokeRetirement(view, "Open");
            parent.GetComponentsInChildren<Button>().Single(button => button.name == "Finance Income ProductRevenue").onClick.Invoke();
            Text Label(string name) => parent.GetComponentsInChildren<Text>().Single(text => text.name == name);
            var income = parent.GetComponentsInChildren<Button>().Single(b => b.name.StartsWith("Finance Category ") &&
                b.GetComponentInChildren<Text>().text.StartsWith("Investments & endorsements"));
            income.onClick.Invoke();
            var title = Label("Finance Transaction 0 2");
            Require(title.text.EndsWith("  >") && title.GetComponent<Button>().enabled,
                "A paid business journal must link back to the original receipt.");
            title.GetComponent<Button>().onClick.Invoke();
            Transform Line(int i) => parent.GetComponentsInChildren<Transform>().Single(node =>
                node.name == "Endorsement Receipt Line " + i);
            Require(Line(0).Find("title").GetComponent<Text>().text.Contains("2/2") &&
                Line(0).Find("Product Icon").GetComponent<Image>().sprite != null &&
                Line(0).Find("value").GetComponent<Text>().text.Contains(PublicityTestMoney(11500)) &&
                Label("League Receipt Total").text.Contains(PublicityTestMoney(11500)),
                "The final payment must show only the second installment.");
            SaleButton(parent, "Back To Season Report").onClick.Invoke();
            Label("Finance Transaction 1 2").GetComponent<Button>().onClick.Invoke();
            Require(Line(0).Find("title").GetComponent<Text>().text.Contains("1/1") &&
                Line(1).Find("title").GetComponent<Text>().text.Contains("1/2") &&
                Label("League Receipt Total").text.Contains(PublicityTestMoney(22500)) && league.Balance == balance,
                "The first receipt groups both products and reviewing it never posts income again.");
            InvokeRetirement(view, "Close");
        }

        private static Transform ActiveBusinessCard(Component home, int slot) =>
            home.GetComponentsInChildren<Transform>(true).Single(node => node.name == $"Business Slot {slot}")
                .parent.Find("Active");

        private static void CheckBusinessCost(Transform card, string field, string expected)
        {
            var target = card.Find("cost/" + field);
            var hover = target.GetComponent<LegacySponsorSigningHint>();
            Require(hover != null && hover.isActiveAndEnabled && !target.GetComponent<Button>().enabled,
                "The cost area must leave selection to the original plan card.");
            hover.OnPointerEnter(null);
            var hint = card.Find("Business Cost Hint");
            Require(hint.gameObject.activeInHierarchy && hint.Find("content/content").GetComponent<Text>().text.Contains(expected) &&
                hint.GetComponentsInChildren<Graphic>(true).All(graphic => !graphic.raycastTarget),
                "The original hint describes this cost without intercepting the pointer.");
            hover.OnPointerExit(null);
            Require(!hint.gameObject.activeSelf, "Hide the cost when leaving the field.");
        }

        private static void BeginInvestment(LegacyOpeningHomeView home, int slot, int product)
        {
            SaleButton(home, "Business Slot " + slot).onClick.Invoke();
            ProductButton(home, $"Assign Product {product}", "").onClick.Invoke();
            SaleButton(home, "Start Business Plan").onClick.Invoke();
        }

        private static Button ProductButton(Component root, string row, string button)
        {
            var card = root.GetComponentsInChildren<Transform>().Single(item => item.name == row);
            return (button.Length == 0 ? card : card.Find(button)).GetComponent<Button>();
        }

        private static object[] EndorsementProducts(object business) =>
            RegionalCupItems(business.GetType().GetProperty("Products", BindingFlags.NonPublic | BindingFlags.Static)
                .GetValue(null)).ToArray();

        private static LegacyOpeningLeague.LeagueMember[] EndorsementRoster(LegacyOpeningLeague league) =>
            RegionalCupItems(RetireProperty(league, "AllPlayerMembers")).Cast<LegacyOpeningLeague.LeagueMember>().ToArray();

        private static void VerifyLegacyEndorsements()
        {
            var league = CreateLeague();
            var checkpoint = InvokeRetirement(league, "CaptureCheckpoint", league.OpeningDate);
            var finance = RecruitmentField(checkpoint, "financeLedger");
            finance.GetType().GetField("endorsements").SetValue(finance, null);
            var parsed = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
            var (restored, day) = ((LegacyOpeningLeague, DateTime))InvokeRetirement(parsed, "Restore");
            var business = RetireProperty(restored, "Endorsements");
            Require(restored.Balance == league.Balance && (int)RetireProperty(business, "SpentCredit") == 0 &&
                !RegionalCupItems(InvokeRetirement(business, "Visible", day)).Any(),
                "A legacy save without a business journal has no phantom unlocks, charges or claimable mail.");
        }

        private static void VerifyPlayerEndorsementAndFps()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("FPS Endorsement QA", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, 17729, 38467);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            DateTime day = league.OpeningDate;
            var model = RetireProperty(league, "Endorsements");
            var catalog = EndorsementProducts(model);
            var investment = catalog.Single(row => (int)RecruitmentField(row, "Id") == 11001);
            league.Settings.SetEmailEnabled(Email.ClubEndorsementResult, false);
            Require((bool)InvokeRetirement(model, "TryUnlock", investment, day) &&
                (bool)InvokeRetirement(model, "TryStart", 0, investment, 0, day),
                "The FPS entry shares the actual product rules.");
            InvokeRetirement(model, "Advance", day.AddDays(30));
            (league, _) = Reload(league, day.AddDays(30));
            Require(league.Balance == league.InitialFunds - 10000 &&
                !RegionalCupItems(InvokeRetirement(RetireProperty(league, "Endorsements"), "Visible", day.AddDays(30))).Any(),
                "Production suppresses disabled mail and pays no unconfirmed income, including after FPS reload.");
            model = RetireProperty(league, "Endorsements");
            league.Settings.SetEmailEnabled(Email.ClubEndorsementResult, true);
            InvokeRetirement(model, "Advance", day.AddDays(30));
            var missed = RegionalCupItems(InvokeRetirement(model, "Schedule", day.AddDays(30))).Single();
            Require(ReadRegionalCup(missed, "Report") == null && !(bool)ReadRegionalCup(missed, "Cancelled"),
                "Re-enabling reports cannot create a claim for a finished FPS investment.");
            VerifyBusinessReceiptIdentity(league, day.AddDays(30), investment);

            league = Enumerable.Range(17729, 24).Select(CreateLeague)
                .First(club => EndorsementRoster(club).Any(player => player.Draft.Fans >= 40000));
            day = league.OpeningDate;
            model = RetireProperty(league, "Endorsements");
            var player = EndorsementRoster(league).First(member => member.Draft.Fans >= 40000);
            DateTime expiry = player.Contract.EndDate.Date;
            Require(!(bool)InvokeRetirement(league, "NeedsEndorserRenewal", player.Id, expiry.AddDays(-1)) &&
                (bool)InvokeRetirement(league, "NeedsEndorserRenewal", player.Id, expiry) &&
                !(bool)InvokeRetirement(league, "NeedsEndorserRenewal", 0, expiry),
                "Only an endorsement reaching the departure day needs the renewal warning.");
            int fans = player.Draft.Fans;
            var deal = catalog.Single(row => (int)RecruitmentField(row, "Id") == 1101);
            VerifyEndorserActions(league, player.Id, deal);
            Require((bool)InvokeRetirement(model, "TryUnlock", deal, day) &&
                !(bool)InvokeRetirement(model, "TryStart", 0, deal, 0, day) &&
                (bool)InvokeRetirement(model, "TryStart", 0, deal, player.Id, day) &&
                (int)InvokeRetirement(model, "Fans", player, day) == fans - 5000,
                "A player endorsement needs a qualified member and consumes the original follower cost.");
            (league, _) = Reload(league, day);
            Require((int)InvokeRetirement(RetireProperty(league, "Endorsements"), "Fans", player, day) == fans - 5000,
                "Player endorsements persist the exact follower impact.");
            VerifyEndorsementDeparture(league, player.Id, day);
        }

        private static void VerifyEndorserActions(LegacyOpeningLeague original, int playerId, object product)
        {
            var canvas = new GameObject("Endorser contracts QA", typeof(Canvas));
            try
            {
                var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
                home.gameObject.SetActive(true);
                if (!Application.isPlaying)
                    InvokeRetirement(home, "Awake");
                SetStaffHome(home, original, original.OpeningDate);
                InvokeRetirement(home, "CreateNavigation");
                // Project the two contract dates for UI routing only. Do not save the projected seasons.
                foreach (bool listing in new[] { false, true })
                {
                    PlayerPrefs.SetInt("ESC2027.Language", listing ? 1 : 0);
                    var (league, _) = Reload(original, original.OpeningDate);
                    var player = EndorsementRoster(league).Single(person => person.Id == playerId);
                    var day = listing ? league.NextSeasonStartDate : player.Contract.EndDate.Date.AddDays(-10);
                    var business = RetireProperty(league, "Endorsements");
                    Require((bool)InvokeRetirement(business, "TryUnlock", product, day) &&
                        (!listing || PostSale(league, player, day, 0)), "Set up the endorser and contract risk.");
                    long before = league.Balance;
                    SetStaffHome(home, league, day);
                    InvokeRetirement(home, "OpenEndorsements");
                    VerifyEndorserProfile(home, league, player, day, listing);
                    var inspect = ActiveBusinessCard(home, 0).Find("returncycle/Panel").GetComponent<Button>();
                    Require(inspect.GetComponentInChildren<Text>().text == (listing ? "View payments" : "查看期款"),
                        "An active endorsement must expose its payment in the current language.");
                    inspect.onClick.Invoke();
                    var action = SaleButton(home, listing ? "Repeat Business Plan 0" : "Business Report 0");
                    Require(action.IsInteractable() && action.GetComponentInChildren<Text>().text ==
                        (listing ? "Withdraw listing" : "协商续约"), "The upcoming installment must expose the appropriate action.");
                    action.onClick.Invoke();
                    var market = ReadRegionalCup(home, "contractMarketView");
                    Require(ReadRegionalCup(market, "member") == player, "Focus the endorser, not the first candidate.");
                    if (!listing)
                    {
                        var back = SaleButton(home, "Close Contract Market");
                        Require(back.GetComponentInChildren<Text>().text == "返回期款", "Return to the originating payment.");
                        back.onClick.Invoke();
                        Require(action.IsInteractable() && action.gameObject.activeInHierarchy && league.Balance == before,
                            "Leaving negotiations without signing must retain the warning and balance.");
                        continue;
                    }

                    var dialog = ((GameObject)ReadRegionalCup(market, "listingDialog")).transform;
                    Require(((Text)ReadRegionalCup(market, "listingMessage")).text.Contains("in endorsements"),
                        "Withdrawal must disclose the conditional payment loss without promising a buyer.");
                    dialog.Find("Animation/btn/btnCancel").GetComponent<Button>().onClick.Invoke();
                    Require(InvokeRetirement(league, "ActiveListing", playerId) != null && action.IsInteractable(),
                        "Cancelling withdrawal preserves the listing.");
                    action.onClick.Invoke();
                    var confirm = dialog.Find("Animation/btn/btnConfirm").GetComponent<Button>();
                    confirm.onClick.Invoke();
                    confirm.onClick.Invoke();
                    Require(InvokeRetirement(league, "ActiveListing", playerId) == null && league.Balance == before &&
                        action.gameObject.activeInHierarchy && !action.interactable &&
                        action.GetComponentInChildren<Text>().text == "Plan active", "Withdraw once and refresh the same payment page.");
                    DateTime due = day.AddDays(10);
                    InvokeRetirement(business, "Advance", due);
                    InvokeRetirement(business, "Advance", due);
                    var report = RegionalCupItems(InvokeRetirement(business, "Visible", due)).Single();
                    Require((bool)InvokeRetirement(business, "TryClaim", report, due) &&
                        !(bool)InvokeRetirement(business, "TryClaim", report, due) && league.Balance == before + 1200,
                        "The retained endorser earns a single collectible payment.");
                }
            }
            finally
            {
                PlayerPrefs.SetInt("ESC2027.Language", 0);
                Object.DestroyImmediate(canvas);
            }
        }

        private static void VerifyEndorserProfile(LegacyOpeningHomeView home, LegacyOpeningLeague league,
            LegacyOpeningLeague.LeagueMember player, DateTime day, bool listed)
        {
            var plans = RetireProperty(league, "Endorsements");
            long cash = league.Balance;
            int Fans() => (int)InvokeRetirement(plans, "Fans", player, day);
            int fans = Fans();
            SaleButton(home, "Business Slot 0").onClick.Invoke();
            var deal = ProductButton(home, "Assign Product 1101", "");
            CheckBusinessCost(deal.transform.Find("Active"), "CostFans", listed ? "5000 fans" : "5000 名粉丝");
            deal.onClick.Invoke();
            var start = SaleButton(home, "Start Business Plan");
            var portrait = SaleButton(home, $"Endorser {player.Id}");
            portrait.onClick.Invoke();
            start.onClick.Invoke();
            var roster = (LegacyTeamInitView)ReadRegionalCup(home, "roster");
            if (!Application.isPlaying && ReadRegionalCup(roster, "input") == null)
                InvokeRetirement(roster, "Awake");
            var detail = ReadRegionalCup(roster, "playerDetail");
            var renew = (Button)ReadRegionalCup(detail, "contractRenewalButton");
            var sell = (Button)ReadRegionalCup(detail, "contractListingButton");
            Require(!start.gameObject.activeInHierarchy && InvokeRetirement(plans, "ActiveIn", 0) == null &&
                renew.isActiveAndEnabled && renew.IsInteractable() && renew.name == "btnRenewal" &&
                !renew.transform.parent.parent.Find("Cover").gameObject.activeSelf &&
                sell.transform.parent == renew.transform.parent && sell.name == "btnSell" &&
                (int)ReadRegionalCup(detail, "displayedMemberId") == player.Id,
                "Open the endorser's native contract row without the setup cover or a background plan charge.");
            if (listed)
            {
                Require(sell.IsInteractable() && sell.GetComponentInChildren<Text>().text == "Withdraw listing",
                    "The profile offers withdrawal before starting an endorsement.");
                sell.onClick.Invoke();
                var market = ReadRegionalCup(home, "contractMarketView");
                var dialog = (GameObject)ReadRegionalCup(market, "listingDialog");
                dialog.transform.Find("Animation/btn/btnCancel").GetComponent<Button>().onClick.Invoke();
                Require(InvokeRetirement(league, "ActiveListing", player.Id) != null,
                    "Cancelling the withdrawal keeps the original listing.");
            }
            else
            {
                Require(renew.GetComponentInChildren<Text>().text == "协商续约", "Show renewal within the final ten days.");
                renew.onClick.Invoke();
                bool eligible = SaleButton(home, "Submit Renewal Offer").interactable;
                var back = SaleButton(home, eligible ? "Cancel Player Contract" : "Close Contract Market");
                Require(ReadRegionalCup(ReadRegionalCup(home, "contractMarketView"), "member") == player &&
                    back.IsInteractable() && (eligible || back.GetComponentInChildren<Text>().text == "返回资料"),
                    "Negotiate directly with an eligible endorser, or inspect the reason for a blocked renewal.");
                back.onClick.Invoke();
                back.onClick.Invoke();
                Require(!home.GetComponentsInChildren<Button>().Any(button => button.name == "Close Contract Market"),
                    "A duplicate close must still return to the original endorser.");
            }
            Require((int)ReadRegionalCup(detail, "displayedMemberId") == player.Id && !start.gameObject.activeInHierarchy,
                "Closing a contract keeps the original profile in front of the plan.");
            ((Button)ReadRegionalCup(roster, "back")).onClick.Invoke();
            var warning = start.transform.parent.parent.Find("warning").GetComponent<Text>();
            Require(start.isActiveAndEnabled && start.IsInteractable() && portrait.transform.Find("Bg/select").gameObject.activeInHierarchy &&
                warning.text.Contains(listed ? "Listed" : "点头像协商") && league.Balance == cash && Fans() == fans,
                "Restore the selected plan and person, then quote the live risk before charging.");
            start.onClick.Invoke();
            start.onClick.Invoke();
            Require((int)ReadRegionalCup(InvokeRetirement(plans, "ActiveIn", 0), "member") == player.Id &&
                Fans() == fans - 5000 && league.Balance == cash, "Confirm once for the selected endorser only.");
        }

        private static void VerifyBusinessReceiptIdentity(LegacyOpeningLeague league, DateTime start, object investment)
        {
            var model = RetireProperty(league, "Endorsements");
            DateTime end = start.AddDays(60);
            for (int i = 0; i < 2; i++)
            {
                var opened = start.AddDays(30 * i);
                Require((bool)InvokeRetirement(model, "TryStart", 0, investment, 0, opened),
                    "The completed FPS plan must be reusable in the released slot.");
                InvokeRetirement(model, "Advance", opened.AddDays(30));
            }
            var reports = RegionalCupItems(InvokeRetirement(model, "Visible", end));
            Require(reports.Length == 2, "Repeated plans retain their own due dates.");
            long balance = league.Balance;
            foreach (var report in reports.Reverse())
                Require((bool)InvokeRetirement(model, "TryClaim", report, end), "Both reports can settle on the same day.");
            VerifyOrder(league);
            var (restored, _) = Reload(league, end);
            VerifyOrder(restored);
            var canvas = new GameObject("Equal endorsement deposits", typeof(Canvas));
            try
            {
                Action idle = () => { };
                var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningSeasonFinanceView", true);
                var view = Activator.CreateInstance(type, Internal, null,
                    new object[] { canvas.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), idle, idle }, null);
                InvokeRetirement(view, "SetCareer", restored, end);
                var paid = RegionalCupItems(InvokeRetirement(RetireProperty(restored, "Endorsements"), "Visible", end));
                Text Label(string name) => canvas.GetComponentsInChildren<Text>().Single(text => text.name == name);
                for (int i = 0; i < paid.Length; i++)
                {
                    string due = TeamPrizeDate((DateTime)ReadRegionalCup(paid[i], "Day"));
                    Require((bool)InvokeRetirement(view, "LocateEndorsement", paid[i]),
                        "Each same-day payment must be reachable from its own report after reload.");
                    var title = Label($"Finance Transaction {i} 2");
                    Require(title.text.StartsWith("> ") && title.text.Contains(due) &&
                        !Label($"Finance Transaction {1 - i} 2").text.StartsWith("> "),
                        "The most recently collected payment appears first even when its due date is earlier.");
                    title.GetComponent<Button>().onClick.Invoke();
                    Require(Label("League Receipt Heading").text.Contains(due) && restored.Balance == balance + 22000,
                        "Each linked row opens its own report without a second deposit.");
                    SaleButton(canvas.transform, "Back To Season Report").onClick.Invoke();
                }
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }

            void VerifyOrder(LegacyOpeningLeague club)
            {
                var business = RetireProperty(club, "Endorsements");
                var paid = RegionalCupItems(InvokeRetirement(business, "Visible", end));
                var ledger = RetireProperty(club, "FinanceLedger");
                var journal = RegionalCupItems(ReadRegionalCup(InvokeRetirement(ledger, "Capture"), "entries"))
                    .Where(entry => FinanceKind(entry) == "ProductRevenue").ToArray();
                Require(club.Balance == balance + 22000 && journal.Length == 2 && paid.Length == 2 &&
                    InvokeRetirement(business, "RecordedReceipt", journal[0]) == paid[1] &&
                    InvokeRetirement(business, "RecordedReceipt", journal[1]) == paid[0] &&
                    paid.All(item => !(bool)InvokeRetirement(business, "TryClaim", item, end)),
                    "Reversed equal deposits must link to their own due dates before and after reload, without another claim.");
            }

            var snapshot = InvokeRetirement(league, "CaptureCheckpoint", end);
            var rows = (Array)ReadRegionalCup(ReadRegionalCup(snapshot, "financeLedger"), "entries");
            int[] credits = Enumerable.Range(0, rows.Length).Where(i => FinanceKind(rows.GetValue(i)) == "ProductRevenue").ToArray();
            void Link(int index, long ticks)
            {
                object row = rows.GetValue(index);
                row.GetType().GetField("endorsementTicks").SetValue(row, ticks);
                rows.SetValue(row, index);
            }
            Link(credits[1], (long)ReadRegionalCup(rows.GetValue(credits[0]), "endorsementTicks"));
            try
            {
                InvokeRetirement(JsonUtility.FromJson(JsonUtility.ToJson(snapshot), snapshot.GetType()), "Restore");
                throw new InvalidOperationException("Two deposits cannot reference the same endorsement report.");
            }
            catch (TargetInvocationException error) when (error.InnerException is System.IO.InvalidDataException) { }
            foreach (int credit in credits)
                Link(credit, 0);
            var (legacy, _) = ((LegacyOpeningLeague, DateTime))InvokeRetirement(
                JsonUtility.FromJson(JsonUtility.ToJson(snapshot), snapshot.GetType()), "Restore");
            var oldBusiness = RetireProperty(legacy, "Endorsements");
            var oldLedger = InvokeRetirement(RetireProperty(legacy, "FinanceLedger"), "Capture");
            var oldEntries = RegionalCupItems(ReadRegionalCup(oldLedger, "entries")).Where(row => FinanceKind(row) == "ProductRevenue").ToArray();
            Require(legacy.Balance == balance + 22000 && oldEntries.Length == 2 &&
                oldEntries.All(entry => InvokeRetirement(oldBusiness, "RecordedReceipt", entry) == null),
                "An old ambiguous journal must keep both deposits without inventing links from replay order.");
        }

        private static void VerifyEndorsementDeparture(LegacyOpeningLeague original, int playerId, DateTime start)
        {
            DateTime due = start.AddDays(10);
            foreach (var (offset, beforeIssue) in new[] { (-1, true), (0, true), (0, false), (1, false) })
            {
                var (league, _) = Reload(original, start);
                var business = RetireProperty(league, "Endorsements");
                Require((long)InvokeRetirement(business, "UnissuedFrom", playerId, due) == 1200 &&
                    (long)InvokeRetirement(business, "UnissuedFrom", playerId, due.AddDays(1)) == 0,
                    "A transfer on the due day still forfeits the payment, but later transfers do not.");
                var player = EndorsementRoster(league).Single(member => member.Id == playerId);
                long balance = league.Balance;
                void Release()
                {
                    Require((bool)InvokeRetirement(league, "TryTerminatePlayer", player, due.AddDays(offset), player.Contract.Penalty) &&
                        league.Balance == balance - player.Contract.Penalty && InvokeRetirement(business, "ActiveIn", 0) == null,
                        "Pay the current penalty once and free the endorsement slot immediately.");
                }
                if (beforeIssue)
                    Release();
                InvokeRetirement(business, "Advance", due);
                if (!beforeIssue)
                    Release();
                DateTime next = due.AddDays(1);
                (league, _) = Reload(league, next);
                business = RetireProperty(league, "Endorsements");
                var payment = RegionalCupItems(InvokeRetirement(business, "Schedule", next)).Single();
                var report = ReadRegionalCup(payment, "Report");
                Require(league.Balance == balance - player.Contract.Penalty && !EndorsementRoster(league).Any(p => p.Id == playerId) &&
                    (bool)ReadRegionalCup(payment, "Cancelled") == beforeIssue &&
                    (report != null) == !beforeIssue && InvokeRetirement(business, "ActiveIn", 0) == null,
                    "A departure before issuance frees the slot without synthesizing an installment.");
                if (report == null)
                    continue;
                long before = league.Balance;
                Require((bool)InvokeRetirement(business, "TryClaim", report, next) &&
                    !(bool)InvokeRetirement(business, "TryClaim", report, next) && league.Balance == before + 1200,
                    "The issued report remains collectible exactly once after departure.");
                (league, _) = Reload(league, next);
                Require(league.Balance == before + 1200 && !(bool)RetireProperty(RetireProperty(league, "Endorsements"), "HasPending"),
                    "The late payment must survive a second reload without becoming claimable again.");
            }
        }
    }
}
