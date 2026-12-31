using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private const int FirstAuctionReplacement = 30000000;

        [Serializable]
        internal sealed class SavedAiReserveDeal
        {
            public int sellerId, buyerId, memberId, bid, sellerReplacement, buyerReplacement;
            public long bidDayTicks;
            public bool settled, cancelled;

            internal DateTime BidDay => new(bidDayTicks);
            internal DateTime Delivery => BidDay.AddDays(1);
        }

        private sealed class AiReserveAuction
        {
            internal readonly Dictionary<int, List<(LeagueTeam Club, int Quota)>> BuyersByLevel = new();
            internal readonly Dictionary<int, List<(LeagueTeam Seller, LegacyOpeningConfig Division, LeagueMember Member)>> ListingsByLevel = new();
            internal readonly Dictionary<DateTime, List<(int Level, int Seller, int Member)>> DailyListings = new();
        }

        private readonly Dictionary<DateTime, AiReserveAuction> aiReserveAuctions = new();
        private readonly List<SavedAiReserveDeal> aiReserveDeals = new();
        private SavedAiReserveDeal[] aiReserveMoves = Array.Empty<SavedAiReserveDeal>();
        private int nextAiReserveMove;

        internal bool HasAiReserveDeals => aiReserveDeals.Count != 0;

        internal SavedAiReserveDeal LatestAiMove(int memberId, int buyerId, DateTime since, DateTime day) =>
            aiReserveDeals.LastOrDefault(deal => deal.settled && !deal.cancelled && deal.memberId == memberId &&
                deal.buyerId == buyerId && deal.Delivery > since.Date && deal.Delivery <= day.Date);

        internal bool HasAiTradeSold(int sellerId, int memberId, DateTime day)
        {
            var start = ContractMarket.WindowStart(day);
            return start.HasValue && aiReserveDeals.Any(item => item.settled && item.sellerId == sellerId &&
                item.memberId == memberId && item.BidDay >= start.Value && item.Delivery <= day.Date);
        }

        internal int AiMarketQuota(LeagueTeam team, DateTime window)
        {
            var random = new Random(unchecked((gameSeed * 397 ^ team.Id) * 397 ^ (int)(window.Ticks / TimeSpan.TicksPerDay)));
            return Math.Max(0, config.ContractMarketRules.ListingCount(random, GetAiRosterOn(team, window.AddDays(-1)).Members.Count));
        }

        internal int AiTradePurchases(int clubId, DateTime window, DateTime day) =>
            aiReserveDeals.Count(item => item.buyerId == clubId && !item.cancelled && item.BidDay >= window && item.BidDay <= day.Date);

        private IEnumerable<(DateTime Day, int ClubId, int PlayerId)> AiMarketVacancies(DateTime window, DateTime day) =>
            ContractMarket.ReplacementReserves(window, day).Concat(aiReserveDeals
                .Where(item => item.settled && item.sellerReplacement != 0 && item.BidDay >= window && item.Delivery <= day)
                .Select(item => (item.Delivery, item.sellerId, item.sellerReplacement)));

        // A bid is delivered on the following date even when a simulation jumps to the next round.
        // Deliver existing bids without opening auctions on days that were not played.
        internal void SettleDueAiReserveDeals(DateTime through)
        {
            foreach (var deal in aiReserveDeals.Where(item => !item.cancelled && !item.settled && item.Delivery <= through.Date))
                DeliverAiReserveDeal(deal, deal.Delivery);
        }

        internal void AdvanceAiReserveDeals(DateTime day)
        {
            day = day.Date;
            SettleDueAiReserveDeals(day);

            if (ContractMarket.WindowStart(day) is not { } window)
                return;
            var auction = GetAiReserveAuction(window);
            if (!auction.DailyListings.TryGetValue(day, out var listings))
                return;

            foreach (var (level, sellerId, memberId) in listings)
            {
                if (aiReserveDeals.Any(item => item.bidDayTicks == day.Ticks && item.memberId == memberId))
                    continue;
                var seller = GetMatchTeam(sellerId);
                var member = GetAiRosterOn(seller, day).Members.Skip(LegacyOpeningMobaTactics.StarterCount)
                    .FirstOrDefault(item => item.Id == memberId);
                if (member == null || IsAiPendingRetirement(memberId, day))
                    continue;
                var draft = GetAiAgedMember(member, day.AddDays(1)).Draft;
                long value = GetTransferSellerConfig(sellerId).Contracts.PlayerValue(draft);
                var random = AuctionRandom(day, memberId);
                int buyer = 0, highest = 0;
                foreach (var (club, quota) in auction.BuyersByLevel[level])
                {
                    int playerDeals = outgoingSales.Count(item => item.buyerId == club.Id &&
                        item.offerTicks >= window.Ticks && item.offerTicks <= day.Ticks && (item.closedTicks == 0 || item.Sold));
                    if (club.Id == sellerId || playerDeals + AiTradePurchases(club.Id, window, day) >= quota)
                        continue;
                    int bid = Convert.ToInt32(value * (0.7f + (float)random.NextDouble() * 0.5f));
                    if (bid > highest)
                        (buyer, highest) = (club.Id, bid);
                }
                if (buyer != 0)
                    aiReserveDeals.Add(new SavedAiReserveDeal
                    {
                        sellerId = sellerId, buyerId = buyer, memberId = memberId, bid = highest, bidDayTicks = day.Ticks
                    });
            }
        }

        internal IEnumerable<(LeagueTeam Team, LegacyOpeningConfig Division, LeagueMember Player)> GetAiReserveListings(DateTime window)
        {
            foreach (var entries in GetAiReserveAuction(window).ListingsByLevel.Values)
            foreach (var (seller, division, member) in entries)
                yield return (seller, division, member);
        }

        private AiReserveAuction GetAiReserveAuction(DateTime window)
        {
            if (!aiReserveAuctions.TryGetValue(window, out var auction))
                aiReserveAuctions.Add(window, auction = ScheduleAiReserveAuctions(window));
            return auction;
        }

        private AiReserveAuction ScheduleAiReserveAuctions(DateTime window)
        {
            var auction = new AiReserveAuction();
            var sellers = new HashSet<int>();
            DateTime before = window.AddDays(-1);
            DateTime first = window < OpeningDate ? OpeningDate : window;
            foreach (var (division, world) in AiRetirementLeagues())
            {
                var schedule = GetAiRetirementFixtures(division, world, first);
                foreach (int slot in GetSignedClubIds(schedule))
                {
                    var club = ResolveAiRetirementClub(world, slot);
                    if (club.Id == PlayerTeam.Id || !sellers.Add(club.Id))
                        continue;
                    int quota = AiMarketQuota(club, window);
                    if (quota == 0)
                        continue;
                    if (!auction.BuyersByLevel.TryGetValue(division.Level, out var buyers))
                        auction.BuyersByLevel.Add(division.Level, buyers = new List<(LeagueTeam, int)>());
                    buyers.Add((club, quota));
                    if (!auction.ListingsByLevel.TryGetValue(division.Level, out var listed))
                        auction.ListingsByLevel.Add(division.Level, listed = new List<(LeagueTeam, LegacyOpeningConfig, LeagueMember)>());
                    var random = AuctionRandom(window, club.Id);
                    listed.AddRange(GetAiRosterOn(club, before).Members.Skip(LegacyOpeningMobaTactics.StarterCount)
                        .Where(player => !IsAiPendingRetirement(player.Id, first)).OrderBy(_ => random.Next()).Take(quota)
                        .Select(player => (club, division, player)));
                }
            }

            int remaining = LegacyOpeningContractMarket.WindowDays - (first - window).Days;
            foreach (var (level, listed) in auction.ListingsByLevel)
            {
                var random = AuctionRandom(window, level);
                var shuffled = listed.OrderBy(_ => random.Next()).ToArray();
                int perDay = shuffled.Length / remaining;
                for (int index = 0; index < shuffled.Length; index++)
                {
                    int offset = perDay == 0 ? remaining - shuffled.Length + index : Math.Min(index / perDay, remaining - 1);
                    DateTime bidDay = first.AddDays(offset);
                    if (!auction.DailyListings.TryGetValue(bidDay, out var items))
                        auction.DailyListings.Add(bidDay, items = new List<(int, int, int)>());
                    var (seller, _, member) = shuffled[index];
                    items.Add((level, seller.Id, member.Id));
                }
            }
            return auction;
        }

        private Random AuctionRandom(DateTime day, int key) =>
            new(unchecked((gameSeed * 397 ^ unitySeed ^ key) * 397 ^ (int)(day.Ticks / TimeSpan.TicksPerDay)));

        private void DeliverAiReserveDeal(SavedAiReserveDeal deal, DateTime day)
        {
            var seller = GetMatchTeam(deal.sellerId);
            var buyer = GetMatchTeam(deal.buyerId);
            var reserve = seller.Members.Skip(LegacyOpeningMobaTactics.StarterCount).FirstOrDefault(item => item.Id == deal.memberId);
            if (reserve == null || IsAiPendingRetirement(deal.memberId, day))
            {
                deal.cancelled = true;
                return;
            }

            DateTime window = ContractMarket.WindowStart(deal.BidDay).Value;
            if (seller.Members.Count <= GetAiRosterOn(seller, window.AddDays(-1)).Members.Count)
                deal.sellerReplacement = checked(FirstAuctionReplacement + aiReserveDeals.IndexOf(deal));
            deal.buyerReplacement = AiMarketVacancies(window, day)
                .Where(item => item.ClubId == buyer.Id &&
                    buyer.Members.Skip(LegacyOpeningMobaTactics.StarterCount).Any(player => player.Id == item.PlayerId) &&
                    !IsAiPendingRetirement(item.PlayerId, day)).Select(item => item.PlayerId).FirstOrDefault();
            MoveAiReserve(deal, reserve, seller, buyer);
            deal.settled = true;
        }

        private void MoveAiReserve(SavedAiReserveDeal deal, LeagueMember member, LeagueTeam seller, LeagueTeam buyer)
        {
            DateTime day = deal.Delivery;
            var aged = GetAiAgedMember(member, day.AddDays(1));
            LeagueMember replacement = null;
            if (deal.sellerReplacement != 0)
            {
                var definitions = GetTransferSellerConfig(seller.Id);
                var gen = new LegacyStarterRoster(definitions, gameSeed ^ deal.sellerReplacement, unitySeed ^ member.Id);
                var (draft, terms) = gen.CreateAuctionReplacement(seller.OriginalSlotClubId, seller.Nation, day);
                replacement = new LeagueMember(deal.sellerReplacement, seller.Id, draft, terms, 0,
                    draft.Growth.Personality, draft.Growth.TeamClaims, NoRelations);
            }

            int duration = AuctionRandom(day, member.Id).Next(1, 5);
            var contract = GetTransferSellerConfig(buyer.Id).Contracts.RenewAi(aged.Draft, day, duration);
            var arrival = new LeagueMember(member.Id, buyer.Id, aged.Draft, contract, aged.Experience,
                aged.Personality, aged.TeamClaims, NoRelations);
            RecordAiRosterChange(seller.Id, day, member.Id, replacement, notifyScouting: false);
            if (replacement != null)
                Scouting.OnTransferred(null, replacement.Id);
            RecordAiRosterChange(buyer.Id, day, deal.buyerReplacement == 0 ? null : deal.buyerReplacement, arrival);
        }

        internal SavedAiReserveDeal[] CaptureAiReserveDeals() => aiReserveDeals.ToArray();

        internal void BeginAiReserveDealsReplay(SavedAiReserveDeal[] saved, DateTime checkpoint)
        {
            if (saved is not { Length: > 0 })
                return;
            var clubs = GetRegisteredAiClubIds(AiRetirementLeagues());
            long previous = OpeningDate.Ticks;
            var posted = new HashSet<(int Member, long BidDay)>();
            for (int index = 0; index < saved.Length; index++)
            {
                var item = saved[index];
                if (item == null || item.memberId <= 0 || !clubs.Contains(item.sellerId) || !clubs.Contains(item.buyerId) ||
                    item.sellerId == item.buyerId || item.sellerId == PlayerTeam.Id || item.buyerId == PlayerTeam.Id ||
                    item.bid <= 0 || item.bidDayTicks < previous || item.bidDayTicks > checkpoint.Ticks ||
                    item.bidDayTicks % TimeSpan.TicksPerDay != 0 || ContractMarket.WindowStart(item.BidDay) == null ||
                    !posted.Add((item.memberId, item.bidDayTicks)) || (item.settled && item.cancelled) ||
                    ((item.settled || item.cancelled) ? item.Delivery > checkpoint :
                        item.BidDay != checkpoint || item.sellerReplacement != 0 || item.buyerReplacement != 0) ||
                    item.buyerReplacement < 0 || (item.sellerReplacement != 0 && item.sellerReplacement != FirstAuctionReplacement + index))
                    throw new InvalidDataException("Invalid AI reserve auction in the saved transfer journal.");
                previous = item.bidDayTicks;
            }
            aiReserveDeals.AddRange(saved);
            aiReserveMoves = saved.Where(item => item.settled).ToArray();
        }

        private void ApplyAiReserveDealsReplayThrough(DateTime day)
        {
            while (nextAiReserveMove < aiReserveMoves.Length && aiReserveMoves[nextAiReserveMove].Delivery <= day.Date)
            {
                var deal = aiReserveMoves[nextAiReserveMove++];
                ApplyOutgoingSalesReplayThrough(deal.Delivery);
                ApplyAiRetirementReplayThrough(deal.Delivery);
                var seller = GetMatchTeam(deal.sellerId);
                var buyer = GetMatchTeam(deal.buyerId);
                var member = seller.Members.Skip(LegacyOpeningMobaTactics.StarterCount).FirstOrDefault(item => item.Id == deal.memberId);
                if (member == null)
                    throw new InvalidDataException("A saved AI auction no longer matches the selling club's reserve.");
                MoveAiReserve(deal, member, seller, buyer);
            }
            if (nextAiReserveMove == aiReserveMoves.Length)
            {
                aiReserveMoves = Array.Empty<SavedAiReserveDeal>();
                nextAiReserveMove = 0;
            }
        }
    }
}
