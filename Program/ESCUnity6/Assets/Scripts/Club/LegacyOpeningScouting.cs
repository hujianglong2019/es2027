using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XLua;
using Candidate = ESportsClub.Club.LegacyOpeningRecruitment.Candidate;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningScouting
    {
        internal const int Capacity = 3;

        internal sealed partial class Rules
        {
            internal readonly int Days;
            internal readonly (float Min, float Max) InitialCurrent, InitialPotential;

            internal Rules(LuaTable common, LuaTable members, LuaTable leagues, LegacyOpeningConfig.Game game)
            {
                using var investigate = LegacyOpeningConfig.Table(common, "investigateCostTime", "CfgCommon");
                Days = LegacyOpeningConfig.Integer(investigate, "value", "CfgCommon.investigateCostTime");
                using var seeking = LegacyOpeningConfig.Table(common, "seekCostTime", "CfgCommon");
                SeekDays = LegacyOpeningConfig.Integer(seeking, "value", "CfgCommon.seekCostTime");
                LoadSeekPools(members, leagues, game);
                InitialCurrent = ReadRange(common, "AIPlayerCurrentUnderstanting");
                InitialPotential = ReadRange(common, "AIPlayerPotentialUnderstanting");
                if (Days <= 0 || SeekDays <= 0)
                    throw new InvalidDataException("The original investigation duration must be positive.");
            }

            private static (float Min, float Max) ReadRange(LuaTable common, string key)
            {
                using var row = LegacyOpeningConfig.Table(common, key, "CfgCommon");
                using var values = LegacyOpeningConfig.Table(row, "value", key);
                float min = values.Get<float>(1), max = values.Get<float>(2);
                if (values.Length != 2 || !(min >= 0 && min <= max && max <= 1))
                    throw new InvalidDataException("Invalid investigation knowledge range: " + key);
                return (min, max);
            }
        }

        [Serializable]
        internal struct Assignment
        {
            public int memberId, startedDay, observerId;
            public bool freeAgent;

            internal Assignment(int memberId, int startedDay, int observerId) =>
                (this.memberId, this.startedDay, this.observerId, freeAgent) = (memberId, startedDay, observerId, false);
        }

        internal readonly struct Report
        {
            internal readonly float Current, Potential;
            internal readonly int Remaining, Completed;

            internal Report(float current, float potential, int remaining, int completed) =>
                (Current, Potential, Remaining, Completed) = (current, potential, remaining, completed);

            internal bool FullKnowledge => Current >= 1f && Potential >= 1f;
            // EMTeamMember.Knowledge and UITeamMemberInvestigate.BtnView use the unrounded mean.
            internal float Knowledge => (Current + Potential) * .5f;
            internal bool CanViewEndurance => Knowledge >= .3f;
            internal bool CanViewTraits => Knowledge >= .5f;
            internal bool CanViewRelations => Knowledge >= .5f;
        }

        private readonly LegacyOpeningLeague league;
        private readonly Rules rules;
        private readonly int seed;
        private readonly List<Assignment> assignments = new();
        private readonly HashSet<int> targets;
        private readonly Dictionary<int, Candidate> prospects = new();

        internal Candidate Prospect(int id) => prospects.GetValueOrDefault(id);

        internal Report ProspectReport(Candidate candidate, DateTime date) =>
            CalculateReport(league.RecruitedMemberId(candidate.Sequence), date, candidate);

        internal int? Investigator(Candidate candidate, DateTime date) =>
            ActiveInvestigator(league.RecruitedMemberId(candidate.Sequence), date, true);

        internal int? ActiveInvestigator(int id, DateTime date, bool freeAgent = false)
        {
            int day = Day(date);
            foreach (var item in assignments)
                if (item.freeAgent == freeAgent && item.memberId == id && IsActive(item, day))
                    return StaffId(item.observerId);
            return null;
        }

        internal bool IsRival(int id) => targets.Contains(id) ||
            assignments.Any(item => !item.freeAgent && item.memberId == id);

        // Preserve opening order. From summer onward, derive the list from the active registration.
        // Old reports remain attached to player IDs across division changes.
        internal IEnumerable<LegacyOpeningLeague.LeagueTeam> OpponentsOn(DateTime date) =>
            date.Date < league.NextSeasonStartDate
                ? league.Teams.Where(team => team.Id != league.PlayerTeam.Id).Select(team => league.GetAiRosterOn(team, date))
                : league.RegisteredRivals(league.GetEnrolledLeagueId(date), date);

        private bool CanScoutRival(int id, DateTime date) => IsRival(id) ||
            date.Date >= league.NextSeasonStartDate && OpponentsOn(date).Any(team => team.Members.Any(member => member.Id == id));

        internal LegacyOpeningLeague.LeagueMember TaskRival(int id, DateTime date) =>
            IsRival(id) ? league.FindScoutingRival(id, date) : null;

        // An accepted AI bid changes ownership on delivery, before that day's dispatches.
        // A new assignment is about the current club, not a move from an earlier report.
        internal LegacyOpeningLeague.SavedAiReserveDeal MoveSinceAssignment(LegacyOpeningLeague.LeagueMember member,
            DateTime date)
        {
            int today = Day(date);
            int start = -1;
            foreach (var task in assignments)
                if (!task.freeAgent && task.memberId == member.Id && task.startedDay <= today)
                    start = Math.Max(start, task.startedDay);
            return start < 0 ? null : league.LatestAiMove(member.Id, member.TeamId, league.OpeningDate.AddDays(start), date);
        }

        // UITransferMarket allows investigations even when a transfer is unavailable.
        // Resolve visiting players from the same registered rosters on dispatch and replay.
        internal bool InvestigateRival(int id, DateTime date, int observerId)
        {
            if (CanScoutRival(id, date))
                return TryAssignTo(id, date, observerId);
            if (prospects.ContainsKey(id) || !HasInvestigationSlot(GetSpectatorReport(id, date), date, observerId))
                return false;
            if (!league.DirectTransferSellers(date).Any(entry => entry.Team.Members.Any(player => player.Id == id)))
                return false;
            assignments.Add(new Assignment(id, Day(date), observerId));
            return true;
        }

        internal bool Investigate(Candidate candidate, DateTime date, int observerId)
        {
            if (candidate == null || !candidate.ScoutKnowledge.HasValue || !SeekCandidates(date).Contains(candidate) ||
                league.Recruitment.WasSigned(candidate))
                return false;
            return AssignProspect(candidate, date, observerId);
        }

        private bool AssignProspect(Candidate candidate, DateTime date, int observerId)
        {
            int id = league.RecruitedMemberId(candidate.Sequence);
            var report = ProspectReport(candidate, date);
            if (!candidate.AvailableOn(date) || IsRival(id) || report.FullKnowledge || report.Remaining > 0 ||
                league.ObserverOn(observerId, date) == null || ActiveCountFor(date, observerId) >= Capacity)
                return false;
            prospects[id] = candidate;
            assignments.Add(new Assignment(id, Day(date), observerId) { freeAgent = true });
            return true;
        }

        internal void ForgetProspect(int id)
        {
            if (prospects.Remove(id))
                assignments.RemoveAll(item => item.freeAgent && item.memberId == id);
        }

        // The opening analyst is addressed both by the legacy zero alias and the staff card ID.
        private int StaffId(int id) => id == 0 ? league.Observer?.Staff.Id ?? 0 : id;

        internal int Duration => rules.Days;

        internal LegacyOpeningScouting(LegacyOpeningLeague league, Rules rules, int seed)
        {
            this.league = league;
            this.rules = rules;
            this.seed = seed;
            targets = league.Teams.Where(team => team != league.PlayerTeam)
                .SelectMany(team => team.Members).Select(member => member.Id).ToHashSet();
        }

        internal int ActiveCount(DateTime date) => ActiveCountFor(date, league.DefaultObserverId(date));

        internal int ActiveCountFor(DateTime date, int observerId)
        {
            int day = Day(date);
            return assignments.Count(item => StaffId(item.observerId) == StaffId(observerId) && IsActive(item, day));
        }

        private bool IsActive(Assignment item, int day) =>
            item.startedDay <= day && day - item.startedDay < rules.Days && AssignedObserverOn(item, day) != null;

        private LegacyOpeningStaff.Appointment? AssignedObserverOn(Assignment item, int day, bool reportWasDue = false)
        {
            var appointment = league.ObserverOn(item.observerId, league.OpeningDate.AddDays(item.startedDay));
            if (appointment is { } original && !league.StaffRecruitment.StaysEmployed(original.Staff.Id,
                league.OpeningDate.AddDays(item.startedDay), league.OpeningDate.AddDays(day),
                beforeDismissal: reportWasDue, beforeRetirement: reportWasDue))
                return null;
            return appointment;
        }

        internal Report GetSpectatorReport(int memberId, DateTime date) => CalculateReport(memberId, date);

        internal Report GetReport(int memberId, DateTime date)
        {
            if (!CanScoutRival(memberId, date))
                throw new ArgumentException("The member is not in a rival club.", nameof(memberId));
            return CalculateReport(memberId, date);
        }

        private Report CalculateReport(int memberId, DateTime date, Candidate candidate = null)
        {
            int day = Day(date);
            int remaining = 0, completed = 0;
            float currentGain = candidate?.ScoutKnowledge?.Current ?? 0f;
            float potentialGain = candidate?.ScoutKnowledge?.Potential ?? 0f;
            foreach (var item in assignments)
            {
                if (item.memberId != memberId || item.startedDay > day)
                    continue;
                int elapsed = day - item.startedDay;
                if (elapsed < rules.Days)
                {
                    if (IsActive(item, day))
                        remaining = rules.Days - elapsed;
                }
                else if (AssignedObserverOn(item, item.startedDay + rules.Days, reportWasDue: true) is { } analyst)
                {
                    currentGain += analyst.Staff.Abilities[0] / 100f;
                    potentialGain += analyst.Staff.Abilities[1] / 100f;
                    completed++;
                }
            }

            // EMTransferManager fully reveals special offers. Only rival clubs roll initial knowledge.
            if (candidate != null)
                return candidate.ScoutKnowledge.HasValue
                    ? new Report(Math.Min(1f, currentGain), Math.Min(1f, potentialGain), remaining, completed)
                    : new Report(1f, 1f, 0, 0);

            // Keep the original base ranges without consuming the opening roster RNG when opening this view.
            var random = new Random(unchecked(seed * 397 ^ memberId));
            float Roll((float Min, float Max) range) =>
                range.Min == range.Max ? range.Min : range.Min + (float)random.NextDouble() * (range.Max - range.Min);
            float current = Math.Min(1f, Roll(rules.InitialCurrent) + currentGain);
            float potential = Math.Min(1f, Roll(rules.InitialPotential) + potentialGain);
            return new Report(current, potential, remaining, completed);
        }

        internal bool CanAssign(int memberId, DateTime date) => CanAssignTo(memberId, date, league.DefaultObserverId(date));

        internal bool CanAssignTo(int memberId, DateTime date, int observerId) =>
            HasInvestigationSlot(GetReport(memberId, date), date, observerId);

        private bool HasInvestigationSlot(Report report, DateTime date, int observerId) =>
            league.ObserverOn(observerId, date) != null && report.Remaining == 0 && !report.FullKnowledge &&
                ActiveCountFor(date, observerId) < Capacity;

        internal bool TryAssign(int memberId, DateTime date) => TryAssignTo(memberId, date, league.DefaultObserverId(date));

        internal bool TryAssignTo(int memberId, DateTime date, int observerId)
        {
            if (!CanAssignTo(memberId, date, observerId))
                return false;
            assignments.Add(new Assignment(memberId, Day(date), observerId));
            return true;
        }

        internal bool Cancel(int memberId, DateTime date)
        {
            int day = Day(date);
            int index = assignments.FindIndex(item => item.memberId == memberId &&
                IsActive(item, day));
            if (index < 0)
                return false;
            assignments.RemoveAt(index);
            if (!assignments.Any(item => item.memberId == memberId))
                prospects.Remove(memberId);
            return true;
        }

        internal void OnTransferred(int? departure, int? arrival)
        {
            if (departure is int departed)
            {
                assignments.RemoveAll(item => item.memberId == departed);
                targets.Remove(departed);
            }
            if (arrival is int joined)
                targets.Add(joined);
        }

        internal void OnObserverDismissed(int observerId, DateTime date)
        {
            int day = Day(date);
            StopSeek(observerId, date);
            bool primary = observerId == league.Observer?.Staff.Id;
            assignments.RemoveAll(item => (item.observerId == observerId || (primary && item.observerId == 0)) &&
                item.startedDay <= day && day - item.startedDay < rules.Days);
            foreach (int id in prospects.Keys.ToArray())
                if (!assignments.Any(item => item.memberId == id))
                    prospects.Remove(id);
        }

        internal Assignment[] Capture() => assignments.ToArray();

        internal IEnumerable<(int MemberId, int Remaining)> RecentTasks(DateTime date) => TasksFor(date, league.DefaultObserverId(date));

        internal IEnumerable<(int MemberId, int Remaining)> TasksFor(DateTime date, int observerId) =>
            InvestigationsFor(date, observerId).Take(Capacity).Select(item => (item.MemberId, item.Remaining));

        // The assignment limit applies to active slots, not to the report archive.
        internal IEnumerable<(int MemberId, int Remaining, DateTime Due)> InvestigationsFor(DateTime date, int observerId)
        {
            int today = Day(date);
            return assignments.Where(item => item.startedDay <= today && StaffId(item.observerId) == StaffId(observerId) &&
                AssignedObserverOn(item, Math.Min(today, item.startedDay + rules.Days),
                    reportWasDue: today >= item.startedDay + rules.Days) != null)
                .GroupBy(item => item.memberId)
                .Select(group => (MemberId: group.Key, Due: group.Max(item => item.startedDay) + rules.Days))
                .OrderByDescending(item => item.Due > today)
                .ThenByDescending(item => item.Due)
                .Select(item => (item.MemberId, Math.Max(0, item.Due - today), league.OpeningDate.AddDays(item.Due)));
        }

        internal void Restore(Assignment[] saved, DateTime date)
        {
            if (saved == null)
                return;
            int today = Day(date);
            var market = saved.Any(item => item.freeAgent) ? SeekCandidates(date)
                .Where(candidate => !league.Recruitment.WasSigned(candidate))
                .ToDictionary(candidate => league.RecruitedMemberId(candidate.Sequence)) : null;
            foreach (var item in saved.OrderBy(item => item.startedDay))
            {
                if (item.startedDay < 0 || item.startedDay > today)
                    throw new InvalidDataException("Invalid saved investigation date.");
                var start = league.OpeningDate.AddDays(item.startedDay);
                if (item.freeAgent
                    ? !market.TryGetValue(item.memberId, out var candidate) ||
                      !AssignProspect(candidate, start, item.observerId)
                    : !InvestigateRival(item.memberId, start, item.observerId) || TaskRival(item.memberId, date) == null)
                    throw new InvalidDataException("Invalid saved investigation assignment.");
            }
        }

        private int Day(DateTime date)
        {
            int day = (date.Date - league.OpeningDate.Date).Days;
            if (day < 0)
                throw new ArgumentOutOfRangeException(nameof(date));
            return day;
        }
    }
}
