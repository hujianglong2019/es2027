using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static class LegacyOpeningCupRewardValidation
    {
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const int OriginalCupId = 501;
        private static readonly DateTime Delivery = new(2017, 2, 17);

        internal static void Run(Canvas canvas)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var league = CreateClub(config);
            league.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
            var oldFormat = Restore(league, league.OpeningDate, legacy: true);
            Check(oldFormat.CupPoints == 0 && oldFormat.Balance == oldFormat.InitialFunds,
                "A version-one save without settlements keeps the opening balance and points.");
            Check(!Queue(league, 501, 0) && !Queue(league, 99999, 1) && Queue(league, OriginalCupId, 1) &&
                !Queue(league, OriginalCupId, 2), "Only a valid cup and current rank create one settlement for the edition.");
            Check(Pending(league) && league.CupPoints == 0 && league.Balance == league.InitialFunds,
                "Delivery requires a response. It does not pay the reward.");
            var pending = Restore(league, Delivery);
            Check(Pending(pending) && pending.CupPoints == 0 && pending.Balance == league.InitialFunds,
                "Restoring a delivered unclaimed letter grants nothing.");

            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
            try
            {
                Invoke(home, "Show", pending, Delivery);
                Check(!home.TryShowMatchDay(Delivery, _ => false), "The mandatory cup letter blocks the same-day league match.");
                var report = home.GetComponentsInChildren<Text>().Single(label => label.name == "Cup Reward Prize");
                var pointsLabel = home.GetComponentsInChildren<Text>().Single(label => label.name == "Cup Reward Points");
                Check(report.text == "+$30,000" && pointsLabel.text == "+10" &&
                    pointsLabel.transform.parent.name == "CupPoints" &&
                    pointsLabel.transform.parent.parent.name == "Content_CupSecretaryEnd" &&
                    pointsLabel.transform.parent.parent.Find("title_points/Cup Reward Points Heading").GetComponent<Text>().text == "杯赛积分",
                    "The real Chinese Youth Esports Competition champion receives the original prize and AREA points.");
                var confirm = home.GetComponentsInChildren<Button>().Single(button => button.name == "Confirm Cup Reward");
                Check(confirm.IsInteractable(), "The pending letter exposes its original confirmation.");
                confirm.onClick.Invoke();
                confirm.onClick.Invoke();
                Check(!Pending(pending) && pending.Balance == league.InitialFunds + 30000 && pending.CupPoints == 10,
                    "Repeat clicks credit both resources only once.");
                var hud = (Text)typeof(LegacyOpeningHomeView).GetField("cupPoints", Members).GetValue(home);
                Check(hud.text == "10" && home.TryShowMatchDay(Delivery, _ => false),
                    "The HUD displays the usable balance, and the response releases the league fixture.");
                var paid = Restore(pending, Delivery);
                Check(paid.Balance == pending.Balance && paid.CupPoints == pending.CupPoints && !Pending(paid) &&
                    !Queue(paid, OriginalCupId, 1), "Paid settlements and duplicate protection survive reload.");

                var market = Read(paid, "ContractMarket");
                var summer = new DateTime(2017, 7, 1);
                var listings = ((IEnumerable)Invoke(market, "Listings", summer)).Cast<object>().ToArray();
                int cheapest = listings.Min(listing => (int)Read(listing, "CupPoints"));
                Check(cheapest > 0 && listings.All(listing =>
                    ((string)Invoke(market, "TransferBlock", listing, summer)).Contains("杯赛积分") ==
                    ((int)Read(listing, "CupPoints") > paid.CupPoints)),
                    "The summer market uses the claimed cup points as its actual transfer currency.");
                Debug.Log("Original AREA champion earns 10 points. The cheapest July listing for validation seed 1729 costs " + cheapest + ".");

                var automatic = CreateClub(config);
                Check(Queue(automatic, OriginalCupId, 4), "Knockout semifinal placement is eligible for real rewards.");
                Invoke(home, "Show", automatic, Delivery);
                Check(!Pending(automatic) && automatic.CupPoints == 2 && automatic.Balance == automatic.InitialFunds + 6000,
                    "The default automatic setting confirms on opening and splits the third-place prize between the semifinalists.");
                Invoke(home, "OpenEmail");
                Check(automatic.CupPoints == 2 && automatic.Balance == automatic.InitialFunds + 6000,
                    "Reopening an auto-confirmed email has no financial effect.");

                // Supply the real Sydney result at the same boundary used by a settled bracket.
                var sydneyDelivery = new DateTime(2017, 4, 12);
                Check((bool)Invoke(paid, "QueueCupRewards", 14, 1, sydneyDelivery),
                    "The Sydney Open uses the original AREA prize table.");
                Invoke(home, "Show", paid, sydneyDelivery);
                home.GetComponentsInChildren<Button>().Single(button => button.name == "Confirm Cup Reward").onClick.Invoke();
                Check(paid.CupPoints == 20 && paid.Balance == paid.InitialFunds + 58000,
                    "Both AREA victories award 10 points and their respective original prizes.");
                var buyer = Restore(paid, sydneyDelivery);
                var summerMarket = Read(buyer, "ContractMarket");
                var purchase = ((IEnumerable)Invoke(summerMarket, "Listings", summer)).Cast<object>()
                    .OrderBy(row => (int)Read(row, "CupPoints")).First();
                long initialCash = buyer.Balance;
                int cost = (int)Read(purchase, "CupPoints");
                Check((bool)Invoke(summerMarket, "TryBuy", purchase, summer) &&
                    buyer.CupPoints == 20 - cost && buyer.Balance == initialCash - (long)Read(purchase, "Cash"),
                    "Points earned from actual reward tables, claimed in the mailbox and restored from the save fund a listed transfer.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
            Debug.Log("Original cup prize, mandatory mailbox confirmation, v1 checkpoint and market points validated.");
        }

        internal static void ValidateRewardSequence(Canvas canvas)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
            Button ActionButton(string name) => home.GetComponentsInChildren<Button>().SingleOrDefault(b => b.name == name);
            const string claim = "Confirm Cup Reward", next = "Next Unclaimed Cup Reward";
            try
            {
                ValidateClaimDate(home, config);
                ValidateStatementClaims(home, config);
                ValidateIndistinguishablePrizes(config);
                foreach (bool automatic in new[] { false, true })
                {
                    var league = CreateClub(config);
                    league.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, automatic);
                    Check(Queue(league, OriginalCupId, 1) && Queue(league, 14, 1), "Two independent award letters.");
                    Invoke(home, "Show", league, Delivery);
                    if (!automatic)
                    {
                        Check(ActionButton(next) == null && league.CupPoints == 0, "Do not skip a pending receipt.");
                        ActionButton(claim).onClick.Invoke();
                    }
                    long firstBalance = league.Balance;
                    var more = ActionButton(next);
                    Check(league.CupPoints == 10 && Pending(league) &&
                        more.GetComponentInChildren<Text>().text == (automatic ? "打开并领取下一封" : "查看下一封待领"),
                        "Only the open award is credited and the next action reflects the setting.");
                    var halfway = Restore(league, Delivery, omitClaimDate: !automatic);
                    Check(halfway.Balance == firstBalance && halfway.CupPoints == 10 && Pending(halfway),
                        "A current or pre-claim-date save preserves one payment and one outstanding letter.");
                    more.onClick.Invoke();
                    if (!automatic)
                    {
                        Check(league.Balance == firstBalance && league.CupPoints == 10, "Navigation alone cannot pay a manual award.");
                        var confirm = ActionButton(claim);
                        confirm.onClick.Invoke();
                        confirm.onClick.Invoke();
                    }
                    more.onClick.Invoke();
                    Check(ActionButton(next) == null && ActionButton(claim) == null && !Pending(league) &&
                        league.CupPoints == 20 && league.Balance == league.InitialFunds + 58000, "Both awards settle exactly once.");
                    var restored = Restore(league, Delivery);
                    Check(restored.CupPoints == 20 && restored.Balance == league.Balance && !Pending(restored),
                        "Reload keeps both awards paid.");
                    var journal = Read(restored, "CupRewards");
                    var later = Delivery.AddYears(1);
                    Check((bool)Invoke(restored, "QueueCupRewards", OriginalCupId, 4, later), "New edition of the same cup.");
                    var current = Invoke(journal, "ForEdition", OriginalCupId, later);
                    Check(Invoke(journal, "PreviousResult", current) == Invoke(journal, "ForEdition", OriginalCupId, Delivery) &&
                        restored.Balance == league.Balance, "Use only the same cup beyond the mailbox window without paying it again.");
                    Invoke(home, "Show", restored, later);
                    var mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>(true);
                    Invoke(((IDictionary)Read(mailbox, "cupRewardGroups"))[current], "Open");
                    var liveClaim = ActionButton(claim);
                    long beforeHistory = restored.Balance;
                    int beforePoints = restored.CupPoints;
                    Check((liveClaim == null) == automatic && (bool)Read(current, "IsClaimed") == automatic,
                        "The original letter follows the configured claim policy.");
                    ActionButton("Previous Cup Reward").onClick.Invoke();
                    liveClaim?.onClick.Invoke();
                    Check(ActionButton(claim) == null && ActionButton(next) == null &&
                        ActionButton("Previous Cup Reward") == null &&
                        home.GetComponentsInChildren<Text>().Single(t => t.name == "Cup Reward Prize").text == "+$30,000" &&
                        home.GetComponentsInChildren<Image>().Single(i => i.name == "Cup Points Icon").sprite.name == "icon_cupexp" &&
                        restored.Balance == beforeHistory && restored.CupPoints == beforePoints &&
                        (bool)Read(current, "IsClaimed") == automatic,
                        "The expired champion letter is read-only, even with a stale claim callback.");
                    ActionButton("Return To Cup Reward").onClick.Invoke();
                    Check(ActionButton("Return To Cup Reward") == null && ActionButton("Previous Cup Reward") != null &&
                        home.GetComponentsInChildren<Text>().Single(t => t.name == "Cup Reward Rank").text.Contains("第 4 名"),
                        "Return restores the current edition without reopening or claiming it.");
                    if (!automatic)
                    {
                        ActionButton(claim).onClick.Invoke();
                        liveClaim.onClick.Invoke();
                    }
                    Check(restored.Balance == league.Balance + (long)Read(current, "Cash") &&
                        restored.CupPoints == league.CupPoints + (int)Read(current, "Points") && (bool)Read(current, "IsClaimed"),
                        "Only the current edition pays once after returning from history.");
                }
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static void ValidateStatementClaims(LegacyOpeningHomeView home, LegacyOpeningConfig config)
        {
            var club = CreateClub(config);
            club.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
            club.Settings.SetEmailEnabled(Email.PlayerExtraPotential, true);
            Check(Queue(club, 14, 1) && Queue(club, OriginalCupId, 1), "Two rewards for the statement cursor.");
            var day = Delivery.AddDays(1);
            Invoke(home, "Show", club, day);
            var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "business");
            ((Button)Read(nav, "button")).onClick.Invoke();
            Button Find(string name) => home.GetComponentsInChildren<Button>().Single(b => b.name == name);
            const string review = "Review Cup Statement Claim", confirm = "Confirm Cup Statement Claim";
            Find("Review Cup Sponsor Results").onClick.Invoke();
            Find(review).onClick.Invoke();
            var stale = Find(confirm);
            Find("Next Unclaimed Cup Statement").onClick.Invoke();
            stale.onClick.Invoke();
            Check(club.Balance == club.InitialFunds && club.CupPoints == 0 && Find(review).isActiveAndEnabled,
                "Changing editions discards the pending confirmation.");
            Find(review).onClick.Invoke();
            Find("Cancel Cup Statement Claim").onClick.Invoke();
            stale.onClick.Invoke();
            Check(Pending(club) && club.Balance == club.InitialFunds && club.CupPoints == 0,
                "Cancellation cannot post the prize or points.");
            Find(review).onClick.Invoke();
            var button = Find(confirm);
            button.onClick.Invoke();
            button.onClick.Invoke();
            var halfway = Restore(club, day);
            var paid = Invoke(Read(halfway, "CupRewards"), "ForEdition", OriginalCupId, Delivery);
            Check((DateTime)Read(paid, "ClaimedOn") == day && (bool)Read(paid, "IsRead") &&
                halfway.Balance == halfway.InitialFunds + 30000 && halfway.CupPoints == 10 && Pending(halfway) &&
                ((Text)Read(home, "cupPoints")).text == "10", "The second edition alone is credited on collection.");
            Find("Next Unclaimed Cup Statement").onClick.Invoke();
            Find(review).onClick.Invoke();
            Find(confirm).onClick.Invoke();
            Find("Back From Cup Statements").onClick.Invoke();
            Check(!Find("Review Cup Sponsor Results").GetComponentInChildren<Text>().text.Contains("待领"),
                "The overview should have no unclaimed awards left.");
            Find("Close Business").onClick.Invoke();
            var restored = Restore(club, day);
            var prizes = Read(restored, "ChampionAwards");
            var letters = ((IEnumerable)Invoke(prizes, "Visible", day)).Cast<object>().ToArray();
            Check(Pending(restored) && !(bool)Read(restored, "HasPendingCupRewards") && letters.Length == 2 &&
                restored.Balance == restored.InitialFunds + 58000 && restored.CupPoints == 20 &&
                !(bool)Invoke(Read(restored, "CupRewards"), "TryClaimOn", paid, day),
                "Both payments survive, the stale receipt is rejected and the two player choices remain pending.");
            Check(!(bool)Invoke(prizes, "Answer", letters[0], 1, Delivery.AddDays(-1)) &&
                !(bool)Invoke(prizes, "Answer", letters[0], 6, day) &&
                (bool)Invoke(prizes, "Answer", letters[0], 0, day) &&
                !(bool)Invoke(prizes, "Answer", letters[0], 1, day) && Pending(restored),
                "Declining one edition must not claim a player reward or clear the other letter.");
            Check((bool)Invoke(prizes, "Answer", letters[1], 1, day) &&
                !(bool)Invoke(prizes, "Answer", letters[1], 1, day) && !Pending(restored),
                "Award a single player and remove the last progression blocker.");
            var after = Restore(restored, day);
            Check(!Pending(after) && after.CupPoints == 20 && after.Balance == after.InitialFunds + 58000 &&
                !(bool)Invoke(Read(after, "ChampionAwards"), "Answer", letters[1], 2, day),
                "Neither a player award nor a stale choice may affect cash or points on reload.");
        }

        private static void ValidateClaimDate(LegacyOpeningHomeView home, LegacyOpeningConfig config)
        {
            var club = CreateClub(config);
            club.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
            Check(Queue(club, OriginalCupId, 1), "Delivery for the payment-date boundary.");
            var rewards = Read(club, "CupRewards");
            var award = Invoke(rewards, "ForEdition", OriginalCupId, Delivery);
            Check(!(bool)Invoke(rewards, "TryClaimOn", award, Delivery.AddDays(-1)),
                "A reward cannot be paid before its letter.");
            // A late inbox is a checkpoint edge case. Normal calendar advance waits for mandatory mail.
            var payment = Delivery.AddDays(1);
            Invoke(home, "Show", club, payment);
            var claim = home.GetComponentsInChildren<Button>().Single(b => b.name == "Confirm Cup Reward");
            claim.onClick.Invoke();
            claim.onClick.Invoke();
            var restored = Restore(club, payment);
            var paid = Invoke(Read(restored, "CupRewards"), "ForEdition", OriginalCupId, Delivery);
            var report = Invoke(Read(restored, "FinanceLedger"), "Report", restored.OpeningDate, payment);
            var row = ((IEnumerable)Read(report, "Entries")).Cast<object>()
                .Single(entry => Read(entry, "kind").ToString() == "TournamentPrize");
            Check((DateTime)Read(paid, "ClaimedOn") == payment && (DateTime)Read(row, "Day") == payment &&
                restored.Balance == restored.InitialFunds + 30000 && restored.CupPoints == 10,
                "A delayed receipt keeps its edition and posts once on the claim day after reload.");
            Invoke(home, "Show", restored, payment);
            var business = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "business");
            ((Button)Read(business, "button")).onClick.Invoke();
            Button Find(string name) => home.GetComponentsInChildren<Button>().Single(button => button.name == name);
            Find("Review Cup Sponsor Results").onClick.Invoke();
            var link = Find("Cup Statement Amount 0");
            Check(link.isActiveAndEnabled && ((Text)link.targetGraphic).text.Contains("查看流水") &&
                !link.transform.parent.Find("Cup Statement Amount 1").gameObject.activeSelf,
                "An unsigned prize can be audited without displaying a sponsor payment.");
            link.onClick.Invoke();
            Check(Find("Finance Transaction 0 2").GetComponent<Text>().text == "> " + Read(row, "title") &&
                home.GetComponentsInChildren<Text>().Single(t => t.name == "Finance Transaction 0 0").text.Contains("18"),
                "Select the actual February 18 cash entry for the February 17 award.");
            Find("Close Finance").onClick.Invoke();
            Check(Find("Open Cup Statement Mail").GetComponentInChildren<Text>().text == "查看回执" &&
                restored.Balance == restored.InitialFunds + 30000 && restored.CupPoints == 10,
                "Returning from the journal does not pay the same award again.");
            Find("Back From Cup Statements").onClick.Invoke();
            Find("Close Business").onClick.Invoke();

            object checkpoint = Invoke(club, "CaptureCheckpoint", payment);
            string json = JsonUtility.ToJson(checkpoint);
            string key = "\"claimedTicks\":" + payment.Ticks;
            Check(json.Contains(key), "Claim time must be part of the checkpoint.");
            foreach (long ticks in new[] { Delivery.AddDays(-1).Ticks, payment.AddDays(1).Ticks, payment.Ticks - 1 })
            {
                var decoded = JsonUtility.FromJson(json.Replace(key, "\"claimedTicks\":" + ticks), checkpoint.GetType());
                try
                {
                    Invoke(decoded, "Restore");
                    Check(false, "A malformed payment date cannot be loaded.");
                }
                catch (TargetInvocationException error) when (error.InnerException is System.IO.InvalidDataException) { }
            }
        }

        private static void ValidateIndistinguishablePrizes(LegacyOpeningConfig config)
        {
            // A recovery boundary, not normal calendar progression with unpaid mandatory mail.
            var club = CreateClub(config);
            var rewards = Read(club, "CupRewards");
            var paid = Delivery.AddYears(1);
            foreach (var day in new[] { Delivery, paid })
            {
                Check((bool)Invoke(club, "QueueCupRewards", OriginalCupId, 1, day), "Queue each edition once.");
                var award = Invoke(rewards, "ForEdition", OriginalCupId, day);
                Check((bool)Invoke(rewards, "TryClaimOn", award, paid), "Credit both original editions on the same day.");
            }
            var report = Invoke(Read(club, "FinanceLedger"), "Report", new DateTime(paid.Year, 1, 1), paid);
            var rows = ((IEnumerable)Read(report, "Entries")).Cast<object>()
                .Where(entry => Read(entry, "kind").ToString() == "TournamentPrize").ToArray();
            Check(rows.Length == 2 && rows.All(entry => Invoke(rewards, "RecordedAward", entry) == null) &&
                club.CupPoints == 20 && club.Balance == club.InitialFunds + 60000,
                "Keep both payments but never infer the edition from indistinguishable journal rows.");
        }

        private static LegacyOpeningLeague CreateClub(LegacyOpeningConfig config)
        {
            var club = new LegacyOpeningLeague.ClubIdentity("Cup Reward Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, gameSeed: 1729, unitySeed: 1729);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(Email.Welcome, false);
            // Isolate cash, points and sponsor cursors. ValidateStatementClaims also exercises both 408 letters.
            league.Settings.SetEmailEnabled(Email.PlayerExtraPotential, false);
            league.ConfirmTeam();
            return league;
        }

        private static bool Queue(LegacyOpeningLeague league, int cupId, int rank) =>
            (bool)Invoke(league, "QueueCupRewards", cupId, rank, Delivery);

        private static bool Pending(LegacyOpeningLeague league) => (bool)Read(league, "MandatoryClubMailPending");

        private static LegacyOpeningLeague Restore(LegacyOpeningLeague league, DateTime day, bool legacy = false,
            bool omitClaimDate = false)
        {
            object checkpoint = Invoke(league, "CaptureCheckpoint", day);
            var json = JsonUtility.ToJson(checkpoint);
            if (omitClaimDate)
            {
                string paid = ",\"claimedTicks\":" + day.Ticks;
                Check(json.Contains(paid), "The old journal fixture needs a same-day payment.");
                json = json.Replace(paid, "").Replace(",\"claimedTicks\":0", "");
            }
            if (legacy)
            {
                json = json.Replace(",\"cupRewards\":[]", "").Replace(",\"cupRewards\":null", "");
                Check(!json.Contains("\"cupRewards\""), "The old fixture omits the new award journal.");
            }
            var decoded = JsonUtility.FromJson(json, checkpoint.GetType());
            var restored = ((LegacyOpeningLeague League, DateTime Day))Invoke(decoded, "Restore");
            return restored.League;
        }

        private static object Read(object target, string name)
        {
            var type = target.GetType();
            return type.GetProperty(name, Members) is { } property ? property.GetValue(target) : type.GetField(name, Members).GetValue(target);
        }

        private static object Invoke(object target, string name, params object[] values) => target.GetType().GetMethods(Members)
            .Single(method => method.Name == name && method.GetParameters().Length == values.Length &&
                method.GetParameters().Select(parameter => parameter.ParameterType).Zip(values,
                    (type, argument) => type.IsInstanceOfType(argument)).All(matches => matches)).Invoke(target, values);

        private static void Check(bool condition, string label)
        {
            if (!condition)
                throw new InvalidOperationException("Cup reward validation failed. " + label);
        }
    }
}
