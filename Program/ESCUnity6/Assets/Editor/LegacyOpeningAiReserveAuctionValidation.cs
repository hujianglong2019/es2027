using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        public static void ValidateAiReserveAuctions()
        {
            foreach (var game in new[] { LegacyOpeningConfig.Game.FPS, LegacyOpeningConfig.Game.MOBA })
                RunReserveAuctions(game);
            Debug.Log("Shared reserve listings passed for FPS and MOBA: legacy purchases, player preemption, and pending, delivered and closed-window checkpoints.");
        }

        private static void RunReserveAuctions(LegacyOpeningConfig.Game game)
        {
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var league = new LegacyOpeningLeague(config,
                new LegacyOpeningLeague.ClubIdentity("Auction Validation", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang"), 1729, 1729);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            ValidateLegacyListingCheckpoint(league);
            var originalPlayers = RetirementLineup(league).Select(member => member.Id).ToArray();
            long balance = league.Balance;
            var model = RetireProperty(league, "ContractMarket");
            DateTime last = ((DateTime?)InvokeRetirement(model, "WindowCloses", league.OpeningDate)).Value;
            DateTime window = ((DateTime?)InvokeRetirement(model, "WindowStart", league.OpeningDate)).Value;
            var pool = ((IEnumerable)InvokeRetirement(league, "GetAiReserveListings", window))
                .Cast<(LegacyOpeningLeague.LeagueTeam Team, LegacyOpeningConfig Division, LegacyOpeningLeague.LeagueMember Player)>();
            Require(Listings(league, league.OpeningDate).Select(ListedMemberId).SequenceEqual(
                pool.Where(item => item.Division.Level == 2).Select(item => item.Player.Id)),
                "The public market must display the same-project and same-level members drawn from the auction's single pool.");
            DateTime firstBid = league.OpeningDate;
            object pending = null;
            while (firstBid <= last)
            {
                InvokeRetirement(league, "AdvanceAiReserveDeals", firstBid);
                var publicIds = Listings(league, firstBid).Select(ListedMemberId).ToHashSet();
                pending = ReserveDeals(league).FirstOrDefault(item => !(bool)SaleField(item, "settled") &&
                    !(bool)SaleField(item, "cancelled") && publicIds.Contains((int)SaleField(item, "memberId")));
                if (pending != null)
                    break;
                firstBid = firstBid.AddDays(1);
            }
            Require(pending != null && firstBid <= last, "The original opening transfer window must produce an AI auction.");
            int sellerId = (int)SaleField(pending, "sellerId"), buyerId = (int)SaleField(pending, "buyerId");
            int memberId = (int)SaleField(pending, "memberId");
            Require(MembersOf(league, sellerId).Any(player => player.Id == memberId) &&
                MembersOf(league, buyerId).All(player => player.Id != memberId) && (int)SaleField(pending, "bid") > 0,
                "Winning an auction cannot move the reserve before the following day.");
            var (restored, _) = Reload(league, firstBid);
            Require(MembersOf(restored, sellerId).Any(player => player.Id == memberId) &&
                Listings(restored, firstBid).Select(ListedMemberId).SequenceEqual(Listings(league, firstBid).Select(ListedMemberId)),
                "Reloading the bid day must preserve the still-pending sale.");

            DateTime delivery = firstBid.AddDays(1);
            var (claimed, _) = Reload(league, firstBid);
            BuyPublicListing(claimed, firstBid, memberId);
            (claimed, _) = Reload(claimed, firstBid);
            InvokeRetirement(claimed, "AdvanceAiReserveDeals", delivery);
            var (afterClaim, _) = Reload(claimed, delivery);
            Require(ReserveDeals(afterClaim).Any(item => (int)SaleField(item, "memberId") == memberId && (bool)SaleField(item, "cancelled")) &&
                MembersOf(afterClaim, buyerId).All(player => player.Id != memberId) &&
                ((IEnumerable)RetireProperty(afterClaim, "AllPlayerMembers")).Cast<LegacyOpeningLeague.LeagueMember>().Count(player => player.Id == memberId) == 1,
                "A player purchase during the pending bid must cancel delivery to the AI and persist exactly one owner after reload.");
            foreach (var club in new[] { league, restored })
            {
                for (DateTime day = delivery; day <= last.AddDays(1); day = day.AddDays(1))
                {
                    InvokeRetirement(club, "AdvanceAiReserveDeals", day);
                    InvokeRetirement(club, "BackfillAiTransferReserves", day);
                }
            }

            var hired = MembersOf(restored, buyerId).Single(player => player.Id == memberId);
            Require(hired.Contract.StartDate == delivery && MembersOf(restored, sellerId).All(player => player.Id != memberId) &&
                Listings(restored, delivery).All(item => ListedMemberId(item) != memberId) &&
                ReserveDeals(league).Select(item => JsonUtility.ToJson(item)).SequenceEqual(ReserveDeals(restored).Select(item => JsonUtility.ToJson(item))),
                "The same player and new contract must reach the same buyer after saving and resuming the auction.");
            var (closed, _) = Reload(restored, last.AddDays(1));
            Require(ReserveDeals(closed).Any(item => (bool)SaleField(item, "settled")) &&
                MembersOf(closed, buyerId).Any(player => player.Id == memberId && player.Contract.StartDate == delivery) &&
                RetirementLineup(closed).Select(player => player.Id).SequenceEqual(originalPlayers) && closed.Balance == balance,
                "Closed-window AI purchases must persist without changing the player's roster or available funds.");
        }

        private static void ValidateLegacyListingCheckpoint(LegacyOpeningLeague league)
        {
            var day = league.OpeningDate;
            LegacyOpeningLeague RestoreWithoutSharedWindow(LegacyOpeningLeague source)
            {
                var checkpoint = InvokeRetirement(source, "CaptureCheckpoint", day);
                checkpoint.GetType().GetField("sharedListingWindowTicks").SetValue(checkpoint, 0L);
                var saved = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
                var (restoredLeague, _) = ((LegacyOpeningLeague, DateTime))InvokeRetirement(saved, "Restore");
                return restoredLeague;
            }

            var old = RestoreWithoutSharedWindow(league);
            var market = RetireProperty(old, "ContractMarket");
            int memberId = ListedMemberId(Listings(old, day).First());
            BuyPublicListing(old, day, memberId);
            var restored = RestoreWithoutSharedWindow(old);
            var (savedAgain, _) = Reload(restored, day);
            var restoredMarket = RetireProperty(savedAgain, "ContractMarket");
            Require(restored.Balance == old.Balance && restored.CupPoints == old.CupPoints &&
                Listings(savedAgain, day).Select(ListedMemberId).SequenceEqual(Listings(old, day).Select(ListedMemberId)) &&
                !(bool)InvokeRetirement(restoredMarket, "UsesSharedListings", new DateTime(2017, 1, 1)) &&
                (long)RetireProperty(market, "SharedListingWindowTicks") == new DateTime(2017, 7, 1).Ticks &&
                (bool)InvokeRetirement(restoredMarket, "UsesSharedListings", new DateTime(2017, 7, 1)),
                "A legacy purchase must replay in its old pool and switch to the unified source only at the next window.");
        }

        private static void BuyPublicListing(LegacyOpeningLeague league, DateTime day, int memberId)
        {
            var market = RetireProperty(league, "ContractMarket");
            var quote = Listings(league, day).Single(item => ListedMemberId(item) == memberId);
            InvokeRetirement(league, "EarnCupPoints", (int)InvokeRetirement(market, "CupPointsFor", quote, day));
            Require((bool)InvokeRetirement(market, "TryBuy", quote, day) && Listings(league, day).All(item => ListedMemberId(item) != memberId),
                "A public purchase must remove the listing immediately.");
        }

        private static object[] Listings(LegacyOpeningLeague league, DateTime day) => ((IEnumerable)InvokeRetirement(
            RetireProperty(league, "ContractMarket"), "Listings", day)).Cast<object>().ToArray();

        private static int ListedMemberId(object listing) => ((LegacyOpeningLeague.LeagueMember)ReadRegionalCup(listing, "Player")).Id;

        private static object[] ReserveDeals(LegacyOpeningLeague league) =>
            ((IEnumerable)InvokeRetirement(league, "CaptureAiReserveDeals")).Cast<object>().ToArray();

        private static IReadOnlyList<LegacyOpeningLeague.LeagueMember> MembersOf(LegacyOpeningLeague league, int teamId) =>
            ((LegacyOpeningLeague.LeagueTeam)InvokeRetirement(league, "GetMatchTeam", teamId)).Members;
    }
}
