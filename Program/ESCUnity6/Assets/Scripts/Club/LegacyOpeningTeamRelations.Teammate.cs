using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTeamRelations
    {
        [Serializable]
        internal sealed class TeammateConcern
        {
            public int claimId, cupLevel, promise;
            public long startedTicks, answeredTicks, resolvedTicks;
            public bool pending;
            internal TeammateConcern Copy() => (TeammateConcern)MemberwiseClone();
        }

        private IEnumerable<AppearanceDialogue> TeammateDialogues => league.AllPlayerMembers.Where(member =>
            players.TryGetValue(member.Id, out var state) && state.concern == Concern.Teammate &&
                !state.angry && state.teammate.pending).Select(member =>
            {
                var claim = players[member.Id].teammate;
                return new AppearanceDialogue(member, new DateTime(claim.startedTicks), Concern.Teammate,
                    claimId: claim.claimId, cupLevel: claim.cupLevel);
            });

        internal bool TryAnswerTeammate(AppearanceDialogue dialogue, int option)
        {
            if (option is < 0 or > 2 || !CurrentLineupReply(dialogue, Concern.Teammate))
                return false;
            var player = players[dialogue.Member.Id];
            var concern = player.teammate;
            concern.pending = false;
            if (option != 2)
            {
                concern.promise = option + 1;
                concern.answeredTicks = through.Ticks;
                player.waitingUntilTicks = through.AddDays(ConcernDuration).Ticks;
            }
            return true;
        }

        internal int SquadSearchClaim(Member member, DateTime day)
        {
            // A later sale can leave several requirements unmet. Address the one
            // the manager actually promised first, without replacing the ongoing event.
            var market = league.ContractMarket;
            if (players.TryGetValue(member.Id, out var state) && state.concern == Concern.Teammate &&
                state.teammate is { promise: 1 } request && !market.SatisfiesTeammateClaim(member, request.claimId, day))
                return request.claimId;
            return market.MissingTeammateClaim(member, day);
        }

        private void UpdateTeammateConcerns(IReadOnlyDictionary<int, Member> owned)
        {
            foreach (var member in owned.Values)
            {
                players.TryGetValue(member.Id, out var state);
                if (state is { concern: Concern.Teammate, angry: false })
                {
                    var concern = state.teammate;
                    bool fulfilled = concern.promise switch
                    {
                        1 => league.ContractMarket.SatisfiesTeammateClaim(member, concern.claimId, through),
                        2 => league.WonCupForTeammate(new DateTime(concern.answeredTicks), through, concern.cupLevel),
                        _ => false
                    };
                    if (fulfilled)
                        ClearConcern(member.Id, state);
                    continue;
                }
                if (state is { concern: not Concern.None } ||
                    state?.teammate is { resolvedTicks: > 0 } resolved &&
                        through <= new DateTime(resolved.resolvedTicks).AddDays(99999) ||
                    salaryConcerns.TryGetValue(member.Id, out var salary) && salary.angry)
                    continue;

                int missing = league.ContractMarket.MissingTeammateClaim(member, through);
                if (missing == 0)
                    continue;
                var player = Player(member.Id);
                player.concern = Concern.Teammate;
                player.discontentUntilTicks = through.AddDays(ConcernDuration).Ticks;
                player.teammate = new TeammateConcern
                {
                    claimId = missing, cupLevel = Math.Clamp((int)(member.Draft.Abilities.Average() / 20f), 1, 4),
                    startedTicks = through.Ticks, pending = true
                };
            }
        }

        private void RestoreTeammateConcern(PlayerEntry entry, PlayerState player)
        {
            var concern = entry.teammate;
            // Unity's inline JSON serializer may put a default object in an empty reference field.
            if (concern == null || concern is { claimId: 0, cupLevel: 0, promise: 0, startedTicks: 0,
                answeredTicks: 0, resolvedTicks: 0, pending: false })
            {
                if (entry.concern == Concern.Teammate)
                    throw new InvalidDataException("Missing teammate claim in checkpoint.");
                return;
            }
            bool active = entry.concern == Concern.Teammate;
            if (active != (concern.resolvedTicks == 0) || concern.pending && (!active || entry.angry) ||
                concern.cupLevel is < 1 or > 4 || concern.promise is < 0 or > 2 ||
                (concern.promise == 0) != (concern.answeredTicks == 0) || concern.pending && concern.answeredTicks != 0 ||
                !league.ContractMarket.HasTeammateClaim(FindMember(entry.memberId), concern.claimId))
                throw new InvalidDataException("Invalid teammate claim.");
            var starts = SavedDay(concern.startedTicks, through);
            if (concern.answeredTicks != 0 && SavedDay(concern.answeredTicks, through) < starts ||
                concern.resolvedTicks != 0 && SavedDay(concern.resolvedTicks, through) < starts)
                throw new InvalidDataException("Invalid teammate claim dates.");
            player.teammate = concern;
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        internal bool WonCupForTeammate(DateTime since, DateTime through, int level) =>
            HasCupPlacement(since, through, level, 0, 1, allowHigherTier: true);

        // A contract can specify a single cup or an exact tier. A promise to a teammate also accepts
        // stronger competition. In both cases the match date, not the prize claim, determines eligibility.
        internal bool HasCupPlacement(DateTime since, DateTime through, int tier, int cupId, int top,
            bool allowHigherTier = false)
        {
            if (since.Date > through.Date || top < 1 || cupId == 0 && tier is < 1 or > 4)
                return false;
            bool Qualifies(int id, DateTime date, int? rank)
            {
                if (date.Date < since.Date || date.Date > through.Date || rank is not > 0 || rank > top)
                    return false;
                if (cupId != 0)
                    return id == cupId;
                if (!config.CupRewards.TryFind(id, rank.Value, out var cup))
                    return false;
                int level = cup.Type switch { "MINI" => 1, "AREA" => 2, "IC" => 3, "WORLD" => 4, _ => 0 };
                return allowHigherTier ? level >= tier : level == tier;
            }
            return openingCups.Values.Any(cup => cup.Entered && cup.LastDay >= since.Date &&
                cup.LastDay <= through.Date && Qualifies(cup.Id, cup.LastDay, cup.FinalRank())) ||
                GetWorldCupAwardsDue(through.Date.AddDays(1)).Any(award =>
                    Qualifies(award.CupId, award.Delivery.AddDays(-1), award.Rank));
        }
    }
}
