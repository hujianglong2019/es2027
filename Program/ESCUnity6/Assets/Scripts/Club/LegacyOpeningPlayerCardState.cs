using System;
using System.Linq;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using EmotionState = ESportsClub.Club.LegacyOpeningTeamRelations.EmotionState;
using Terms = ESportsClub.Club.LegacyOpeningContracts.Terms;

namespace ESportsClub.Club
{
    internal readonly struct LegacyOpeningPlayerCardState
    {
        internal readonly bool Confirmed, Owned, Starter, Retired, Listed, Expiring;
        internal readonly Terms Contract;
        internal readonly Terms? PendingContract;
        internal readonly EmotionState Emotion;
        internal readonly bool Discontent, Angry;
        internal readonly float MoraleAdjustment;

        internal LegacyOpeningPlayerCardState(LegacyOpeningLeague league, Member player, DateTime day, bool retired = false)
        {
            Confirmed = league.Stage == LegacyOpeningLeague.OpeningStage.Confirmed;
            Retired = retired || (Confirmed && league.RetiredPlayers.Any(notice => notice.Member.Id == player.Id));
            bool sameClub = player.TeamId == league.PlayerTeam.Id;
            Owned = !Retired && sameClub && (!Confirmed || league.AllPlayerMembers.Any(member => member.Id == player.Id));
            Starter = Owned && league.PlayerTeam.Members.Any(member => member.Id == player.Id);
            Contract = Owned ? league.ContractAt(player, day) : player.Contract;
            PendingContract = Confirmed && Owned ? league.ContractMarket.PendingContract(player, day) : null;
            Listed = Confirmed && Owned && league.ActiveListing(player.Id) != null;
            Expiring = Confirmed && Owned && PendingContract == null &&
                day.Date >= Contract.RenewalWindowStart.Date && day.Date <= Contract.EndDate.Date;
            (Emotion, Discontent, Angry) = Confirmed && Owned
                ? league.GetPlayerCardEmotion(player.Id)
                : (EmotionState.Calm, false, false);
            MoraleAdjustment = Confirmed && Owned ? league.TeamMoraleAdjustment(player.Id) : 0f;
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        // UITeamMemberItemContractSelf shows the asking price (TransactionFee), never the cost of buying
        // the player. The original retains that price on withdrawal and clears it when the player moves.
        internal (long? Signing, long? Transfer) PlayerContractFees(Member player, Terms current, DateTime day)
        {
            var arrival = CompletedArrivals().Where(row => row.Member.Id == player.Id && row.Date <= day.Date)
                .OrderBy(row => row.Date).LastOrDefault();
            int index = player.Id - firstPlayerMemberId;
            var imported = arrival.Member == null && OriginalManager != null && (uint)index < OriginalManager.squad.Length
                ? OriginalManager.squad[index] : null;
            var listing = outgoingSales.LastOrDefault(row => row.memberId == player.Id && !row.Sold &&
                row.postedTicks >= arrival.Date.Ticks && row.postedTicks <= day.Date.Ticks);
            long? price = listing != null ? listing.price : imported == null ? 0L : null;
            if (current.StartDate != player.Contract.StartDate)
                return (RenewalSigningFee(player, current, arrival.Date), price);
            if (arrival.Member != null)
                return (arrival.OtherClub == null && arrival.Date == current.StartDate ? arrival.Cash : null, price);
            if (imported != null)
                return (imported.contracts.FirstOrDefault(row => row.start == current.StartDate.Ticks)?.fee, price);
            // Club creation assigns the five starters without a signing fee.
            return ((uint)index < LegacyOpeningMobaTactics.StarterCount ? 0L : null, price);
        }

        private long? RenewalSigningFee(Member player, Terms current, DateTime arrival)
        {
            // Match the active term against its signing-day receipt. The latest offer may instead be a
            // pending extension. Neither today's rating nor the current nickname identifies this payment.
            if (contractMarket == null || financeLedger == null) return null;
            var renewals = contractMarket.Capture().Where(row => row.operation == LegacyOpeningContractMarket.Operation.Renew);
            var signed = renewals.LastOrDefault(row => row.memberId == player.Id && row.dayTicks >= arrival.Ticks &&
                row.dayTicks <= current.StartDate.Ticks);
            if (signed.operation != LegacyOpeningContractMarket.Operation.Renew) return null;
            if (signed.signingFee == 0 && player.Draft.TemplateId is 1999999 or 2999999) return 0;
            if (!signed.hasReceiptName || renewals.Count(row => row.dayTicks == signed.dayTicks &&
                    row.receiptName == signed.receiptName) != 1) return null;
            var date = new DateTime(signed.dayTicks);
            var period = financeLedger.SeasonStarts(date).Last();
            var receipts = financeLedger.Report(period, date).Entries.Where(entry => !entry.Imported &&
                entry.dateTicks == signed.dayTicks && entry.kind == LegacyOpeningFinanceLedger.Kind.Transfer &&
                entry.title == "续约 · " + signed.receiptName && entry.amount < 0).ToArray();
            return receipts.Length == 1 ? -receipts[0].amount : null;
        }

        internal (EmotionState Mood, bool Discontent, bool Angry) GetPlayerCardEmotion(int memberId) =>
            teamRelations?.GetPlayerCardEmotion(memberId) ?? (EmotionState.Calm, false, false);
    }

    internal sealed partial class LegacyOpeningTeamRelations
    {
        internal (EmotionState Mood, bool Discontent, bool Angry) GetPlayerCardEmotion(int memberId) =>
            (GetEmotion(memberId), HasUnsettledConcern(memberId),
                (players.TryGetValue(memberId, out var player) && player.angry) ||
                (salaryConcerns.TryGetValue(memberId, out var salary) && salary.Active && salary.angry));
    }
}
