using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using XLua;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyOpeningConfig;
using Staff = ESportsClub.Club.LegacyOpeningStaff;
using Role = ESportsClub.Club.LegacyOpeningStaff.Role;
using Date = System.DateTime;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningStaffRecruitment
    {
        internal sealed class Method
        {
            internal readonly int Id, Days, Cost, Minimum, Maximum, UnlockClaim;
            internal readonly int[] Pool;
            internal readonly string Icon;
            internal readonly Role Role;
            internal string Tier => Icon switch { "icon_city" => "城市", "icon_region" => "地区", _ => "全球" };
            internal string RoleName => Role == Staff.Role.Coach ? "教练" : "分析师";
            // Tier and RoleName also appear in historical ledger entries. Localize only presentation.
            internal string DisplayTier => !English ? Tier : Icon switch
            {
                "icon_city" => "City", "icon_region" => "Regional", _ => "Global"
            };
            internal string DisplayRole => Localize(RoleName, Role == Staff.Role.Coach ? "Coach" : "Analyst");
            internal string Description
            {
                get
                {
                    string role = DisplayRole;
                    if (English)
                    {
                        string applicants = Role == Staff.Role.Coach ? "coaches" : "analysts";
                        return Icon switch
                        {
                            "icon_city" => $"Look for available {applicants} in your city.",
                            "icon_region" => $"Search the region for experienced {applicants}.",
                            _ => $"Recruit top {applicants} from around the world."
                        };
                    }
                    return Icon switch
                    {
                        "icon_city" => $"在当地城市范围内展开针对{role}岗位的招聘，能找到一些可用的人才",
                        "icon_region" => $"在整个地区范围内展开针对{role}岗位的招聘，能找到一些有经验的人才",
                        _ => $"在全球范围内展开针对{role}岗位的招聘，能找到最优秀的人才"
                    };
                }
            }
            private readonly Dictionary<int, int[][]> attitudes = new();
            private readonly Dictionary<int, string[]> preferences = new();

            internal Method(int id, LuaTable row, LuaTable responses)
            {
                Id = id;
                UnlockClaim = Integer(row, "unlockWay", "CfgStaffRecruit");
                Role = row.Get<string>("type") switch
                {
                    "Coach" => Staff.Role.Coach,
                    "Observer" => Staff.Role.Observer,
                    _ => throw new InvalidDataException("Invalid original staff recruitment role.")
                };
                Days = Integer(row, "time", "CfgStaffRecruit");
                Cost = Integer(row, "cost", "CfgStaffRecruit");
                Minimum = Integer(row, "min", "CfgStaffRecruit");
                Maximum = Integer(row, "max", "CfgStaffRecruit");
                Pool = Integers(row, "staffPool", "CfgStaffRecruit");
                Icon = row.Get<string>("icon");
                if (Days <= 0 || Cost <= 0 || Minimum <= 0 || Maximum < Minimum || Maximum > Pool.Length ||
                    Pool.Any(staff => staff <= 0) || Pool.Distinct().Count() != Pool.Length ||
                    Icon is not ("icon_city" or "icon_region" or "icon_global"))
                    throw new InvalidDataException("Invalid original staff recruitment configuration.");
                responses.ForEach<int, LuaTable>((key, staff) =>
                {
                    using (staff)
                    {
                        attitudes.Add(key, Enumerable.Range(1, 3).Select(clause =>
                            Integers(staff, $"clause{clause}Satisfaction", "CfgStaffContractAttitude")).ToArray());
                        preferences.Add(key, Enumerable.Range(1, 3).Select(clause =>
                            staff.Get<string>($"clause{clause}Attitude")).ToArray());
                    }
                });
            }

            internal string Preference(Staff candidate, int clause) =>
                preferences[candidate.ContractAttitude][clause] switch
                {
                    "STRINGS.CONFIG.CONTRACT_TERMS_ATTITUDE.ATTITUDE2" => Localize("越高越好", "The higher the better"),
                    "STRINGS.CONFIG.CONTRACT_TERMS_ATTITUDE.ATTITUDE3" => Localize("这个很重要", "This is important"),
                    "STRINGS.CONFIG.CONTRACT_TERMS_ATTITUDE.ATTITUDE5" => Localize("我喜欢短一点的合同", "I prefer a shorter contract"),
                    "STRINGS.CONFIG.CONTRACT_TERMS_ATTITUDE.ATTITUDE6" => Localize("我喜欢长一些的合同", "I prefer a longer contract"),
                    _ => Localize("没有特殊偏好", "No preference")
                };

            internal int Satisfaction(Staff candidate, int clause, int option) =>
                attitudes[candidate.ContractAttitude][clause][option];
        }

        [Serializable]
        internal sealed class Saved
        {
            public Campaign[] campaigns;
            public Offer[] offers;
            public SavedContracts contracts;
            public LegacyOpeningSave.StaffEdit[] identities;
            public long unlockBaselineTicks;
            public Unlock[] unlocks;
        }

        [Serializable]
        internal sealed class Campaign
        {
            public long started;
            public int methodId;
            public int[] candidates;
            public bool completed, delivered, read, finished;

            internal Date Start => new(started);
        }

        [Serializable]
        internal struct Offer
        {
            public long campaign, day;
            public int methodId, staff, salary, seasons, penalty, order;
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

        internal Method City => Methods.First(method => method.Role == Role.Observer);
        internal IReadOnlyList<Method> Methods => config.Staff.Recruitment;
        internal Method MethodFor(Campaign campaign) => FindMethod(campaign.methodId);
        private Method FindMethod(int id) => id == 0 ? City : Methods.SingleOrDefault(method => method.Id == id);
        internal Campaign Active => ActiveFor(Role.Observer);
        internal Campaign ActiveFor(Role role) => campaigns.LastOrDefault(item => !item.completed && MethodFor(item).Role == role);
        internal bool HasPending => campaigns.Any(item => item.delivered && !item.finished) || unlocks.Any(item => item.Pending);
        internal int Unread => campaigns.Count(item => item.delivered && !item.read) + VisibleUnlocks(league.StaffDate).Count(item => !item.read);
        internal IEnumerable<Campaign> Visible(Date day) => campaigns.Where(item => item.delivered && EndsOn(item) <= day.Date)
            .OrderByDescending(item => EndsOn(item)).ThenBy(item => MethodFor(item).Role);

        internal LegacyOpeningStaffRecruitment(LegacyOpeningLeague league, LegacyOpeningConfig config, int seed) =>
            (this.league, this.config, this.seed) = (league, config, seed);

        internal Date EndsOn(Campaign campaign) => campaign.Start.AddDays(MethodFor(campaign).Days);

        internal bool CanStart(Date day) => CanStartMethod(City, day);
        internal bool IsAvailable(Method method, Date day)
        {
            var (kind, values) = config.ContractMarketRules.Claim(method.UnlockClaim);
            return kind == "LeagueIn" && league.ReachedStaffLeagueLevel(day, int.Parse(values[0], CultureInfo.InvariantCulture));
        }

        internal string MethodRequirement(Method method) => method.Icon switch
        {
            "icon_city" => Localize("战队进入乙级联赛", "Reach Division 2"),
            "icon_region" => Localize("战队进入甲级联赛", "Reach Division 1"),
            _ => Localize("战队进入超级联赛", "Reach the Super League")
        };

        internal bool CanStartMethod(Method method, Date day) => league.Stage == LegacyOpeningLeague.OpeningStage.Confirmed &&
            day.Date >= league.OpeningDate && ActiveFor(method.Role) == null && IsAvailable(method, day) &&
            !campaigns.Any(campaign => MethodFor(campaign).Role == method.Role && EndsOn(campaign) > day.Date) &&
            league.CanAffordCash(method.Cost);

        internal bool TryStart(Date day) => TryStartMethod(City, day);

        internal bool TryStartMethod(Method method, Date day)
        {
            if (!CanStartMethod(method, day) ||
                !league.TrySpend(method.Cost, day.Date, LegacyOpeningFinanceLedger.Kind.Transfer, "招聘" + method.RoleName))
                return false;
            campaigns.Add(new Campaign { started = day.Date.Ticks, methodId = method.Id });
            return true;
        }

        internal void AdvanceThrough(Date day)
        {
            league.SetStaffPayDate(day);
            foreach (var campaign in campaigns.Where(item => !item.completed && EndsOn(item) <= day.Date)
                .OrderBy(EndsOn).ThenBy(item => MethodFor(item).Role))
            {
                campaign.candidates = DrawCandidates(campaign);
                campaign.completed = true;
                campaign.delivered = league.Settings.IsEmailEnabled(Email.StaffRecruitResult);
                if (campaign.delivered && league.Settings.IsEmailAutoConfirmed(Email.StaffRecruitResult))
                    campaign.read = campaign.finished = true;
            }
            AdvanceContracts(day);
        }

        private int[] DrawCandidates(Campaign campaign)
        {
            int day = (campaign.Start - league.OpeningDate).Days;
            var method = MethodFor(campaign);
            var random = new Random(unchecked(seed * 397 ^ method.Id * 18749 ^ day));
            int spread = method.Maximum - method.Minimum;
            int amount = spread == 0 ? method.Minimum : method.Minimum + random.Next() % spread;
            Date resultDay = EndsOn(campaign);
            // Original RecruitResult runs before the day's staff updates and yearly retirement check.
            var employed = league.StaffOn(method.Role, resultDay.AddDays(-1)).Select(item => item.Staff.Id).ToHashSet();
            bool Available(int id) => !employed.Contains(id) && !RetiredWhenDrawing(id, resultDay);
            var pool = method.Pool.ToList();
            if (amount >= pool.Count)
                return pool.Where(Available).ToArray();
            var result = new List<int>(amount);
            for (int attempt = 0; attempt < amount && pool.Count > 0; attempt++)
            {
                int index = random.Next() % pool.Count;
                int id = pool[index];
                if (Available(id))
                    result.Add(id);
                else if (amount < pool.Count)
                    amount++;
                pool.RemoveAt(index);
            }
            return result.ToArray();
        }

        internal Staff Candidate(int id)
        {
            if (!candidates.TryGetValue(id, out var staff))
            {
                staff = (RoleFor(id) == Role.Coach ? league.GetOriginalStaff(id) : null) ??
                    config.Staff.GenerateRecruit(id, unchecked(seed * 397 ^ id));
                if (identityChanges.TryGetValue(id, out var identity))
                    staff.ApplyIdentity(identity);
                candidates.Add(id, staff);
            }
            return staff;
        }

        internal Role RoleFor(int id) => Methods.First(method => method.Pool.Contains(id)).Role;
        internal bool IsHired(int id, Date day) => league.StaffOn(RoleFor(id), day).Any(item => item.Staff.Id == id);

        internal float[] Options(int clause) => config.Contracts.FreeAgentOffers.Choices[clause];

        internal long Amount(Staff staff, int clause, int option) => clause == 1
            ? (long)Options(clause)[option] : Convert.ToInt64(Options(clause)[option] * staff.Salary);

        internal int Patience(Staff staff, Date day)
        {
            Date window = league.GetCareerSeasonStart(day);
            while (window >= league.OpeningDate && RetiredWhenDrawing(staff.Id, window))
                window = league.GetCareerSeasonStart(window.AddDays(-1));
            return staff.Patience - offers.Count(item => item.staff == staff.Id && !item.accepted && item.Day >= window && item.Day <= day.Date) -
                contractChanges.Count(item => item.staffId == staff.Id && !item.dismissed && !item.accepted &&
                    item.Day >= window && item.Day <= day.Date);
        }

        internal string CapacityBlock(Campaign report, Date day)
        {
            var method = MethodFor(report);
            return league.StaffOn(method.Role, day).Count() >= league.StaffCapacity(method.Role, day)
                ? method.DisplayRole + Localize("已满", " slots are full.") : "";
        }

        internal string SignBlock(Campaign report, int id, Date day)
        {
            if (report == null || !campaigns.Contains(report) || !report.delivered || report.finished ||
                EndsOn(report) > day.Date || report.candidates == null || !report.candidates.Contains(id) || IsHired(id, day))
                return Localize("当前无法签约。", "Signing is unavailable.");
            string full = CapacityBlock(report, day);
            if (full.Length != 0)
                return full;
            if (IsRetired(id, day))
                return Localize("该职员目前已退休。", "This applicant has retired.");
            if (RecentlyDeparted(id, day))
                return Localize("该职员刚刚离职，暂不接受报价。", "This applicant recently left and is not accepting offers yet.");
            var staff = Candidate(id);
            if (!MeetsTeamClaims(staff, day))
                return Localize("俱乐部未达到职员的联赛要求。", "The club does not meet the league requirement.");
            return Patience(staff, day) <= 0 ? Localize("谈判耐心已用尽。", "Negotiations have ended.") : "";
        }

        internal (string Caption, bool Met) StaffRequirement(int claim, Date day)
        {
            var (type, values) = config.ContractMarketRules.Claim(claim);
            if (type != "LeagueIn")
                return (Localize("未达到球队要求", "Club requirement not met"), false);
            int level = int.Parse(values[0], CultureInfo.InvariantCulture);
            string caption = level switch
            {
                2 => Localize("战队进入乙级联赛", "Reach Division 2"),
                3 => Localize("战队进入甲级联赛", "Reach Division 1"),
                4 => Localize("战队进入超级联赛", "Reach the Super League"),
                _ => Localize($"战队达到联赛等级 {level}", $"Reach league level {level}")
            };
            return (caption, league.StaffLeagueLevel(day) >= level);
        }

        private bool MeetsTeamClaims(Staff staff, Date day) =>
            staff.TeamClaims.All(claim => StaffRequirement(claim, day).Met);

        // The original reveals a reaction only after the employee rejects that particular term.
        // Derive previous selections from the saved offers and renewals instead of storing UI state.
        internal int[] PreviousChoices(Staff staff, int clause, Date day)
        {
            int Choice(int salary, int seasons, int penalty) => clause == 0 ? salary : clause == 1 ? seasons : penalty;
            var hires = offers.Where(o => o.staff == staff.Id && !o.accepted && o.Day <= day.Date)
                .Select(o => (o.order, o.Day, Value: Choice(o.salary, o.seasons, o.penalty)));
            var renewals = contractChanges.Where(c => c.staffId == staff.Id && !c.dismissed && !c.accepted && c.Day <= day.Date)
                .Select(c => (c.order, c.Day, Value: Choice(c.salary, c.seasons, c.penalty)));
            return hires.Concat(renewals).OrderBy(row => row.Day).ThenBy(row => row.order).Select(row => row.Value).ToArray();
        }

        internal bool TryOffer(Campaign report, int id, int salary, int seasons, int penalty, Date day)
        {
            if (SignBlock(report, id, day).Length != 0 || !ValidOptions(salary, seasons, penalty))
                return false;
            var staff = Candidate(id);
            bool accepted = Accepts(staff, salary, seasons, penalty);
            offers.Add(new Offer { campaign = report.started, methodId = MethodFor(report).Id, day = day.Date.Ticks, staff = id,
                salary = salary, seasons = seasons, penalty = penalty, accepted = accepted, order = ++mutationOrder });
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

        internal Saved Capture() => new()
        {
            campaigns = campaigns.ToArray(), offers = offers.ToArray(), contracts = CaptureContracts(),
            identities = CaptureIdentities(),
            unlockBaselineTicks = (unlockBaseline ?? league.OpeningDate).Ticks, unlocks = unlocks.ToArray()
        };

        internal void Restore(Saved saved, Date day)
        {
            league.SetStaffPayDate(day);
            var changes = RestoreContractHeader(saved?.contracts, day);
            if (saved == null)
                return;
            Date previous = league.OpeningDate;
            var nextByRole = new Dictionary<Role, Date>();
            foreach (var item in saved.campaigns ?? Array.Empty<Campaign>())
            {
                var method = item == null ? null : FindMethod(item.methodId);
                if (method == null || item.Start != item.Start.Date || item.Start < previous || item.Start > day.Date ||
                    item.Start < nextByRole.GetValueOrDefault(method.Role, league.OpeningDate) ||
                    (item.methodId != 0 && !IsAvailable(method, item.Start)) ||
                    item.completed != (EndsOn(item) <= day.Date) ||
                    (item.completed ? item.candidates == null : (item.candidates?.Length ?? 0) != 0) ||
                    (item.delivered && !item.completed) || (item.finished && !item.read) ||
                    (item.read && !item.delivered) ||
                    (item.candidates != null && (item.candidates.Length > method.Maximum ||
                        item.candidates.Any(id => !method.Pool.Contains(id)) || item.candidates.Distinct().Count() != item.candidates.Length)))
                    throw new InvalidDataException("Invalid saved staff recruitment campaign.");
                campaigns.Add(item);
                nextByRole[method.Role] = EndsOn(item);
                previous = item.Start;
                league.PostCash(item.Start, LegacyOpeningFinanceLedger.Kind.Transfer, -method.Cost, "招聘" + method.RoleName);
            }

            previous = league.OpeningDate;
            int changeIndex = 0;
            foreach (var item in saved.offers ?? Array.Empty<Offer>())
            {
                while (changeIndex < changes.Length && (changes[changeIndex].Day < item.Day ||
                    (changes[changeIndex].Day == item.Day && changes[changeIndex].order < item.order)))
                    RestoreContractChange(changes[changeIndex++], day);
                var method = FindMethod(item.methodId);
                var report = campaigns.FirstOrDefault(entry => entry.started == item.campaign && MethodFor(entry) == method);
                if (report == null || !report.delivered || item.Day != item.Day.Date || item.Day < previous ||
                    item.Day < EndsOn(report) || item.Day > day.Date || report.candidates?.Contains(item.staff) != true ||
                    !ValidOptions(item.salary, item.seasons, item.penalty) || (item.order != 0 && item.order <= mutationOrder))
                    throw new InvalidDataException("Invalid saved staff offer.");
                var staff = Candidate(item.staff);
                if (Patience(staff, item.Day) <= 0 || IsHired(item.staff, item.Day) || !MeetsTeamClaims(staff, item.Day) ||
                    league.StaffOn(method.Role, item.Day).Count() >= league.StaffCapacity(method.Role, item.Day) ||
                    item.accepted != Accepts(staff, item.salary, item.seasons, item.penalty) ||
                    IsRetired(item.staff, item.Day) || (item.order != 0 && RecentlyDeparted(item.staff, item.Day)))
                    throw new InvalidDataException("A saved staff offer cannot be settled.");
                offers.Add(item);
                if (item.accepted)
                    Sign(staff, item.Day, item.salary, item.seasons, item.penalty);
                mutationOrder = Math.Max(mutationOrder, item.order);
                previous = item.Day;
            }
            while (changeIndex < changes.Length)
                RestoreContractChange(changes[changeIndex++], day);
            RestoreContractNotices(saved.contracts, day);
            RestoreIdentities(saved.identities);
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningStaffRecruitment staffRecruitment;
        internal LegacyOpeningStaffRecruitment StaffRecruitment =>
            staffRecruitment ??= new LegacyOpeningStaffRecruitment(this, config, gameSeed);
        internal LegacyOpeningStaffRecruitment.Saved CaptureStaffRecruitment() => StaffRecruitment.Capture();

        internal int StaffLeagueLevel(Date day) =>
            LeagueOptions.Single(option => option.Id == GetEnrolledLeagueId(day)).Level;

        internal bool ReachedStaffLeagueLevel(Date day, int level)
        {
            for (Date date = day.Date; date >= OpeningDate; date = GetCareerSeasonStart(date).AddDays(-1))
            {
                if (StaffLeagueLevel(date) >= level)
                    return true;
            }
            return false;
        }

        internal int StaffObserverCapacity(Date day) => StaffCapacity(Role.Observer, day);
        internal int StaffCapacity(Role role, Date day) => Enumerable.Range(0, role == Role.Coach ? 2 : 5)
            .Count(index => IsStaffSlotUnlocked(role, index, day));

        internal bool IsStaffSlotUnlocked(Role role, int index, Date day)
        {
            if (index == 0)
                return true;
            if (OriginalManager != null && day.Date.Ticks >= OriginalManager.day &&
                ((role == Role.Coach ? OriginalManager.coachPositions : OriginalManager.analystPositions) & (1 << index)) != 0)
                return true;
            if (role == Role.Coach)
                return index == 1 && openingCups.Values.Any(cup => cup.Entered && cup.IsCityCup &&
                    cup.LastDay.Date <= day.Date && cup.FinalRank() == 1);
            return index switch
            {
                1 => GameType == Game.MOBA ? matchResults.Keys.Count(item => item.Date.Date <= day.Date) >= 3 :
                    fpsPlayerResults.Keys.Count(item => item.Date.Date <= day.Date) >= 3,
                2 => GameType == Game.MOBA ? matchResults.Values.Count(item => item.Fixture.Date.Date <= day.Date &&
                    item.WinnerTeamId == PlayerTeam.Id) >= 5 : fpsPlayerResults.Values.Count(item =>
                        item.Fixture.Date.Date <= day.Date && item.WinnerTeamId == PlayerTeam.Id) >= 5,
                3 => ReachedStaffLeagueLevel(day, 3),
                4 => ReachedStaffLeagueLevel(day, 4),
                _ => false
            };
        }

        internal IEnumerable<Staff.Appointment> StaffOn(Role role, Date day) =>
            StaffRecruitment.AppointmentsOn(role, day);

        internal IEnumerable<Staff.Appointment> ObserversOn(Date day) => StaffOn(Role.Observer, day);
        internal IEnumerable<Staff.Appointment> CoachesOn(Date day) => StaffOn(Role.Coach, day);
        internal IEnumerable<Staff.Appointment> CoachesBeforeDismissalOn(Date day) =>
            StaffRecruitment.AppointmentsOn(Role.Coach, day, beforeDismissal: true);
        internal Date StaffDate => staffPayDate == default ? OpeningDate : staffPayDate;
        internal Staff GetOriginalStaff(int id) => coaches.Concat(observers).FirstOrDefault(staff => staff.Id == id);
        internal Staff TrainingCoach(int id) => id == 0 ? null : StaffRecruitment.ContractStaff(id);

        internal void SetStaffPayDate(Date day) => staffPayDate = day.Date;

        internal Staff.Appointment? ObserverOn(int id, Date day) => ObserversOn(day)
            .Where(item => item.Staff.Id == (id == 0 ? Observer?.Staff.Id : id))
            .Select(item => (Staff.Appointment?)item).FirstOrDefault();
        internal int DefaultObserverId(Date day)
        {
            int id = ObserversOn(day).FirstOrDefault().Staff?.Id ?? 0;
            return id == Observer?.Staff.Id ? 0 : id;
        }
    }
}
