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
                Check(report.text == "杯赛奖金  $30,000" && pointsLabel.text == "杯赛积分  +10",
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

                // Simulate a second official tournament completion at the integration boundary.
                // The Shanghai fixture path is independent of the currently migrated opening cup.
                var shanghaiDelivery = new DateTime(2017, 5, 16);
                Check((bool)Invoke(paid, "QueueCupRewards", 18, 1, shanghaiDelivery), "The original IC settlement can supply earned points.");
                Invoke(home, "Show", paid, shanghaiDelivery);
                home.GetComponentsInChildren<Button>().Single(button => button.name == "Confirm Cup Reward").onClick.Invoke();
                Check(paid.CupPoints == 50, "AREA and IC victories award their original 10 and 40 points separately.");
                var buyer = Restore(paid, shanghaiDelivery);
                var summerMarket = Read(buyer, "ContractMarket");
                var purchase = ((IEnumerable)Invoke(summerMarket, "Listings", summer)).Cast<object>()
                    .OrderBy(row => (int)Read(row, "CupPoints")).First();
                long initialCash = buyer.Balance;
                int cost = (int)Read(purchase, "CupPoints");
                Check((bool)Invoke(summerMarket, "TryBuy", purchase, summer) &&
                    buyer.CupPoints == 50 - cost && buyer.Balance == initialCash - (long)Read(purchase, "Cash"),
                    "Points earned from actual reward tables, claimed in the mailbox and restored from the save fund a listed transfer.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
            Debug.Log("Original cup prize, mandatory mailbox confirmation, v1 checkpoint and market points validated.");
        }

        private static LegacyOpeningLeague CreateClub(LegacyOpeningConfig config)
        {
            var club = new LegacyOpeningLeague.ClubIdentity("Cup Reward Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, gameSeed: 1729, unitySeed: 1729);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(Email.Welcome, false);
            league.ConfirmTeam();
            return league;
        }

        private static bool Queue(LegacyOpeningLeague league, int cupId, int rank) =>
            (bool)Invoke(league, "QueueCupRewards", cupId, rank, Delivery);

        private static bool Pending(LegacyOpeningLeague league) => (bool)Read(league, "MandatoryClubMailPending");

        private static LegacyOpeningLeague Restore(LegacyOpeningLeague league, DateTime day, bool legacy = false)
        {
            object checkpoint = Invoke(league, "CaptureCheckpoint", day);
            var json = JsonUtility.ToJson(checkpoint);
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
