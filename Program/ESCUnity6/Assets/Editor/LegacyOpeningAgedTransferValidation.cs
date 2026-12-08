using System;
using System.Linq;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningAgedTransferValidation
    {
        [MenuItem("Tools/ESports Club/Validate Aging in Transfers")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateAgedTransferMarket();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateAgedTransferMarket()
        {
            DateTime july2018 = new(2018, 7, 1);
            DateTime purchase = july2018.AddDays(14);
            var opening = CreateLeague();
            InvokeRegionalCup(opening, "RestoreAiAging", 0L, purchase.AddDays(-1));
            SettleControlledSeason(opening, opening.RegularFixtures, 12);
            var firstSummer = opening.NextSeasonStartDate;
            var summer2017 = ReloadOldMarketCheckpoint(opening, firstSummer);
            InvokeRegionalCup(summer2017, "RestoreAiAging", 0L, purchase.AddDays(-1));
            SettleControlledSeason(summer2017, summer2017.GetNextSeasonFixtures(firstSummer), 12);
            var firstWinter = summer2017.WinterSeasonStartDate;
            var spring2018 = ReloadOldMarketCheckpoint(summer2017, firstWinter);
            InvokeRegionalCup(spring2018, "RestoreAiAging", 0L, purchase.AddDays(-1));
            SettleControlledSeason(spring2018, spring2018.GetSpring2018Fixtures(231, firstWinter), 12);

            var legacyWindow = ReloadOldMarketCheckpoint(spring2018, july2018);
            var converted = ReloadOldMarketCheckpoint(spring2018, july2018);
            InvokeRegionalCup(legacyWindow, "RestoreAiAging", 0L, purchase);
            InvokeRegionalCup(converted, "RestoreAiAging", 0L, purchase.AddDays(-1));
            var market = ReadRegionalCup(converted, "ContractMarket");
            var oldMarket = ReadRegionalCup(legacyWindow, "ContractMarket");
            InvokeRegionalCup(converted, "EarnCupPoints", 1000);
            InvokeRegionalCup(legacyWindow, "EarnCupPoints", 1000);
            var offers = RegionalCupItems(InvokeRegionalCup(market, "Listings", purchase)).ToArray();
            var offer = offers.FirstOrDefault(listing =>
            {
                var raw = (Member)ReadRegionalCup(listing, "Player");
                return !Aged(converted, raw, purchase).Draft.Abilities.SequenceEqual(raw.Draft.Abilities) &&
                    (string)InvokeRegionalCup(market, "TransferBlock", listing, purchase) == "";
            });
            Require(offer != null, "A real July listing must have an affordable age-eligible reserve.");
            var seller = (Member)ReadRegionalCup(offer, "Player");
            var aged = Aged(converted, seller, purchase);
            var legacyOffer = ListingFor(oldMarket, seller.Id, purchase);
            long cash = (long)ReadRegionalCup(offer, "Cash");
            int points = (int)InvokeRegionalCup(market, "CupPointsFor", offer, purchase);
            var rules = ReadRegionalCup(ReadRegionalCup(converted, "config"), "ContractMarketRules");
            var contracts = ReadRegionalCup(ReadRegionalCup(converted, "config"), "Contracts");
            float multiplier = (float)ReadRegionalCup(contracts, "RatingMagnification");
            float rating = aged.Draft.Abilities.Sum() / aged.Draft.Abilities.Count * multiplier;
            Require(cash == (long)ReadRegionalCup(legacyOffer, "Cash") &&
                points == (int)InvokeRegionalCup(rules, "CupCost", aged.Id, rating) &&
                points <= (int)ReadRegionalCup(legacyOffer, "CupPoints"),
                "A listing made before conversion must keep its cash fee while the live cup quote uses the purchase-day rating.");

            var preAgedMarket = ReadRegionalCup(CreateLeague(), "ContractMarket");
            var preAgedOffer = ListingFor(preAgedMarket, seller.Id, july2018);
            Require((long)ReadRegionalCup(preAgedOffer, "Cash") < cash,
                "A career already running aging before July must lock in the lower value at listing time.");

            long expectedBalance = converted.Balance - cash;
            int expectedPoints = converted.CupPoints - points;
            Require((bool)InvokeRegionalCup(market, "TryBuy", offer, purchase) &&
                TrainingMember(converted, seller.Id).Draft.Abilities.SequenceEqual(aged.Draft.Abilities) &&
                converted.Balance == expectedBalance && converted.CupPoints == expectedPoints,
                "The normal purchase must debit the live quote exactly once and inherit the aged attributes.");
            InvokeRegionalCup(ReadRegionalCup(converted, "Aging"), "AdvanceOn", purchase);
            Require(TrainingMember(converted, seller.Id).Draft.Abilities.SequenceEqual(aged.Draft.Abilities),
                "An incoming player already aged on the fifteenth must not also lose ability as an owned player on the same day.");

            var (saved, savedDay) = Reload(converted, purchase);
            Require(savedDay == purchase && saved.Balance == expectedBalance && saved.CupPoints == expectedPoints &&
                TrainingMember(saved, seller.Id).Draft.Abilities.SequenceEqual(aged.Draft.Abilities),
                "The actual contract replay and full checkpoint must restore the same ability and paid quote.");

            Require((bool)InvokeRegionalCup(oldMarket, "TryBuy", legacyOffer, purchase),
                "The same transfer in a legacy career must remain purchasable.");
            var legacyRead = ReloadOldMarketCheckpoint(legacyWindow, purchase);
            Require(legacyRead.Balance == legacyWindow.Balance && legacyRead.CupPoints == legacyWindow.CupPoints &&
                TrainingMember(legacyRead, seller.Id).Draft.Abilities.SequenceEqual(seller.Draft.Abilities),
                "An older transaction without an activation field keeps its recorded price and unaged signed abilities.");
            Debug.Log($"Aged transfer validated: July listing price, purchase-day cup points, acquired abilities, no double-decay and old/new transaction replay for {seller.Id}.");
        }

        private static LegacyOpeningLeague ReloadOldMarketCheckpoint(LegacyOpeningLeague league, DateTime day)
        {
            object snapshot = InvokeRegionalCup(league, "CaptureCheckpoint", day);
            snapshot.GetType().GetField("aiAgingStartsOnTicks").SetValue(snapshot, 0L);
            var oldShape = JsonUtility.FromJson(JsonUtility.ToJson(snapshot), snapshot.GetType());
            var (restored, restoredDay) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(oldShape, "Restore");
            Require(restoredDay == day, "The pre-aging checkpoint must preserve its original date.");
            return restored;
        }

        private static Member Aged(LegacyOpeningLeague league, Member member, DateTime day) =>
            (Member)InvokeRegionalCup(league, "GetAiAgedMember", member, day.AddDays(1));

        private static object ListingFor(object market, int id, DateTime date) =>
            RegionalCupItems(InvokeRegionalCup(market, "Listings", date))
                .Single(row => ((Member)ReadRegionalCup(row, "Player")).Id == id);
    }
}
