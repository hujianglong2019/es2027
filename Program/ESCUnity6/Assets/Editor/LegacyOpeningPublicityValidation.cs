using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningPublicityValidation
    {
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidatePublicity();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidatePublicity()
        {
            var league = CreateLeague();
            DateTime start = league.OpeningDate;
            DateTime due = start.AddDays(13);
            long opening = league.Balance;
            var canvas = new GameObject("Publicity Validation", typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                var home = Object.Instantiate(Resources.Load<GameObject>("UI/Club/game_main"), canvas.transform, false)
                    .GetComponent<LegacyOpeningHomeView>();
                home.gameObject.SetActive(true);
                if (!Application.isPlaying)
                    InvokeRetirement(home, "Awake");
                SetStaffHome(home, league, start);
                InvokeRetirement(home, "CreateNavigation");
                var mailbox = TestStaffMailbox(home);
                InvokeRetirement(home, "OpenBusiness", new object[] { null });
                SaleButton(home, "Open Business Publicity").onClick.Invoke();
                SaleButton(home, "Set Publicity Plan").onClick.Invoke();
                var plan = home.GetComponentsInChildren<Transform>().Single(item => item.name == "UISetPublicity");
                var selector = plan.Find("Strength/Slider").GetComponent<Slider>();
                var cards = home.GetComponentsInChildren<Button>().Where(btn => btn.name.StartsWith("Publicity Platform ", StringComparison.Ordinal))
                    .OrderBy(btn => int.Parse(btn.name.Substring("Publicity Platform ".Length))).ToArray();
                var review = SaleButton(home, "Review Publicity Expense");
                Require(cards.Length == 10 && cards[0].interactable && cards.Skip(1).All(card => !card.interactable) &&
                    !review.interactable && !selector.interactable &&
                    cards[0].transform.Find("productIcon").GetComponent<Image>().sprite.name == "Defenseof the Esports",
                    "Opening publicity must retain all ten original platforms, logos and media-room locks.");
                cards[0].onClick.Invoke();
                Require(review.interactable && selector.interactable &&
                    plan.Find("Fee/FeeNum").GetComponent<Text>().text == PublicityTestMoney(-300),
                    "At selection the default campaign is one week at 10% intensity costing 300.");
                SaleButton(home, "Publicity 2 Weeks").onClick.Invoke();
                selector.value = 1f;
                Require(plan.Find("Strength/num").GetComponent<Text>().text == "200%" &&
                    plan.Find("Fee/FeeNum").GetComponent<Text>().text == PublicityTestMoney(-12000),
                    "The original two-week plan uses the original slider cap and quote.");
                review.onClick.Invoke();
                SaleButton(home, "Cancel Publicity Expense").onClick.Invoke();
                Require(league.Balance == opening && plan.gameObject.activeInHierarchy,
                    "Canceling the original review must keep the plan available without charging.");
                review.onClick.Invoke();
                var confirm = SaleButton(home, "Confirm Publicity Expense");
                confirm.onClick.Invoke();
                confirm.onClick.Invoke();
                Require(league.Balance == opening - 12000 && !SaleButton(home, "Set Publicity Plan").interactable &&
                    !plan.gameObject.activeInHierarchy, "Only one active campaign and one debit are allowed.");

                var report = InvokeRetirement(RetireProperty(league, "FinanceLedger"), "Report", start, start);
                var charge = RegionalCupItems(RetireProperty(report, "Entries")).Single(item =>
                    RecruitmentField(item, "kind").ToString() == "MediaExpense");
                Require((long)RecruitmentField(charge, "amount") == -12000L && (DateTime)RetireProperty(charge, "Day") == start,
                    "Publicity expenditure must be journaled on the day the plan is bought.");

                (league, _) = Reload(league, start);
                object model = RetireProperty(league, "Publicity");
                Require((DateTime)RetireProperty(RetireProperty(model, "Active"), "End") == due && league.Balance == opening - 12000,
                    "Reload must restore the active campaign and the already posted expense.");
                league.Settings.SetEmailAutoConfirmed(Email.ClubPublicityResult, false);
                SetStaffHome(home, league, due.AddDays(-1));
                var clock = (IEnumerator)InvokeRetirement(home, "AdvanceToMatchDay", due.AddDays(1));
                while (clock.MoveNext())
                {
                }
                var result = RegionalCupItems(InvokeRetirement(model, "Visible", due)).Single();
                Require((DateTime)RetireProperty(home, "CurrentDate") == due &&
                    (bool)RetireProperty(model, "HasPending") && RetireProperty(model, "Active") == null,
                    "The real date gate must stop on the original settlement day for mail 202.");
                Require(((int[])RetireProperty(result, "Gains")).Any(gain => gain != 0),
                    "Settlement must compute gains for the actual four audiences.");

                mailbox.Show(league, due);
                var group = mailbox.GetComponentsInChildren<LegacyOpeningMailGroup>(true)
                    .Single(row => row.name == "Publicity Result Mail 202");
                InvokeRetirement(group, "Open");
                var mail = mailbox.GetComponentsInChildren<Transform>().Single(node => node.name == "Content_PublicityResult");
                Require(mail.Find("Title").GetComponent<Text>().text.Contains("电竞守卫报") &&
                    !mail.Find("Content/Impression/5").gameObject.activeSelf &&
                    mail.Find("Content/Impression/1/11").GetComponent<Text>().text == "赞助商",
                    "The original result body displays the four configured audiences and the booked media.");
                var acknowledge = SaleButton(mailbox, "Confirm Publicity Result");
                Require(acknowledge.interactable, "A manually handled publicity result requires confirmation.");
                acknowledge.onClick.Invoke();
                acknowledge.onClick.Invoke();
                Require(!acknowledge.interactable && !(bool)RetireProperty(model, "HasPending") && league.Balance == opening - 12000,
                    "Confirmation resolves the result once and cannot debit the campaign again.");

                (league, _) = Reload(league, due);
                model = RetireProperty(league, "Publicity");
                var restored = RegionalCupItems(InvokeRetirement(model, "Visible", due)).Single();
                Require(!(bool)RetireProperty(model, "HasPending") &&
                    ((int[])RetireProperty(result, "After")).SequenceEqual((int[])RetireProperty(restored, "After")) &&
                    league.Balance == opening - 12000, "The acknowledged graph and finance history must round trip.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
            VerifyFpsPublicity();
            Debug.Log("Publicity validation passed for original business and plans, locks, confirmation, calendar, mail 202 and both checkpoints.");
        }

        private static string PublicityTestMoney(long amount)
        {
            var settings = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyTitleGameSettings");
            return (string)settings.GetMethod("FormatMoney", System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.NonPublic).Invoke(null, new object[] { amount, false });
        }

        private static void VerifyFpsPublicity()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Poor);
            var identity = new LegacyOpeningLeague.ClubIdentity("FPS Publicity QA", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, 17729, 38467);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            var day = league.OpeningDate;
            var model = RetireProperty(league, "Publicity");
            var platforms = model.GetType().GetProperty("Platforms", System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.NonPublic).GetValue(null);
            var items = RegionalCupItems(platforms).ToArray();
            Require(!(bool)InvokeRetirement(model, "TryStart", items[1], 3, 2f, day) &&
                (bool)InvokeRetirement(model, "TryStart", items[0], 3, 2f, day),
                "The FPS model must enforce the same level locks and campaign duration.");
            league.Settings.SetEmailEnabled(Email.ClubPublicityResult, false);
            var due = day.AddDays(20);
            InvokeRetirement(model, "Advance", due);
            (league, _) = Reload(league, due);
            model = RetireProperty(league, "Publicity");
            Require(league.Balance == league.InitialFunds - 18000 &&
                RetireProperty(model, "Active") == null && !RegionalCupItems(InvokeRetirement(model, "Visible", due)).Any(),
                "An FPS checkpoint with delivery disabled retains the results and charge without issuing a mail.");
        }
    }
}
