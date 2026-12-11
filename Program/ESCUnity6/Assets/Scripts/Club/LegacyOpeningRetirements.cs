using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XLua;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningRetirementRules
    {
        private readonly (int Age, double Probability)[] ages;
        private readonly (double Ratio, double Penalty)[] salaries;

        internal LegacyOpeningRetirementRules(LuaTable scope)
        {
            const string context = "CfgTeamMember.lua";
            using var byAge = LegacyOpeningConfig.Table(scope, "CfgRetireEffectAge", context);
            using var bySalary = LegacyOpeningConfig.Table(scope, "CfgRetireEffectSalary", context);
            ages = new (int, double)[byAge.Length];
            salaries = new (double, double)[bySalary.Length];
            for (int index = 0; index < ages.Length; index++)
            {
                using var row = LegacyOpeningConfig.Table(byAge, index + 1, "CfgRetireEffectAge");
                ages[index] = (LegacyOpeningConfig.Integer(row, "age", context),
                    LegacyOpeningConfig.Number(row, "probability", context));
            }
            for (int index = 0; index < salaries.Length; index++)
            {
                using var row = LegacyOpeningConfig.Table(bySalary, index + 1, "CfgRetireEffectSalary");
                salaries[index] = (LegacyOpeningConfig.Number(row, "rate", context),
                    LegacyOpeningConfig.Number(row, "probability", context));
            }
        }

        internal bool WantsToRetire(int age, long expectedSalary, long salary, float sample)
        {
            // The original takes the first matching row in Lua order, including the ascending age rows.
            float probability = (float)Array.Find(ages, row => age >= row.Age).Probability;
            double ratio = (double)expectedSalary / salary;
            foreach (var row in salaries)
            {
                if (ratio > row.Ratio)
                    continue;
                ratio = row.Penalty;
                break;
            }
            return probability - ratio > sample;
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        [Serializable]
        internal struct SavedRetirement
        {
            public int memberId, age, endurance;
            public long dayTicks;
            public bool read;
            public float experience;
            public float[] abilities;
        }

        [Serializable]
        internal struct SavedRetirementReport
        {
            public long dayTicks;
            public bool read;
            public int[] memberIds;
        }

        internal sealed class RetirementNotice
        {
            internal readonly LeagueMember Member;
            internal readonly DateTime Day;
            internal readonly int Age;
            internal bool Read;

            internal RetirementNotice(LeagueMember member, DateTime day, int age, bool read) =>
                (Member, Day, Age, Read) = (member, day, age, read);
        }

        internal sealed class RetirementReport
        {
            internal readonly DateTime Day;
            internal readonly IReadOnlyList<RetirementNotice> Members;
            internal bool Read;

            internal RetirementReport(DateTime day, RetirementNotice[] members, bool read) =>
                (Day, Members, Read) = (day, Array.AsReadOnly(members), read);
        }

        private readonly List<RetirementNotice> retiredPlayers = new();
        private readonly List<RetirementReport> retirementReports = new();
        private SavedRetirement[] retirementReplay = Array.Empty<SavedRetirement>();
        private DateTime retirementsThrough;

        internal IReadOnlyList<RetirementNotice> RetiredPlayers => retiredPlayers;
        internal IReadOnlyList<RetirementReport> RetirementReports => retirementReports;
        internal bool HasPendingRetirementMail => retiredPlayers.Any(item => !item.Read);
        internal long RetiredMarketValue(LeagueMember member) => config.Contracts.PlayerValue(member.Draft);
        internal int RetirementUnread => retiredPlayers.Count(item => !item.Read) + retirementReports.Count(item => !item.Read);

        private bool IsRetirementWindow(DateTime day, int delay)
        {
            DateTime close = day.AddDays(-delay);
            if (close < OpeningDate)
                return false;
            var schedule = GetActiveRegularFixtures(close);
            return schedule.Count != 0 && close > schedule[^1].Date.Date &&
                GetLeagueMailPostseason(close, schedule[0].SeasonId % 1000).End == close;
        }

        internal void AdvanceRetirements(DateTime day)
        {
            day = day.Date;
            if (GameType != LegacyOpeningConfig.Game.MOBA || Stage != OpeningStage.Confirmed || day <= retirementsThrough)
                return;
            retirementsThrough = day;
            SettleAiRetirements(day);
            if (IsRetirementWindow(day, 3))
            {
                // Removing a member shifts the original list. The original loop then increments its index.
                for (int index = 0; index < AllPlayerMembers.Count(); index++)
                {
                    var member = AllPlayerMembers.ElementAt(index);
                    var draft = member.Draft;
                    float ability = draft.GetOverallAbility();
                    if (!AllPlayerMembers.Any(other => other.Id != member.Id &&
                        other.Draft.Positions[0] == draft.Positions[0] && other.Draft.GetOverallAbility() >= ability))
                        continue;
                    int age = day.Year - draft.PlayerIdentity.BirthDate.Year;
                    long expected = config.Contracts.PlayerValue(draft) / 84 + 400;
                    if (!config.RetirementRules.WantsToRetire(age, expected, SalaryOn(member, day),
                        RetirementSample(day, member.Id)))
                        continue;
                    if (!RemoveRetiringPlayer(member))
                        continue;
                    retiredPlayers.Add(new RetirementNotice(member, day, age, read: false));
                }
            }

            if (RetirementHistory.Any() && Settings.IsEmailEnabled(Email.LeagueSeasonRetirement) && IsRetirementWindow(day, 5))
            {
                var members = CollectRetirementReportMembers(day);
                if (members.Length != 0)
                    retirementReports.Add(new RetirementReport(day, members, read: false));
            }
        }

        private RetirementNotice[] CollectRetirementReportMembers(DateTime delivery)
        {
            // SimTeamMember consumes the original retirement queue after competition mail has been sent.
            var queue = new Queue<RetirementNotice>();
            DateTime previous = OpeningDate;
            foreach (var group in RetirementHistory.Where(item => item.Day <= delivery).OrderBy(item => item.Day).GroupBy(item => item.Day))
            {
                DrainThrough(group.Key);
                foreach (var notice in group)
                    queue.Enqueue(notice);
            }
            DrainThrough(delivery);
            return queue.ToArray();

            void DrainThrough(DateTime next)
            {
                while (previous < next && queue.Count != 0)
                {
                    int count = queue.Count / 365 + 1;
                    for (int index = 0; index < count; index++)
                        queue.Dequeue();
                    previous = previous.AddDays(1);
                }
                previous = next;
            }
        }

        private float RetirementSample(DateTime day, int memberId)
        {
            // Use a separate reproducible stream so advancing the calendar preserves match and market draws.
            int seed = unchecked(gameSeed * 397 ^ unitySeed * 16777619 ^ memberId * 486187739 ^ (int)(day.Ticks / TimeSpan.TicksPerDay));
            var state = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(seed);
                return UnityEngine.Random.Range(0f, 1f);
            }
            finally
            {
                UnityEngine.Random.state = state;
            }
        }

        private bool RemoveRetiringPlayer(LeagueMember member)
        {
            var starters = PlayerTeam.Members.ToArray();
            int slot = Array.IndexOf(starters, member);
            if (slot >= 0)
            {
                // The first reserve becomes the fifth registered starter, as in the original roster list.
                if (Reserves.Count == 0 || RunningMobaDraft != null)
                    return false;
                var replacement = Reserves[0];
                if (!TryStartReserve(replacement, slot))
                    return false;
                for (int index = slot; index < starters.Length - 1; index++)
                    ExchangeMobaStarters(index, index + 1);
            }

            Recruitment.RemoveReserve(member.Id);
            training?.RemoveRetiredPlayer(member.Id);
            return true;
        }

        internal SavedRetirement[] CaptureRetiredPlayers() => retiredPlayers.Select(item => new SavedRetirement
        {
            memberId = item.Member.Id, dayTicks = item.Day.Ticks, age = item.Age, read = item.Read,
            endurance = item.Member.Draft.Endurance, experience = item.Member.Experience,
            abilities = item.Member.Draft.Abilities.ToArray()
        }).ToArray();

        internal SavedRetirementReport[] CaptureRetirementReports() => retirementReports.Select(item => new SavedRetirementReport
        {
            dayTicks = item.Day.Ticks, read = item.Read, memberIds = item.Members.Select(member => member.Member.Id).ToArray()
        }).ToArray();

        internal void BeginRetirementReplay(SavedRetirement[] saved, DateTime checkpoint)
        {
            if (saved == null)
                return;
            var ids = new HashSet<int>();
            long previous = OpeningDate.Ticks;
            foreach (var item in saved)
            {
                if (item.memberId <= 0 || !ids.Add(item.memberId) || item.dayTicks < previous ||
                    item.dayTicks > checkpoint.Date.Ticks || item.dayTicks % TimeSpan.TicksPerDay != 0 ||
                    !IsRetirementWindow(new DateTime(item.dayTicks), 3))
                    throw new InvalidDataException("Invalid season retirement journal.");
                previous = item.dayTicks;
            }
            retirementReplay = saved;
        }

        internal int ReplayedRetirementCapacity(DateTime day) => retirementReplay.Count(item => item.dayTicks <= day.Date.Ticks);

        internal int ReplayedRetirementCount(DateTime day) =>
            retirementReplay.Count(item => item.dayTicks <= day.Date.Ticks &&
                AllPlayerMembers.Any(member => member.Id == item.memberId));

        internal void FinishRetirementReplay(SavedRetirementReport[] reports, DateTime checkpoint)
        {
            foreach (var item in retirementReplay)
            {
                DateTime day = new(item.dayTicks);
                var member = Reserves.FirstOrDefault(player => player.Id == item.memberId);
                if (member == null || day.Year - member.Draft.PlayerIdentity.BirthDate.Year != item.age ||
                    item.abilities == null || item.abilities.Length != member.Draft.Abilities.Count ||
                    item.abilities.Any(value => !float.IsFinite(value) || value < 0f) ||
                    !float.IsFinite(item.experience) || item.experience < 0f || item.experience > member.Draft.Growth.ExperienceMax ||
                    item.endurance < 0 || item.endurance > member.Draft.Growth.Endurance)
                    throw new InvalidDataException("The saved retired player does not match the registered team history.");
                var draft = member.Draft.WithTraining(Array.AsReadOnly(item.abilities), item.endurance);
                Recruitment.RemoveReserve(item.memberId);
                retiredPlayers.Add(new RetirementNotice(member.WithDevelopment(item.experience, draft), day, item.age, item.read));
            }
            retirementReplay = Array.Empty<SavedRetirement>();
            retirementsThrough = checkpoint.Date;

            long previous = OpeningDate.Ticks;
            foreach (var report in reports ?? Array.Empty<SavedRetirementReport>())
            {
                if (report.dayTicks <= previous || report.dayTicks > checkpoint.Date.Ticks ||
                    report.dayTicks % TimeSpan.TicksPerDay != 0 || !IsRetirementWindow(new DateTime(report.dayTicks), 5))
                    throw new InvalidDataException("Invalid season retirement report.");
                var byId = RetirementHistory.Where(item => item.Day.Ticks <= report.dayTicks)
                    .ToDictionary(item => item.Member.Id);
                // Older reports displayed the available history. Keep those messages readable.
                int[] ids = report.memberIds is { Length: > 0 } ? report.memberIds : byId.Keys.ToArray();
                if (ids.Length == 0 || ids.Distinct().Count() != ids.Length || ids.Any(id => !byId.ContainsKey(id)))
                    throw new InvalidDataException("Invalid list of retired players in the report.");
                retirementReports.Add(new RetirementReport(new DateTime(report.dayTicks), ids.Select(id => byId[id]).ToArray(), report.read));
                previous = report.dayTicks;
            }
        }
    }
}
