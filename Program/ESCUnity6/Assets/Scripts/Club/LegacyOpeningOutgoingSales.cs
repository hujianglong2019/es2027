using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static ESportsClub.Club.LegacyOpeningContractMarket;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        [Serializable]
        internal sealed class SavedOutgoingSale
        {
            public int memberId, tier, buyerId, endurance;
            public long postedTicks, offerTicks, closedTicks, price, paidTicks;
            public float experience;
            public float[] abilities;

            internal bool Sold => abilities is { Length: > 0 };
        }

        private readonly List<SavedOutgoingSale> outgoingSales = new();
        private SavedOutgoingSale[] outgoingSalesReplay = Array.Empty<SavedOutgoingSale>();
        private SavedOutgoingSale[] outgoingSaleMovements = Array.Empty<SavedOutgoingSale>();
        private int nextOutgoingSaleMovement;
        private readonly Dictionary<(long Day, int Member), LeagueMember> soldPlayerProfiles = new();

        internal IEnumerable<IGrouping<long, SavedOutgoingSale>> OutgoingSaleReceipts =>
            outgoingSales.Where(item => item.Sold).GroupBy(item => item.closedTicks);

        internal int UnpaidOutgoingSaleReceipts => OutgoingSaleReceipts.Count(batch => batch.Any(item => item.paidTicks == 0));

        internal SavedOutgoingSale ActiveListing(int memberId) =>
            outgoingSales.FindLast(item => item.memberId == memberId && item.closedTicks == 0);

        internal LeagueMember SoldPlayerProfile(SavedOutgoingSale sale) => soldPlayerProfiles[(sale.closedTicks, sale.memberId)];

        internal string OutgoingListingBlock(LeagueMember member, DateTime day)
        {
            if (!AllPlayerMembers.Contains(member) || RunningMobaDraft != null)
                return LegacyTitleGameSettings.Localize("当前无法操作该选手的挂牌。", "Listing unavailable.");
            var contract = ContractAt(member, day);
            if (contract.EndDate.Date < day.Date)
                return LegacyTitleGameSettings.Localize("选手合同已到期。", "Contract expired.");
            if ((ContractMarket.PreviousSignedContract(member) is not { } previous || previous.StartDate == contract.StartDate) &&
                (day.Date - contract.StartDate).Days < config.ContractMarketRules.SaleUnlockDays)
                return LegacyTitleGameSettings.Localize($"签约满 {config.ContractMarketRules.SaleUnlockDays} 天后才可挂牌。", $"List after {config.ContractMarketRules.SaleUnlockDays} days under contract.");
            return ContractMarket.WindowOpen(day) ? "" : LegacyTitleGameSettings.Localize("转会窗口已关闭。", "The transfer window is closed.");
        }

        internal long OutgoingListingPrice(LeagueMember member, int tier) =>
            Convert.ToInt64(config.Contracts.PlayerValue(member.Draft) * config.ContractMarketRules.SalePrices[tier]);

        internal bool TryPostListing(LeagueMember member, DateTime day, int tier)
        {
            if (tier < 0 || tier >= config.ContractMarketRules.SalePrices.Length ||
                OutgoingListingBlock(member, day).Length != 0 || ActiveListing(member.Id) != null)
                return false;

            DateTime posted = day.Date;
            DateTime window = ContractMarket.WindowStart(posted).Value;
            var random = new Random(unchecked((gameSeed * 397 ^ member.Id) * 397 ^ (int)(posted.Ticks / TimeSpan.TicksPerDay) ^
                outgoingSales.Count(item => item.memberId == member.Id)));
            int offer = (posted - window).Days;
            float chance = config.ContractMarketRules.SaleChances[tier];
            while (offer < WindowDays)
            {
                offer++;
                if (random.NextDouble() < chance)
                    break;
            }

            outgoingSales.Add(new SavedOutgoingSale
            {
                memberId = member.Id, tier = tier, price = OutgoingListingPrice(member, tier), postedTicks = posted.Ticks,
                offerTicks = offer < WindowDays ? window.AddDays(offer).Ticks : 0
            });
            return true;
        }

        internal bool TryWithdrawListing(LeagueMember member, DateTime day)
        {
            if (ActiveListing(member.Id) is not { } listing || OutgoingListingBlock(member, day).Length != 0)
                return false;
            listing.closedTicks = day.Date.Ticks;
            return true;
        }

        internal void AdvanceOutgoingSales(DateTime day)
        {
            day = day.Date;
            var active = outgoingSales.Where(item => item.closedTicks == 0).ToArray();
            foreach (var item in active)
            {
                var member = AllPlayerMembers.FirstOrDefault(player => player.Id == item.memberId);
                if (member == null)
                {
                    item.closedTicks = day.Ticks;
                    continue;
                }
                if (item.buyerId != 0 && day.Ticks > item.offerTicks)
                {
                    item.abilities = member.Draft.Abilities.ToArray();
                    item.endurance = member.Draft.Endurance;
                    item.experience = member.Experience;
                    item.closedTicks = day.Ticks;
                    RemoveRegisteredPlayer(member, day);
                    MoveOutgoingSale(item, member);
                }
                else if (!ContractMarket.WindowOpen(day))
                    item.closedTicks = day.Ticks;
            }
            foreach (var item in active.Where(item => item.closedTicks == 0 && item.offerTicks == day.Ticks))
                item.buyerId = FindOutgoingBuyer(item, day);
        }

        private int FindOutgoingBuyer(SavedOutgoingSale item, DateTime day)
        {
            DateTime window = ContractMarket.WindowStart(day).Value;
            int leagueId = GetEnrolledLeagueId(day);
            var teams = GetSignedClubIds(GetDomesticFixturesOn(leagueId, day)).Select(ResolveFixtureClub)
                .Where(team => team.Id != PlayerTeam.Id).ToArray();
            var member = AllPlayerMembers.Single(player => player.Id == item.memberId);
            long value = config.Contracts.PlayerValue(member.Draft);
            var bids = new Random(unchecked((unitySeed * 397 ^ item.memberId) * 397 ^ (int)(day.Ticks / TimeSpan.TicksPerDay)));
            int buyer = 0, highest = 0;
            foreach (var team in teams)
            {
                int quota = AiMarketQuota(team, window);
                int purchased = outgoingSales.Count(sale => sale.buyerId == team.Id && sale.Sold && sale.closedTicks >= window.Ticks) +
                    AiTradePurchases(team.Id, window, day);
                if (purchased >= quota)
                    continue;
                int bid = Convert.ToInt32(value * (0.7f + (float)bids.NextDouble() * 0.5f));
                if (bid > highest)
                    (buyer, highest) = (team.Id, bid);
            }
            return buyer;
        }

        private void MoveOutgoingSale(SavedOutgoingSale sale, LeagueMember member)
        {
            DateTime day = new(sale.closedTicks);
            var draft = member.Draft.WithTraining(Array.AsReadOnly(sale.abilities), sale.endurance);
            int seasons = new Random(unchecked(unitySeed ^ member.Id ^ (int)day.Ticks)).Next(1, 5);
            var contract = GetTransferSellerConfig(sale.buyerId).Contracts.RenewAi(draft, day, seasons);
            var arrival = new LeagueMember(member.Id, sale.buyerId, draft, contract, sale.experience,
                member.Personality, member.TeamClaims, member.Relations);
            RecordAiRosterChange(sale.buyerId, day, null, arrival);
            soldPlayerProfiles[(sale.closedTicks, member.Id)] = arrival;
        }

        internal bool TryClaimOutgoingSales(DateTime receipt, DateTime day)
        {
            var batch = outgoingSales.Where(item => item.Sold && item.closedTicks == receipt.Date.Ticks &&
                item.paidTicks == 0).ToArray();
            if (batch.Length == 0 || day.Date < receipt.Date)
                return false;
            PostOutgoingSaleIncome(batch, day);
            foreach (var item in batch)
                item.paidTicks = day.Date.Ticks;
            return true;
        }

        private void PostOutgoingSaleIncome(IEnumerable<SavedOutgoingSale> batch, DateTime day) =>
            PostCash(day, LegacyOpeningFinanceLedger.Kind.TransferIncome, batch.Sum(item => item.price), "转会费");

        internal SavedOutgoingSale[] CaptureOutgoingSales() => outgoingSales.ToArray();

        internal void BeginOutgoingSalesReplay(SavedOutgoingSale[] entries, DateTime checkpoint)
        {
            if (entries == null || entries.Length == 0)
                return;
            bool OnCalendar(long ticks) => ticks >= OpeningDate.Ticks && ticks <= checkpoint.Date.Ticks &&
                ticks % TimeSpan.TicksPerDay == 0;
            foreach (var item in entries)
            {
                if (item == null || item.memberId <= 0 || item.tier is < 0 or > 3 || item.price <= 0 || !OnCalendar(item.postedTicks))
                    throw new InvalidDataException("Invalid player listing in the club journal.");
                var closes = ContractMarket.WindowCloses(new DateTime(item.postedTicks));
                if (closes == null || (item.offerTicks != 0 && (item.offerTicks <= item.postedTicks ||
                        item.offerTicks > closes.Value.Ticks || item.offerTicks % TimeSpan.TicksPerDay != 0)) ||
                    (item.closedTicks != 0 && (!OnCalendar(item.closedTicks) || item.closedTicks < item.postedTicks ||
                        item.closedTicks > closes.Value.AddDays(1).Ticks)) ||
                    (item.buyerId != 0 && (item.offerTicks == 0 || !OnCalendar(item.offerTicks))) ||
                    (item.Sold && (item.buyerId == 0 || item.closedTicks != item.offerTicks + TimeSpan.TicksPerDay ||
                        item.abilities.Any(value => !float.IsFinite(value)) || !float.IsFinite(item.experience))) ||
                    (item.paidTicks != 0 && (!item.Sold || !OnCalendar(item.paidTicks) || item.paidTicks < item.closedTicks)))
                    throw new InvalidDataException("Invalid timing or settlement in the club listing journal.");
            }

            outgoingSalesReplay = entries;
            outgoingSaleMovements = entries.Where(item => item.Sold).OrderBy(item => item.closedTicks).ToArray();
        }

        internal void ApplyOutgoingSalesReplayThrough(DateTime day)
        {
            while (nextOutgoingSaleMovement < outgoingSaleMovements.Length &&
                outgoingSaleMovements[nextOutgoingSaleMovement].closedTicks <= day.Date.Ticks)
            {
                var item = outgoingSaleMovements[nextOutgoingSaleMovement++];
                ApplyAiRetirementReplayThrough(new DateTime(item.closedTicks));
                var member = AllPlayerMembers.FirstOrDefault(player => player.Id == item.memberId);
                if (member == null || item.abilities.Length != member.Draft.Abilities.Count)
                    throw new InvalidDataException("A saved sale no longer matches a club player.");
                DiscardReplayedPlayerRegistration(item.memberId);
                MoveOutgoingSale(item, member);
            }
        }

        internal void FinishOutgoingSalesReplay()
        {
            if (nextOutgoingSaleMovement != outgoingSaleMovements.Length ||
                outgoingSalesReplay.Any(item => item.closedTicks == 0 && !AllPlayerMembers.Any(player => player.Id == item.memberId)))
                throw new InvalidDataException("The saved outgoing listings do not match the club roster.");
            outgoingSales.AddRange(outgoingSalesReplay);
            outgoingSalesReplay = Array.Empty<SavedOutgoingSale>();
            outgoingSaleMovements = Array.Empty<SavedOutgoingSale>();
            nextOutgoingSaleMovement = 0;
            foreach (var batch in OutgoingSaleReceipts)
            {
                long paid = batch.First().paidTicks;
                if (batch.Any(item => item.paidTicks != paid))
                    throw new InvalidDataException("A saved sale receipt was only partly claimed.");
                if (paid != 0)
                    PostOutgoingSaleIncome(batch, new DateTime(paid));
            }
        }
    }
}
