using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;
using Staff = ESportsClub.Club.LegacyOpeningStaff;
using Date = System.DateTime;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningStaffRecruitment
    {
        internal sealed class Method
        {
            internal readonly int Id, Days, Cost, Minimum, Maximum;
            internal readonly int[] Pool;
            internal readonly string Icon;
            private readonly Dictionary<int, int[][]> attitudes = new();

            internal Method(int id, LuaTable row, LuaTable responses)
            {
                Id = id;
                Days = Integer(row, "time", "CfgStaffRecruit");
                Cost = Integer(row, "cost", "CfgStaffRecruit");
                Minimum = Integer(row, "min", "CfgStaffRecruit");
                Maximum = Integer(row, "max", "CfgStaffRecruit");
                Pool = Integers(row, "staffPool", "CfgStaffRecruit");
                Icon = row.Get<string>("icon");
                if (Days <= 0 || Cost <= 0 || Minimum <= 0 || Maximum < Minimum || Maximum > Pool.Length ||
                    Pool.Any(staff => staff <= 0) || Pool.Distinct().Count() != Pool.Length || string.IsNullOrWhiteSpace(Icon))
                    throw new InvalidDataException("Invalid original city observer recruitment configuration.");
                responses.ForEach<int, LuaTable>((key, staff) =>
                {
                    using (staff)
                        attitudes.Add(key, Enumerable.Range(1, 3).Select(clause =>
                            Integers(staff, $"clause{clause}Satisfaction", "CfgStaffContractAttitude")).ToArray());
                });
            }

            internal int Satisfaction(Staff candidate, int clause, int option) =>
                attitudes[candidate.ContractAttitude][clause][option];
        }

        [Serializable]
        internal sealed class Saved
        {
            public Campaign[] campaigns;
            public Offer[] offers;
        }

        [Serializable]
        internal sealed class Campaign
        {
            public long started;
            public int[] candidates;
            public bool completed, delivered, read, finished;

            internal Date Start => new(started);
        }

        [Serializable]
        internal struct Offer
        {
            public long campaign, day;
            public int staff, salary, seasons, penalty;
            public bool accepted;
            internal Date Day => new(day);
        }

        private readonly LegacyOpeningLeague league;
        private readonly LegacyOpeningConfig config;
        private readonly int seed;
        private readonly List<Campaign> campaigns = new();
        private readonly List<Offer> offers = new();
        private readonly List<Staff.Appointment> hires = new();
        private readonly Dictionary<int, Staff> candidates = new();

        internal Method City => config.Staff.CityRecruitment;
        internal Campaign Active => campaigns.LastOrDefault(item => !item.completed);
        internal bool HasPending => campaigns.Any(item => item.delivered && !item.finished);
        internal int Unread => campaigns.Count(item => item.delivered && !item.read);
        internal IEnumerable<Campaign> Visible(Date day) => campaigns.Where(item => item.delivered && EndsOn(item) <= day.Date)
            .OrderByDescending(item => item.started);

        internal LegacyOpeningStaffRecruitment(LegacyOpeningLeague league, LegacyOpeningConfig config, int seed) =>
            (this.league, this.config, this.seed) = (league, config, seed);

        internal Date EndsOn(Campaign campaign) => campaign.Start.AddDays(City.Days);

        internal bool CanStart(Date day) => league.Stage == LegacyOpeningLeague.OpeningStage.Confirmed && day.Date >= league.OpeningDate &&
            Active == null && (campaigns.Count == 0 || day.Date >= EndsOn(campaigns[^1])) && league.CanAffordCash(City.Cost);

        internal bool TryStart(Date day)
        {
            if (!CanStart(day) || !league.TrySpend(City.Cost, day.Date, LegacyOpeningFinanceLedger.Kind.Transfer, "招聘分析师"))
                return false;
            campaigns.Add(new Campaign { started = day.Date.Ticks });
            return true;
        }

        internal void AdvanceThrough(Date day)
        {
            league.SetStaffPayDate(day);
            var campaign = Active;
            if (campaign == null || EndsOn(campaign) > day.Date)
                return;
            campaign.candidates = DrawCandidates(campaign);
            campaign.completed = true;
            campaign.delivered = league.Settings.IsEmailEnabled(Email.StaffRecruitResult);
            if (campaign.delivered && league.Settings.IsEmailAutoConfirmed(Email.StaffRecruitResult))
                campaign.read = campaign.finished = true;
        }

        private int[] DrawCandidates(Campaign campaign)
        {
            int day = (campaign.Start - league.OpeningDate).Days;
            var random = new Random(unchecked(seed * 397 ^ City.Id * 18749 ^ day));
            int spread = City.Maximum - City.Minimum;
            int amount = spread == 0 ? City.Minimum : City.Minimum + random.Next() % spread;
            var employed = league.ObserversOn(EndsOn(campaign)).Select(item => item.Staff.Id).ToHashSet();
            var pool = City.Pool.Where(id => !employed.Contains(id)).ToList();
            var result = new List<int>(amount);
            while (result.Count < amount && pool.Count > 0)
            {
                int index = random.Next() % pool.Count;
                result.Add(pool[index]);
                pool.RemoveAt(index);
            }
            return result.ToArray();
        }

        internal Staff Candidate(int id)
        {
            if (!candidates.TryGetValue(id, out var staff))
                candidates.Add(id, staff = config.Staff.GenerateRecruit(id, unchecked(seed * 397 ^ id)));
            return staff;
        }

        internal IEnumerable<Staff.Appointment> ActiveHires(Date day) =>
            hires.Where(item => item.StartDate <= day.Date && day.Date < item.EndDate.Date);

        internal Staff.Appointment? HistoricalHire(int id, Date day) =>
            ActiveHires(day).Where(item => item.Staff.Id == id).Select(item => (Staff.Appointment?)item).FirstOrDefault();

        internal bool IsHired(int id, Date day) => league.ObserversOn(day).Any(item => item.Staff.Id == id);

        internal float[] Options(int clause) => config.Contracts.FreeAgentOffers.Choices[clause];

        internal long Amount(Staff staff, int clause, int option) => clause == 1
            ? (long)Options(clause)[option] : Convert.ToInt64(Options(clause)[option] * staff.Salary);

        internal int Patience(Staff staff, Date day)
        {
            Date window = league.GetCareerSeasonStart(day);
            return staff.Patience - offers.Count(item => item.staff == staff.Id && !item.accepted && item.Day >= window && item.Day <= day.Date);
        }

        internal string SignBlock(Campaign report, int id, Date day)
        {
            if (report == null || !campaigns.Contains(report) || !report.delivered || report.finished ||
                EndsOn(report) > day.Date || report.candidates == null || !report.candidates.Contains(id) || IsHired(id, day))
                return "当前无法签约。";
            int capacity = league.StaffObserverCapacity(day);
            if (league.ObserversOn(day).Count() >= capacity)
                return "分析师席位已满。";
            var staff = Candidate(id);
            int level = league.LeagueOptions.Single(option => option.Id == league.GetEnrolledLeagueId(day)).Level;
            foreach (int requirement in staff.TeamClaims)
            {
                var (type, values) = config.ContractMarketRules.Claim(requirement);
                if (type != "LeagueIn" || level < int.Parse(values[0], CultureInfo.InvariantCulture))
                    return "俱乐部未达到职员的联赛要求。";
            }
            return Patience(staff, day) <= 0 ? "谈判耐心已用尽。" : "";
        }

        internal bool TryOffer(Campaign report, int id, int salary, int seasons, int penalty, Date day)
        {
            if (SignBlock(report, id, day).Length != 0 || !ValidOptions(salary, seasons, penalty))
                return false;
            var staff = Candidate(id);
            bool accepted = Accepts(staff, salary, seasons, penalty);
            offers.Add(new Offer { campaign = report.started, day = day.Date.Ticks, staff = id,
                salary = salary, seasons = seasons, penalty = penalty, accepted = accepted });
            if (accepted)
            {
                Sign(staff, day.Date, salary, seasons, penalty);
                league.SetStaffPayDate(day);
            }
            return accepted;
        }

        private bool ValidOptions(int salary, int seasons, int penalty) =>
            (uint)salary < Options(0).Length && (uint)seasons < Options(1).Length && (uint)penalty < Options(2).Length;

        private bool Accepts(Staff staff, int salary, int seasons, int penalty) =>
            City.Satisfaction(staff, 0, salary) + City.Satisfaction(staff, 1, seasons) + City.Satisfaction(staff, 2, penalty) > 0;

        private void Sign(Staff staff, Date day, int salary, int seasons, int penalty)
        {
            int duration = (int)Amount(staff, 1, seasons);
            hires.Add(new Staff.Appointment(staff, league.PlayerTeam.Id, day, duration,
                config.Contracts.GetDayCount(day, duration), Amount(staff, 0, salary), Amount(staff, 2, penalty)));
        }

        internal void MarkRead(Campaign item)
        {
            if (item != null && campaigns.Contains(item) && item.delivered)
                item.read = true;
        }

        internal bool Finish(Campaign item)
        {
            if (item == null || !campaigns.Contains(item) || !item.delivered || item.finished)
                return false;
            item.read = item.finished = true;
            return true;
        }

        internal Saved Capture() => campaigns.Count == 0 ? null : new Saved
            { campaigns = campaigns.ToArray(), offers = offers.ToArray() };

        internal void Restore(Saved saved, Date day)
        {
            league.SetStaffPayDate(day);
            if (saved == null)
                return;
            Date previous = league.OpeningDate;
            foreach (var item in saved.campaigns ?? Array.Empty<Campaign>())
            {
                if (item == null || item.Start != item.Start.Date || item.Start < previous || item.Start > day.Date ||
                    item.completed != (EndsOn(item) <= day.Date) ||
                    (item.completed ? item.candidates == null : (item.candidates?.Length ?? 0) != 0) ||
                    (item.delivered && !item.completed) || (item.finished && !item.read) ||
                    (item.read && !item.delivered) ||
                    (item.candidates != null && (item.candidates.Length > City.Maximum ||
                        item.candidates.Any(id => !City.Pool.Contains(id)) || item.candidates.Distinct().Count() != item.candidates.Length)))
                    throw new InvalidDataException("Invalid saved staff recruitment campaign.");
                campaigns.Add(item);
                previous = EndsOn(item);
                league.PostCash(item.Start, LegacyOpeningFinanceLedger.Kind.Transfer, -City.Cost, "招聘分析师");
            }

            previous = league.OpeningDate;
            foreach (var item in saved.offers ?? Array.Empty<Offer>())
            {
                var report = campaigns.FirstOrDefault(entry => entry.started == item.campaign);
                if (report == null || !report.delivered || item.Day != item.Day.Date || item.Day < previous ||
                    item.Day < EndsOn(report) || item.Day > day.Date || report.candidates?.Contains(item.staff) != true ||
                    !ValidOptions(item.salary, item.seasons, item.penalty))
                    throw new InvalidDataException("Invalid saved staff offer.");
                var staff = Candidate(item.staff);
                if (Patience(staff, item.Day) <= 0 || IsHired(item.staff, item.Day) ||
                    league.ObserversOn(item.Day).Count() >= league.StaffObserverCapacity(item.Day) ||
                    item.accepted != Accepts(staff, item.salary, item.seasons, item.penalty))
                    throw new InvalidDataException("A saved staff offer cannot be settled.");
                offers.Add(item);
                if (item.accepted)
                    Sign(staff, item.Day, item.salary, item.seasons, item.penalty);
                previous = item.Day;
            }
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningStaffRecruitment staffRecruitment;
        internal LegacyOpeningStaffRecruitment StaffRecruitment =>
            staffRecruitment ??= new LegacyOpeningStaffRecruitment(this, config, gameSeed);
        internal LegacyOpeningStaffRecruitment.Saved CaptureStaffRecruitment() => staffRecruitment?.Capture();

        internal int StaffObserverCapacity(Date day)
        {
            IEnumerable<PlayerFixture> settled = GameType == Game.MOBA
                ? matchResults.Keys : fpsPlayerResults.Keys;
            return settled.Count(item => item.Date.Date <= day.Date) >= 3 ? 2 : 1;
        }

        internal IEnumerable<Staff.Appointment> ObserversOn(Date day)
        {
            if (Observer is { } primary)
                yield return primary;
            if (staffRecruitment != null)
                foreach (var appointment in staffRecruitment.ActiveHires(day))
                    yield return appointment;
        }

        internal void SetStaffPayDate(Date day) => staffPayDate = day.Date;

        internal Staff.Appointment? ObserverOn(int id, Date day) => id == 0 || id == Observer?.Staff.Id
            ? Observer : staffRecruitment?.HistoricalHire(id, day);
    }
}
