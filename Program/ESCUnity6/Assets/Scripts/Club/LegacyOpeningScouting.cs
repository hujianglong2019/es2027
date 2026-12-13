using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XLua;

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

            internal Assignment(int memberId, int startedDay, int observerId) =>
                (this.memberId, this.startedDay, this.observerId) = (memberId, startedDay, observerId);
        }

        internal readonly struct Report
        {
            internal readonly float Current, Potential;
            internal readonly int Remaining, Completed;

            internal Report(float current, float potential, int remaining, int completed) =>
                (Current, Potential, Remaining, Completed) = (current, potential, remaining, completed);

            internal bool FullKnowledge => Current >= 1f && Potential >= 1f;
        }

        private readonly LegacyOpeningLeague league;
        private readonly Rules rules;
        private readonly int seed;
        private readonly List<Assignment> assignments = new();
        private readonly HashSet<int> targets;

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
            return assignments.Count(item => item.observerId == observerId && IsActive(item, day));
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
            if (!targets.Contains(memberId))
                throw new ArgumentException("The member is not in a rival club.", nameof(memberId));
            return CalculateReport(memberId, date);
        }

        private Report CalculateReport(int memberId, DateTime date)
        {
            int day = Day(date);
            int remaining = 0, completed = 0;
            float currentGain = 0f, potentialGain = 0f;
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

            // Keep the original base ranges without consuming the opening roster RNG when opening this view.
            var random = new Random(unchecked(seed * 397 ^ memberId));
            float Roll((float Min, float Max) range) =>
                range.Min == range.Max ? range.Min : range.Min + (float)random.NextDouble() * (range.Max - range.Min);
            float current = Math.Min(1f, Roll(rules.InitialCurrent) + currentGain);
            float potential = Math.Min(1f, Roll(rules.InitialPotential) + potentialGain);
            return new Report(current, potential, remaining, completed);
        }

        internal bool CanAssign(int memberId, DateTime date) => CanAssignTo(memberId, date, league.DefaultObserverId(date));

        internal bool CanAssignTo(int memberId, DateTime date, int observerId)
        {
            var report = GetReport(memberId, date);
            return league.ObserverOn(observerId, date) != null && report.Remaining == 0 && !report.FullKnowledge &&
                ActiveCountFor(date, observerId) < Capacity;
        }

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
        }

        internal Assignment[] Capture() => assignments.ToArray();

        internal IEnumerable<(int MemberId, int Remaining)> RecentTasks(DateTime date) => TasksFor(date, league.DefaultObserverId(date));

        internal IEnumerable<(int MemberId, int Remaining)> TasksFor(DateTime date, int observerId)
        {
            int today = Day(date);
            return assignments.Where(item => item.startedDay <= today && item.observerId == observerId &&
                AssignedObserverOn(item, Math.Min(today, item.startedDay + rules.Days),
                    reportWasDue: today >= item.startedDay + rules.Days) != null)
                .GroupBy(item => item.memberId)
                .Select(group => (MemberId: group.Key, Due: group.Max(item => item.startedDay) + rules.Days))
                .OrderByDescending(item => item.Due > today)
                .ThenByDescending(item => item.Due)
                .Take(Capacity)
                .Select(item => (item.MemberId, Math.Max(0, item.Due - today)));
        }

        internal void Restore(Assignment[] saved, DateTime date)
        {
            if (saved == null)
                return;
            int today = Day(date);
            foreach (var item in saved.OrderBy(item => item.startedDay))
            {
                if (item.startedDay < 0 || item.startedDay > today || !targets.Contains(item.memberId) ||
                    !TryAssignTo(item.memberId, league.OpeningDate.AddDays(item.startedDay), item.observerId))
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
