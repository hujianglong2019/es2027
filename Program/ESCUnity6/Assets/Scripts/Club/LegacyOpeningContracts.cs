using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningContracts
    {
        public readonly struct Terms
        {
            public readonly DateTime StartDate;
            public readonly int Seasons, DayCount;
            public readonly long PlayerValue, MonthlySalary, Penalty, MatchBonus, SeasonBonus;
            public readonly bool IsStarting;

            internal Terms(DateTime startDate, int seasons, int days, long value, long salary, long penalty,
                bool starting = true, long matchBonus = 0, long seasonBonus = 0)
            {
                StartDate = startDate;
                Seasons = seasons;
                DayCount = days;
                PlayerValue = value;
                MonthlySalary = salary;
                Penalty = penalty;
                MatchBonus = matchBonus;
                SeasonBonus = seasonBonus;
                IsStarting = starting;
            }

            public DateTime EndDate => StartDate.AddDays(DayCount);
            public DateTime RenewalWindowStart => EndDate.AddDays(-90);
            // ContractAt keeps the existing salary through the final day, even for a same-day renewal.
            internal DateTime PayrollStartAfter(Terms current) =>
                StartDate > current.EndDate ? StartDate : current.EndDate.AddDays(1);
            internal Terms WithSalary(long salary) => new(StartDate, Seasons, DayCount, PlayerValue, salary, Penalty, IsStarting, MatchBonus, SeasonBonus);
        }

        private readonly IReadOnlyList<int> starts, ends;
        private readonly float penaltyRatio;
        internal LegacyOpeningRecruitment.OfferRules FreeAgentOffers { get; }
        internal float RatingMagnification { get; }

        internal LegacyOpeningContracts(IReadOnlyList<int> starts, int[] ends, LuaTable common, LuaTable memberScope, LegacyOpeningConfig.Game game)
        {
            this.starts = starts;
            this.ends = ends;
            // The original global contract calendar uses the same dates as every shipped league table.
            if (starts.Count == 0 || starts.Count != ends.Length || starts[0] != 1 ||
                ends[^1] > 365 || ends.Where((end, i) => end < starts[i] ||
                    (i + 1 < starts.Count && end >= starts[i + 1])).Any())
                throw new InvalidDataException("Invalid legacy season calendar for opening contracts.");
            string ratingKey = "ratingMagnification" + game;
            using var rating = Table(common, ratingKey, "CfgCommon");
            RatingMagnification = (float)Number(rating, "value", ratingKey);
            using var parameters = Table(memberScope, "CfgContractParam", "CfgTeamMember.lua");
            using var penalty = Table(parameters, 3, "CfgContractParam");
            using var selection = Table(penalty, "selection", "CfgContractParam[3]");
            penaltyRatio = (float)Number(selection, 1, "CfgContractParam[3].selection");
            using var attitudes = Table(memberScope, "CfgTeamMemberContractAttitude", "CfgTeamMember.lua");
            using var impression = Table(common, "initImpression", "CfgCommon");
            FreeAgentOffers = new LegacyOpeningRecruitment.OfferRules(parameters, attitudes,
                Integers(impression, "value", "CfgCommon.initImpression"));
            if (RatingMagnification <= 0 || float.IsInfinity(RatingMagnification) ||
                penaltyRatio <= 0 || float.IsInfinity(penaltyRatio))
                throw new InvalidDataException("Invalid legacy contract rating or penalty multiplier.");
        }

        public Terms CreatePlayer(LegacyStarterRoster.Starter member, DateTime date) => Create(member, date, 2);

        internal Terms CreateAi(LegacyStarterRoster.Starter member, DateTime date) =>
            Create(member, date, UnityEngine.Random.Range(1, 5));

        internal Terms RenewAi(LegacyStarterRoster.Starter member, DateTime date, int seasons) => Create(member, date, seasons);

        private Terms Create(LegacyStarterRoster.Starter member, DateTime date, int seasons)
        {
            if (member == null)
                throw new ArgumentNullException(nameof(member));
            long value = PlayerValue(member);
            long salary = value / 84 + 400;
            return new Terms(date, seasons, GetDayCount(date, seasons), value, salary, (long)(salary * penaltyRatio));
        }

        internal long MinimumExpectedSalary(LegacyStarterRoster.Starter member, int fans) =>
            (long)((PlayerValueForFans(member, fans) / 84 + 400) * FreeAgentOffers.Choices[0][0]);

        internal long PlayerValue(LegacyStarterRoster.Starter member) => PlayerValueForFans(member, member.Fans);

        internal long PlayerValueForFans(LegacyStarterRoster.Starter member, int fans)
        {
            float stars = member.GetOverallRating(RatingMagnification) / 20f;
            float gameWorth = stars switch
            {
                >= 3.8f => (stars - 3.8f) * 7f * 10f + 30f,
                >= 2.8f => (stars - 2.8f) * 2f * 10f + 10f,
                >= 1.8f => (stars - 1.8f) * 0.6f * 10f + 4f,
                >= 1f => (stars - 1f) * 0.375f * 10f + 1f,
                _ => 1f
            };
            float businessWorth = fans switch
            {
                >= 5000000 => (fans - 5000000) * 0.024f / 10000 + 8f,
                >= 1000000 => (fans - 1000000) * 0.02f / 10000 + 1f,
                _ => fans * 0.01f / 10000
            };
            return (long)((Math.Min(gameWorth, 100f) + Math.Min(businessWorth, 20f)) * 10000);
        }

        internal Terms CreateSignedFreeAgent(DateTime day, Terms baseTerms, int seasons, long salary, long penalty,
            bool starting, long matchBonus, long seasonBonus) =>
            new(day, seasons, GetDayCount(day, seasons), baseTerms.PlayerValue, salary, penalty, starting, matchBonus, seasonBonus);

        internal DateTime RenewalStart(DateTime signed, Terms current)
        {
            if (signed == current.EndDate)
                return signed;
            DateTime start = signed;
            while (!starts.Contains(start.DayOfYear))
                start = start.AddDays(1);
            return start;
        }

        public int GetDayCount(DateTime date, int seasons)
            => GetDayCount(date, seasons, starts.Contains(date.DayOfYear));

        internal DateTime StaffRenewalStart(DateTime signed, DateTime expires)
        {
            if (signed == expires)
                return signed;
            DateTime start = signed;
            while (!starts.Contains(start.DayOfYear))
                start = start.AddDays(1);
            return start;
        }

        internal int StaffRenewalDays(DateTime start, DateTime signed, int seasons)
        {
            // EMStaff.NewContract computes the complete-season flag from the signing day.
            return GetDayCount(start, seasons, starts.Contains(signed.DayOfYear));
        }

        private int GetDayCount(DateTime date, int seasons, bool complete)
        {
            if (seasons < 1 || seasons > 4)
                throw new ArgumentOutOfRangeException(nameof(seasons));
            int day = date.DayOfYear;
            int year = date.Year;
            int last = starts.Count - 1;
            int index = 0;
            while (index < last && (complete ? day >= starts[index + 1] : day > starts[index + 1]))
                index++;
            if (complete)
                return CompleteSeasons(year, index, seasons);

            int remaining;
            bool countCurrent = day <= starts[index] + (ends[index] - starts[index]) / 2;
            if (index == last)
            {
                year++;
                remaining = countCurrent ? ends[last] - day + 1 : DaysInYear(date.Year) - day + 1;
                if (countCurrent)
                {
                    seasons--;
                    remaining += seasons == 0 ? -1 : DaysInYear(date.Year) - ends[last];
                }
                index = 0;
            }
            else
            {
                index++;
                remaining = starts[index] - day;
                if (countCurrent && --seasons == 0)
                    remaining--;
            }
            return remaining + CompleteSeasons(year, index, seasons);
        }

        private int CompleteSeasons(int year, int index, int seasons)
        {
            if (seasons == 0)
                return 0;
            int total = index + seasons;
            if (total <= starts.Count)
                return ends[total - 1] - starts[index];

            // Keep the original inclusive New Year calculation, including its non-season days.
            int years = total / starts.Count;
            int remainder = total % starts.Count;
            int days = DaysInYear(year) - starts[index];
            for (int i = 1; i < years; i++)
                days += i == years - 1 && remainder == 0 ? ends[^1] : DaysInYear(year + i);
            return remainder > 0 ? days + ends[remainder - 1] : days;
        }

        private static int DaysInYear(int year) => DateTime.IsLeapYear(year) ? 366 : 365;
    }
}
