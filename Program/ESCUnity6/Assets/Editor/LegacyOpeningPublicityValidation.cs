using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.EventSystems;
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
                var preview = plan.Find("Publicity Preview").GetComponent<Text>();
                Require(plan.Find("Strength/num").GetComponent<Text>().text == "200%" &&
                    preview.text.Contains("0–3") && preview.text.Contains("0–1") &&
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
                var progress = (Transform)ReadRegionalCup(ReadRegionalCup(home, "publicityView"), "progress");
                Require(league.Balance == opening - 12000 && !SaleButton(home, "Set Publicity Plan").interactable &&
                    progress.Find("Text").GetComponent<Text>().text.StartsWith("14") &&
                    !plan.gameObject.activeInHierarchy, "A two-week booking shows 14 calendar days including today, with 13 advances left.");

                var report = InvokeRetirement(RetireProperty(league, "FinanceLedger"), "Report", start, start);
                var charge = RegionalCupItems(RetireProperty(report, "Entries")).Single(item =>
                    RecruitmentField(item, "kind").ToString() == "MediaExpense");
                Require((long)RecruitmentField(charge, "amount") == -12000L && (DateTime)RetireProperty(charge, "Day") == start,
                    "Publicity expenditure must be journaled on the day the plan is bought.");
                VerifyActiveCampaign(home, league);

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

                InvokeRetirement(home, "OpenBusiness", new object[] { null });
                SaleButton(home, "Open Business Publicity").onClick.Invoke();
                SaleButton(home, "Publicity History").onClick.Invoke();
                Require((bool)RetireProperty(model, "HasPending"), "History alone must not confirm mail 202.");
                SaleButton(home, "Campaign Mail").onClick.Invoke();
                Require(ReferenceEquals(ReadRegionalCup(mailbox, "shownCampaign"), result),
                    "The history action must open the matching campaign.");
                var mail = mailbox.GetComponentsInChildren<Transform>().Single(node => node.name == "Content_PublicityResult");
                bool english = PlayerPrefs.GetInt("ESC2027.Language", 0) == 1;
                Require(mail.Find("Title").GetComponent<Text>().text.Contains(english ? "Defense of the Esports" : "电竞守卫报") &&
                    !mail.Find("Content/Impression/5").gameObject.activeSelf &&
                    mail.Find("Content/Impression/1/11").GetComponent<Text>().text == (english ? "Sponsors" : "赞助商"),
                    "The original result body displays the four configured audiences and the booked media.");
                var acknowledge = SaleButton(mailbox, "Confirm Publicity Result");
                Require(acknowledge.interactable, "A manually handled publicity result requires confirmation.");
                acknowledge.onClick.Invoke();
                acknowledge.onClick.Invoke();
                Require(!acknowledge.interactable && !(bool)RetireProperty(model, "HasPending") && league.Balance == opening - 12000,
                    "Confirmation resolves the result once and cannot debit the campaign again.");
                ((Button)ReadRegionalCup(mailbox, "close")).onClick.Invoke();
                Require(home.GetComponentsInChildren<Text>().Single(text => text.name == "Campaign Receipt").text ==
                    (english ? "Results acknowledged." : "已确认结果邮件。"),
                    "Closing mail 202 must refresh the originating campaign's confirmation state.");
                SaleButton(home, "Close Campaign History").onClick.Invoke();
                SaleButton(home, "Close Business Publicity").onClick.Invoke();

                (league, _) = Reload(league, due);
                model = RetireProperty(league, "Publicity");
                var restored = RegionalCupItems(InvokeRetirement(model, "Visible", due)).Single();
                Require(!(bool)RetireProperty(model, "HasPending") &&
                    ((int[])RetireProperty(result, "After")).SequenceEqual((int[])RetireProperty(restored, "After")) &&
                    league.Balance == opening - 12000, "The acknowledged graph and finance history must round trip.");
                VerifyRepeatCampaign(home, mailbox, league, due);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
            VerifyFpsPublicity();
            Debug.Log("Publicity validation passed for original business and plans, locks, confirmation, calendar, mail 202 and both checkpoints.");
        }

        private static void VerifyActiveCampaign(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            long balance = league.Balance;
            var view = ReadRegionalCup(home, "publicityView");
            var card = (Transform)ReadRegionalCup(view, "signedPlatform");
            var hint = (Transform)ReadRegionalCup(view, "activeDetail");
            var hover = card.GetComponent<EventTrigger>();
            void Point(EventTriggerType action) => hover.triggers.Single(entry => entry.eventID == action).callback.Invoke(null);
            void Click(string name) => SaleButton(home, name).onClick.Invoke();
            string Caption(string name) => home.GetComponentsInChildren<Text>().Single(text => text.name == name).text;
            Point(EventTriggerType.PointerEnter);
            Require(hint.gameObject.activeInHierarchy && !hint.GetComponent<CanvasGroup>().blocksRaycasts &&
                hint.Find("bg/competition/mediaIcon").GetComponent<Image>().sprite == card.Find("productIcon").GetComponent<Image>().sprite &&
                hint.Find("bg/fighthistory/Text").GetComponent<Text>().text.Length > 0,
                "The booked platform must expose the original media details without blocking clicks.");
            Point(EventTriggerType.PointerExit);
            Require(!hint.gameObject.activeSelf, "Leaving the signed outlet must dismiss the hint.");
            card.GetComponent<Button>().onClick.Invoke();
            string forecast = Caption("Campaign Changes");
            Require(forecast.Contains("0–3") && forecast.Contains("0–1") && Caption("Campaign Sponsor Impact").Contains("→") &&
                !SaleButton(home, "Campaign Mail").interactable && !SaleButton(home, "Repeat Campaign").interactable,
                "The active card must reopen the actual quoted ranges, without settlement or another booking.");
            Click("Campaign Ledger");
            Require(Caption("Finance Transaction 0 2").StartsWith("> ") &&
                Caption("Finance Transaction 0 3") == PublicityTestMoney(-12000), "Highlight the debit, not a future result day.");
            Click("Finance Transaction 0 2");
            Require(Caption("League Receipt Payments").Contains(forecast) && !SaleButton(home, "Plan Again From Receipt").interactable,
                "The in-flight receipt cannot start another campaign.");
            Click("Plan Again From Receipt");
            Click("Close Finance");
            Require(Caption("Campaign Changes") == forecast && league.Balance == balance,
                "The expense link must return to the exact record without a second charge.");
            Click("Close Campaign History");
            Click("Close Business Publicity");
        }

        private static void VerifyRepeatCampaign(LegacyOpeningHomeView home, LegacyOpeningMailbox mailbox,
            LegacyOpeningLeague league, DateTime day)
        {
            long balance = league.Balance;
            void Click(string name) => SaleButton(home, name).onClick.Invoke();
            Text Label(string name) => home.GetComponentsInChildren<Text>().Single(text => text.name == name);
            void History()
            {
                SetStaffHome(home, league, day);
                InvokeRetirement(home, "OpenBusiness", new object[] { null });
                Click("Open Business Publicity");
                Click("Publicity History");
            }

            History();
            string firstChanges = Label("Campaign Changes").text;
            Require(firstChanges.Split('\n').Length == 4 && Label("Campaign Terms").text.Contains(PublicityTestMoney(-12000)),
                "History must show all four changes and the original payment.");
            Click("Repeat Campaign");
            Require(Label("Publicity Preview").text.Contains("100%") &&
                Label("Publicity Preview").text.Contains(PublicityTestMoney(balance - 12000)),
                "The first repeat retains the original terms and the first repeat factor.");
            Click("Cancel Publicity Plan");
            Require(Label("Campaign Changes").text == firstChanges && league.Balance == balance,
                "Cancel must return to the same record without charging.");
            Click("Repeat Campaign");
            Click("Publicity 1 Weeks");
            Click("Review Publicity Expense");
            var pay = SaleButton(home, "Confirm Publicity Expense");
            pay.onClick.Invoke();
            pay.onClick.Invoke();
            var model = RetireProperty(league, "Publicity");
            var active = RetireProperty(model, "Active");
            Require(league.Balance == balance - 6000 && (DateTime)RetireProperty(active, "End") == day.AddDays(6) &&
                RegionalCupItems(RetireProperty(model, "History")).Length == 2, "Edited repeat must charge exactly once.");
            Click("Publicity History");
            Click("Older Campaign");
            Require(!SaleButton(home, "Repeat Campaign").interactable && Label("Campaign Changes").text == firstChanges,
                "An active campaign must lock repeats on earlier records.");
            Click("Newer Campaign");
            Require(!SaleButton(home, "Campaign Mail").interactable, "No premature result mail.");
            day = day.AddDays(6);
            InvokeRetirement(model, "Advance", day);
            InvokeRetirement(model, "Advance", day);
            (league, _) = Reload(league, day);
            model = RetireProperty(league, "Publicity");
            var history = RegionalCupItems(RetireProperty(model, "History"));
            Require(history.Length == 2 && RegionalCupItems(InvokeRetirement(model, "Visible", day)).Length == 2 &&
                ((int[])RetireProperty(history[0], "After")).SequenceEqual((int[])RetireProperty(history[1], "Before")) &&
                FinanceRows(FinanceReport(league, league.OpeningDate, day)).Count(row => FinanceKind(row) == "MediaExpense") == 2 &&
                league.Balance == balance - 6000, "Repeated settlement and reload must preserve two debits and two results.");
            History();
            Click("Repeat Campaign");
            Require(Label("Publicity Preview").text.Contains("80%"), "The third booking must preview the restored streak.");
            Click("Cancel Publicity Plan");
            Click("Older Campaign");
            Click("Campaign Mail");
            Require(ReferenceEquals(ReadRegionalCup(mailbox, "shownCampaign"), history[0]) &&
                (bool)RetireProperty(model, "HasPending") && league.Balance == balance - 6000,
                "Opening the first receipt must leave the second result pending.");
            VerifyPublicityReceipt(home.transform, league, day);
            ((Button)ReadRegionalCup(mailbox, "close")).onClick.Invoke();
            Require(Label("Campaign Changes").text == firstChanges, "Closing the older report must not jump to the latest campaign.");
            VerifyCampaignLedgerRepeat(home, league, day);
        }

        private static void VerifyCampaignLedgerRepeat(LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime day)
        {
            void Click(string name) => SaleButton(home, name).onClick.Invoke();
            string Caption(string name) => home.GetComponentsInChildren<Text>().Single(item => item.name == name).text;
            long balance = league.Balance;
            string terms = Caption("Campaign Terms");
            Click("Campaign Ledger");
            Require(Caption("Finance Transaction 1 2").StartsWith("> ") &&
                Caption("Finance Transaction 1 3") == PublicityTestMoney(-12000),
                "An older result must locate the original expense, not the later repeat on the same outlet.");
            Click("Finance Transaction 1 2");
            Click("Plan Again From Receipt");
            Require(Caption("Publicity Preview").Contains("80%") &&
                Caption("Publicity Preview").Contains(PublicityTestMoney(balance - 12000)),
                "Reuse the source terms with today's streak, not the historical factor.");
            Click("Cancel Publicity Plan");
            Require(Caption("League Receipt Payments").Contains(terms) && league.Balance == balance,
                "Canceling the repeat must preserve the selected financial receipt.");
            Click("Plan Again From Receipt");
            Click("Publicity 1 Weeks");
            Click("Review Publicity Expense");
            var pay = SaleButton(home, "Confirm Publicity Expense");
            pay.onClick.Invoke();
            pay.onClick.Invoke();
            Require(league.Balance == balance - 6000 && Caption("Finance Transaction 0 2").StartsWith("> ") &&
                Caption("Finance Transaction 0 3") == PublicityTestMoney(-6000),
                "Only the newly confirmed debit should be highlighted, even with an identical earlier amount.");
            Click("Close Finance");
            Require(Caption("Campaign Terms") == terms && !SaleButton(home, "Repeat Campaign").interactable,
                "Closing finance must restore the old record with repeat disabled.");
            Click("Campaign League Sponsors");
            var sponsors = RetireProperty(league, "LeagueSponsors");
            var offer = RegionalCupItems(InvokeRetirement(sponsors, "OffersOn", day)).First();
            long signing = (long)InvokeRetirement(sponsors, "SigningAmount", offer);
            Click("Sign League Sponsor 0");
            var sign = SaleButton(home, "Confirm League Sponsor");
            Require(sign.interactable && league.Balance == balance - 6000, "Selecting a quote must not sign it.");
            sign.onClick.Invoke();
            sign.onClick.Invoke();
            Click("Close League Sponsors");
            Require(Caption("Campaign Terms") == terms && league.Balance == balance - 6000 + signing,
                "A single signing payment must return to the original campaign.");
            Click("Newer Campaign");
            Click("Newer Campaign");
            Require(Caption("Campaign Terms").Contains("80%"), "The live campaign must still use its own multiplier.");
            Click("Close Campaign History");
            Click("Close Business Publicity");
            (league, _) = Reload(league, day);
            var model = RetireProperty(league, "Publicity");
            var active = RetireProperty(model, "Active");
            Require(Mathf.Approximately((float)RetireProperty(active, "Multiplier"), .8f) &&
                (DateTime)RetireProperty(active, "End") == day.AddDays(6) &&
                FinanceRows(FinanceReport(league, league.OpeningDate, day)).Count(row => FinanceKind(row) == "MediaExpense") == 3 &&
                league.Balance == balance - 6000 + signing && (bool)RetireProperty(model, "HasPending"),
                "Reload must keep the debit, the separate signing payment, and the unrelated pending report.");
            var due = day.AddDays(6);
            InvokeRetirement(model, "Advance", due);
            InvokeRetirement(model, "Advance", due);
            for (int i = 0; i < 4; i++)
            {
                var (low, high) = ((int, int))InvokeRetirement(active, "Forecast", i);
                int actual = (int)InvokeRetirement(active, "Change", i);
                Require(actual >= low && actual <= high, "Restored gains must use the forecast of the paid campaign.");
            }
            Require(league.Balance == balance - 6000 + signing && RegionalCupItems(InvokeRetirement(model, "Visible", due)).Length == 3,
                "Advancing twice on settlement day cannot post another debit or another letter.");
        }

        private static void VerifyPublicityReceipt(Transform parent, LegacyOpeningLeague league, DateTime day)
        {
            long balance = league.Balance;
            Action idle = () => { };
            var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningSeasonFinanceView", true);
            var view = Activator.CreateInstance(type, Internal, null,
                new object[] { parent, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), idle, idle }, null);
            InvokeRetirement(view, "SetCareer", league, day);
            InvokeRetirement(view, "Open");
            parent.GetComponentsInChildren<Button>().Single(button => button.name == "Finance Expense MediaExpense").onClick.Invoke();
            Text Label(string name) => parent.GetComponentsInChildren<Text>().Single(text => text.name == name);
            parent.GetComponentsInChildren<Button>().Single(button => button.name.StartsWith("Finance Category ") &&
                (button.GetComponentInChildren<Text>().text.StartsWith("Publicity") ||
                 button.GetComponentInChildren<Text>().text.StartsWith("宣传与投资"))).onClick.Invoke();
            for (int i = 0; i < 2; i++)
            {
                var title = Label($"Finance Transaction {i} 2");
                string amount = Label($"Finance Transaction {i} 3").text;
                Require(title.GetComponent<Button>().enabled, "Both publicity debits must link to campaign records.");
                title.GetComponent<Button>().onClick.Invoke();
                Require(Label("League Receipt Payments").text.Contains(amount) && league.Balance == balance,
                    "Each finance link must show its own charge without posting it again.");
                SaleButton(parent, "Back To Season Report").onClick.Invoke();
            }
            InvokeRetirement(view, "Close");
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
            var ranges = Enumerable.Range(0, 4).Select(i =>
                ((int Min, int Max))InvokeRetirement(model, "GainRange", items[0], 3, 2f, day, i)).ToArray();
            Require(!(bool)InvokeRetirement(model, "TryStart", items[1], 3, 2f, day) &&
                (bool)InvokeRetirement(model, "TryStart", items[0], 3, 2f, day),
                "The FPS model must enforce the same level locks and campaign duration.");
            league.Settings.SetEmailEnabled(Email.ClubPublicityResult, false);
            var due = day.AddDays(20);
            InvokeRetirement(model, "Advance", due);
            (league, _) = Reload(league, due);
            model = RetireProperty(league, "Publicity");
            var history = RegionalCupItems(RetireProperty(model, "History"));
            Require(league.Balance == league.InitialFunds - 18000 &&
                history.Length == 1 && ((int[])RetireProperty(history[0], "After")).Length == 4 &&
                RetireProperty(model, "Active") == null && !RegionalCupItems(InvokeRetirement(model, "Visible", due)).Any(),
                "An FPS checkpoint with delivery disabled retains the results and charge without issuing a mail.");
            for (int i = 0; i < ranges.Length; i++)
            {
                int change = (int)InvokeRetirement(history[0], "Change", i);
                Require(change >= ranges[i].Min && change <= ranges[i].Max,
                    "Every FPS reputation change must stay inside the original preview after reload.");
            }
            // Nine spring expenses fill two pages. The last campaign settles in the summer split.
            var summer = new DateTime(day.Year, 1, 1).AddDays(181);
            for (int i = 0; i < 8; i++)
            {
                var start = summer.AddDays(-52 + 7 * i);
                Require((bool)InvokeRetirement(model, "TryStart", items[0], 1, .1f, start),
                    "Each later campaign requires a distinct payable booking.");
                InvokeRetirement(model, "Advance", start.AddDays(6));
            }
            var through = summer.AddDays(3);
            var records = RegionalCupItems(RetireProperty(model, "History"));
            var canvas = new GameObject("FPS campaign ledger", typeof(Canvas));
            try
            {
                Action idle = () => { };
                var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningSeasonFinanceView", true);
                var view = Activator.CreateInstance(type, Internal, null, new object[]
                    { canvas.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), idle, idle }, null);
                InvokeRetirement(view, "SetCareer", league, through);
                string Caption(string name) => canvas.GetComponentsInChildren<Text>().Single(text => text.name == name).text;
                Require((bool)InvokeRetirement(view, "LocateCampaign", records[0]) && Caption("Finance Transaction Page") == "2/2" &&
                    Caption("Finance Transaction 0 3") == PublicityTestMoney(-18000),
                    "The first campaign must be found beyond the first page after the season changes.");
                Require((bool)InvokeRetirement(view, "LocateCampaign", records[^1]) && Caption("Finance Transaction Page") == "1/2" &&
                    Caption("Finance Transaction 0 2").StartsWith("> ") && Caption("Finance Transaction 0 3") == PublicityTestMoney(-300) &&
                    !RegionalCupItems(InvokeRetirement(model, "Visible", through)).Any() && league.Balance == league.InitialFunds - 20400,
                    "The spring debit remains accessible after summer settlement with mail suppressed.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }
    }
}
