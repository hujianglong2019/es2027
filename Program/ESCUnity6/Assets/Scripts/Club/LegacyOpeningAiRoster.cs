using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        private sealed class AiRosterTimeline
        {
            internal readonly LeagueTeam Initial;
            internal readonly List<(DateTime Day, LeagueTeam Roster)> Changes = new();

            internal AiRosterTimeline(LeagueTeam initial) => Initial = initial;
        }

        private readonly Dictionary<int, AiRosterTimeline> aiRosterTimelines = new();

        private IEnumerable<LeagueTeam> LoadedRivals()
        {
            var clubs = slots.AsEnumerable();
            if (promotionLeague != null)
                clubs = clubs.Concat(promotionLeague.Teams);
            if (topLeague != null)
                clubs = clubs.Concat(topLeague.Teams);
            return clubs.Concat(worldAiDivisions.Values.SelectMany(division => division.Teams))
                .Where(team => team.Id != PlayerTeam.Id);
        }

        // Listings load their divisions before assignment or replay. Follow the player, not
        // the original seller, when an AI club wins the auction while a report is pending.
        internal LeagueMember FindScoutingRival(int memberId, DateTime day) =>
            LoadedRivals().SelectMany(team => GetAiRosterOn(team, day).Members)
                .FirstOrDefault(player => player.Id == memberId);

        internal LeagueTeam GetAiRosterOn(LeagueTeam team, DateTime day)
        {
            if (!aiRosterTimelines.TryGetValue(team.Id, out var timeline))
                return team;
            for (int index = timeline.Changes.Count - 1; index >= 0; index--)
                if (timeline.Changes[index].Day <= day.Date)
                    return timeline.Changes[index].Roster;
            return timeline.Initial;
        }

        private void RecordAiRosterChange(int teamId, DateTime day, int? departure, LeagueMember arrival,
            bool notifyScouting = true, bool selectStarters = false, bool replaceStarter = false)
        {
            var clubs = GetTransferRoster(teamId).Teams;
            int clubIndex = Array.FindIndex(clubs, team => team.Id == teamId);
            var before = clubs[clubIndex];
            if (replaceStarter && (arrival == null || selectStarters ||
                !before.Members.Take(LegacyOpeningMobaTactics.StarterCount).Any(member => member.Id == departure)))
                throw new InvalidOperationException("A direct starter transfer requires an immediate replacement.");
            if ((!replaceStarter && departure.HasValue && !before.Members.Skip(LegacyOpeningMobaTactics.StarterCount).Any(member => member.Id == departure)) ||
                (arrival != null && before.Members.Any(member => member.Id == arrival.Id)) ||
                (arrival == null && (!departure.HasValue || before.Members.Count <= LegacyOpeningMobaTactics.StarterCount)))
                throw new InvalidOperationException("An AI roster change must replace a registered reserve.");

            if (!aiRosterTimelines.TryGetValue(teamId, out var timeline))
                aiRosterTimelines.Add(teamId, timeline = new AiRosterTimeline(before));
            if (timeline.Changes.Count > 0 && day.Date < timeline.Changes[^1].Day)
                throw new InvalidOperationException("AI roster events must be applied in date order.");

            var members = replaceStarter
                ? before.Members.Select(member => member.Id == departure ? arrival : member).ToList()
                : before.Members.Where(member => member.Id != departure).ToList();
            if (!replaceStarter && arrival != null)
                members.Add(arrival);
            var dismissed = new List<LeagueMember>();
            if (selectStarters)
            {
                SelectAiPublicRecruitmentStarters(members, day);
                for (int index = members.Count - 1; index >= LegacyOpeningMobaTactics.StarterCount &&
                    members.Count > LegacyOpeningRecruitment.RosterLimit; index--)
                {
                    if (IsAiPendingRetirement(members[index].Id, day))
                        continue;
                    dismissed.Add(members[index]);
                    members.RemoveAt(index);
                }
            }
            var updated = before.WithMembers(members.ToArray());
            timeline.Changes.Add((day.Date, updated));
            clubs[clubIndex] = updated;
            if (notifyScouting)
            {
                Scouting.OnTransferred(departure, arrival?.Id);
                foreach (var reserve in dismissed)
                    Scouting.OnTransferred(reserve.Id, null);
            }
            if (dismissed.Count != 0)
                ReleaseAiReserves(teamId, day.Date, dismissed);
        }
    }
}
