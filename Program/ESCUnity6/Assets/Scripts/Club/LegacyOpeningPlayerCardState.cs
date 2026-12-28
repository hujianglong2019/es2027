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
