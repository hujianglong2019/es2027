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
                unlock1.onClick.Invoke();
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
                mailbox.Show(league, due);
                var group = mailbox.GetComponentsInChildren<LegacyOpeningMailGroup>(true)
                    .Single(row => row.name == $"Endorsement Result Mail 204 {due:yyyyMMdd}");
                InvokeRetirement(group, "Open");
                var view = mailbox.GetComponentsInChildren<Transform>().Single(node => node.name == "Content_EndorsementResult");
                Require(view.Find("Items/item/description").GetComponent<Text>().text == "投资已完成" &&
                    view.Find("Items/item/ProductItem/Active/product/Icon").GetComponent<Image>().sprite != null,
                    "The native result prefab must show the actual business and original product icon.");
                var claim = SaleButton(mailbox, "Confirm Endorsement Result");
                claim.onClick.Invoke();
                claim.onClick.Invoke();
                Require(!claim.interactable && league.Balance == opening - 7500 && !(bool)RetireProperty(business, "HasPending"),
                    "Confirmation collects the first 22,500 exactly once.");
                (league, _) = Reload(league, due);
                business = RetireProperty(league, "Endorsements");
                league.Settings.SetEmailAutoConfirmed(Email.ClubEndorsementResult, true);
                DateTime later = start.AddDays(60);
                InvokeRetirement(business, "Advance", later);
                mailbox.Show(league, later);
                var final = mailbox.GetComponentsInChildren<LegacyOpeningMailGroup>(true)
                    .Single(row => row.name == $"Endorsement Result Mail 204 {later:yyyyMMdd}");
                InvokeRetirement(final, "Open");
                Require(league.Balance == opening + 4000 && !(bool)RetireProperty(business, "HasPending") &&
                    InvokeRetirement(business, "ActiveIn", 1) == null,
                    "The next installment automatically credits the balance and frees the second slot.");
                (league, _) = Reload(league, later);
                Require(league.Balance == opening + 4000, "The settled business journals must exactly reconcile at reload.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }

            VerifyLegacyEndorsements();
            VerifyPlayerEndorsementAndFps();
            Debug.Log("Endorsement validation passed for original business controls, credit, grouping, 204 receipt, new and legacy saves.");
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

            league = Enumerable.Range(17729, 24).Select(CreateLeague)
                .First(club => EndorsementRoster(club).Any(player => player.Draft.Fans >= 40000));
            day = league.OpeningDate;
            model = RetireProperty(league, "Endorsements");
            var player = EndorsementRoster(league).First(member => member.Draft.Fans >= 40000);
            int fans = player.Draft.Fans;
            var deal = catalog.Single(row => (int)RecruitmentField(row, "Id") == 1101);
            Require((bool)InvokeRetirement(model, "TryUnlock", deal, day) &&
                !(bool)InvokeRetirement(model, "TryStart", 0, deal, 0, day) &&
                (bool)InvokeRetirement(model, "TryStart", 0, deal, player.Id, day) &&
                (int)InvokeRetirement(model, "Fans", player, day) == fans - 5000,
                "A player endorsement needs a qualified member and consumes the original follower cost.");
            (league, _) = Reload(league, day);
            Require((int)InvokeRetirement(RetireProperty(league, "Endorsements"), "Fans", player, day) == fans - 5000,
                "Player endorsements persist the exact follower impact.");
        }
    }
}
