using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;
using static ESportsClub.Club.LegacyStarterRoster;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningStaff
    {
        public enum Role { Secretary, Coach, Observer }

        public readonly struct IdentityEdit
        {
            public readonly int StaffId;
            public readonly Role StaffRole;
            public readonly string Name, Nation, Portrait;

            public IdentityEdit(int staffId, Role role, string name, string nation, string portrait)
            {
                StaffId = staffId;
                StaffRole = role;
                Name = name ?? throw new ArgumentNullException(nameof(name));
                Nation = nation ?? throw new ArgumentNullException(nameof(nation));
                Portrait = portrait ?? throw new ArgumentNullException(nameof(portrait));
            }
        }

        public readonly struct Appointment
        {
            public readonly LegacyOpeningStaff Staff;
            public readonly int TeamId, Seasons, DayCount;
            public readonly DateTime StartDate;
            public long MonthlySalary { get; }
            public long Penalty { get; }
            public DateTime EndDate => StartDate.AddDays(DayCount);

            internal Appointment(LegacyOpeningStaff staff, int teamId, LegacyOpeningContracts contracts)
            {
                Staff = staff;
                TeamId = teamId;
                Seasons = 2;
                StartDate = LegacyOpeningConfig.StartDate;
                DayCount = contracts.GetDayCount(StartDate, Seasons);
                MonthlySalary = staff.Salary;
                Penalty = staff.Value;
            }

            internal Appointment(LegacyOpeningStaff staff, int teamId, DateTime startDate, int seasons, int days,
                long salary, long penalty) => (Staff, TeamId, StartDate, Seasons, DayCount, MonthlySalary, Penalty) =
                (staff, teamId, startDate, seasons, days, salary, penalty);
        }

        public readonly struct ScoutingArea
        {
            public readonly int CompetitionId, Expertise;
            public readonly string NameKey, Icon, NameChinese;
            internal string DisplayName => LegacyMobaEnglish.Resolve(NameKey, NameChinese);

            internal ScoutingArea((int Id, string NameKey, string Icon, string NameChinese) competition, int expertise)
            {
                (CompetitionId, NameKey, Icon, NameChinese) = competition;
                Expertise = expertise;
            }
        }

        public readonly int Id, Salary, Value, Patience, ContractAttitude, ConversationPoolId;
        public readonly string Region;
        public string Name { get; private set; }
        public string Portrait { get; private set; }
        public string Nation { get; private set; }
        public readonly DateTime BirthDate;
        public readonly IReadOnlyList<float> Abilities;
        public readonly IReadOnlyList<int> Skills, Functions, TeamClaims;
        public readonly IReadOnlyList<ScoutingArea> ScoutingAreas;
        public readonly IReadOnlyList<LegacyOpeningCoachOptions.TrainingPlan> TrainingPlans;
        public readonly IReadOnlyList<LegacyOpeningCoachOptions.TeamActivity> TeamActivities;

        internal IdentityEdit CaptureIdentity(Role role) => new(Id, role, Name, Nation, Portrait);

        internal void ApplyIdentity(IdentityEdit edit)
        {
            Name = edit.Name;
            Nation = edit.Nation;
            Portrait = edit.Portrait;
        }

        private LegacyOpeningStaff(Candidate candidate, (string Nation, string[] Regions)[] nations, Random random,
            IReadOnlyDictionary<int, (int Id, string NameKey, string Icon, string NameChinese)> scoutingCompetitions,
            LegacyOpeningCoachOptions.Catalog coachOptions)
        {
            Id = candidate.Id;
            Name = candidate.Name;
            BirthDate = candidate.BirthDate;
            Portrait = candidate.Portrait;

            // CreateFixedStaff overwrites the generated head and birth after the template consumes these draws.
            Next(random, 1, candidate.HeadCount + 1);
            Abilities = Array.AsReadOnly(candidate.Abilities.Select(pair => pair.Min == pair.Max ? pair.Min :
                pair.Min + (float)random.NextDouble() * (pair.Max - pair.Min)).ToArray());
            int year = StartDate.Year - Next(random, 25, 61);
            int month = Next(random, 1, 13);
            Next(random, 1, DateTime.DaysInMonth(year, month) + 1);
            var nation = Pick(random, nations);
            Nation = nation.Nation;
            Region = Pick(random, nation.Regions);

            Skills = DrawPool(random, candidate.Skills, candidate.SkillCount);
            Functions = DrawPool(random, candidate.Functions, candidate.FunctionCount);
            (TrainingPlans, TeamActivities, ScoutingAreas) = ResolveOptions(scoutingCompetitions, coachOptions);
            Patience = DrawInclusive(random, candidate.Patience);
            TeamClaims = Array.AsReadOnly(Pick(random, candidate.TeamClaims));
            ContractAttitude = Pick(random, candidate.Attitudes);
            ConversationPoolId = Pick(random, candidate.Conversations);
            Value = DrawInclusive(random, candidate.Value);
            Salary = DrawInclusive(random, candidate.Salary);
        }

        private LegacyOpeningStaff(LegacyOriginalManager.Employee employee,
            IReadOnlyDictionary<int, (int Id, string NameKey, string Icon, string NameChinese)> scoutingCompetitions,
            LegacyOpeningCoachOptions.Catalog coachOptions)
        {
            Id = employee.id;
            Name = employee.name;
            Portrait = LegacyRosterPortraits.OriginalStaff(employee.type == 1 ? Role.Coach : Role.Observer, employee.portrait);
            Nation = LegacyOriginalSavePreview.OriginalNation(employee.nation);
            Region = employee.region;
            BirthDate = new DateTime(employee.birth);
            Abilities = Array.AsReadOnly(employee.abilities);
            Skills = Array.AsReadOnly(employee.skills);
            Functions = Array.AsReadOnly(employee.functions);
            TeamClaims = Array.AsReadOnly(employee.claims);
            Patience = employee.patience;
            ContractAttitude = employee.attitude;
            ConversationPoolId = employee.conversation;
            Salary = employee.salary;
            Value = employee.value;
            (TrainingPlans, TeamActivities, ScoutingAreas) = ResolveOptions(scoutingCompetitions, coachOptions);
        }

        private (IReadOnlyList<LegacyOpeningCoachOptions.TrainingPlan>, IReadOnlyList<LegacyOpeningCoachOptions.TeamActivity>,
            IReadOnlyList<ScoutingArea>) ResolveOptions(
            IReadOnlyDictionary<int, (int Id, string NameKey, string Icon, string NameChinese)> scoutingCompetitions,
            LegacyOpeningCoachOptions.Catalog coachOptions)
        {
            IReadOnlyList<LegacyOpeningCoachOptions.TrainingPlan> training = coachOptions == null ? Array.Empty<LegacyOpeningCoachOptions.TrainingPlan>() :
                Array.AsReadOnly(Skills.Select(id => coachOptions.Training[id]).ToArray());
            IReadOnlyList<LegacyOpeningCoachOptions.TeamActivity> activities = coachOptions == null || coachOptions.Activities.Count == 0 ? Array.Empty<LegacyOpeningCoachOptions.TeamActivity>() :
                Array.AsReadOnly(Functions.Select(id => coachOptions.Activities[id]).ToArray());
            IReadOnlyList<ScoutingArea> scouting;
            if (scoutingCompetitions == null)
                scouting = Array.Empty<ScoutingArea>();
            else
            {
                if (Skills.Count != Functions.Count || Skills.Any(level => level < 1 || level > 3))
                    throw new InvalidDataException($"Observer {Id} has invalid scouting function and expertise pairs.");
                scouting = Array.AsReadOnly(Functions.Select((function, i) =>
                    new ScoutingArea(scoutingCompetitions[function], Skills[i])).ToArray());
            }
            return (training, activities, scouting);
        }

        private static int DrawInclusive(Random random, (int Min, int Max) range) => Next(random, range.Min, range.Max + 1);

        private static IReadOnlyList<int> DrawPool(Random random, int[] pool, (int Min, int Max) limits)
        {
            var remaining = new List<int>(pool);
            var result = new int[Math.Min(DrawInclusive(random, limits), remaining.Count)];
            for (int i = 0; i < result.Length; i++)
            {
                int index = Next(random, 0, remaining.Count);
                result[i] = remaining[index];
                remaining.RemoveAt(index);
            }
            Array.Sort(result);
            return Array.AsReadOnly(result);
        }

        private sealed class Candidate
        {
            public int Id, HeadCount;
            public string Name, Portrait;
            public DateTime BirthDate;
            public (float Min, float Max)[] Abilities;
            public int[] Skills, Functions, Attitudes, Conversations;
            public int[][] TeamClaims;
            public (int Min, int Max) SkillCount, FunctionCount, Patience, Salary, Value;
        }

        internal sealed class Catalog
        {
            // Staff generation picks from EMNation's numeric order, excluding NONE, not CfgNation key order.
            private const string NationOrder = "AFG ARG AUS AUT BLR BEL BIH BRA CAN CHI CHN COL CRO CZE DEN EGY FIN FRA GER GRE HKG HUN IND IDN IRE ISR ITA JPN JOR KAZ PRK KOR MEX MGL NED NZL NOR PER PHI POL POR ROU RUS KSA SVK ESP RSA SIN SWE SUI TUN TPE THA TUR UKR UAE UK USA URU VIE";
            private static readonly string[] Divisions = { "NONE", "CN", "AS", "KR", "EU", "AFME", "WC", "NASA", "NA" };
            private readonly (string Nation, string[] Regions)[] nations;
            private readonly Candidate[] coaches, observers;
            private readonly Dictionary<int, (Candidate Candidate, bool Observer)> recruits;
            internal readonly IReadOnlyList<LegacyOpeningStaffRecruitment.Method> Recruitment;
            private readonly Dictionary<int, (int Id, string NameKey, string Icon, string NameChinese)> scoutingCompetitions;
            private readonly LegacyOpeningCoachOptions.Catalog coachOptions;

            public Catalog(LegacyOpeningConfig config, LuaTable scope, LuaTable nationRows, LuaTable competitions, LuaTable training,
                LegacyStarterGrowthRules.Catalog growth)
            {
                nations = NationOrder.Split(' ').Select(key =>
                {
                    using var nation = Table(nationRows, key, "CfgNation");
                    string regions = nation.Get<string>("region") ??
                        throw new InvalidDataException($"CfgNation[{key}] is missing its region entry.");
                    return (key, regions.Split(','));
                }).ToArray();

                using var openings = Table(scope, "CfgPlayerStaffRandom", "CfgStaff.lua");
                var matching = new List<int>();
                openings.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                        if (row.Get<string>("game") == config.GameType.ToString() &&
                            row.Get<string>("division") == config.Division &&
                            Integer(row, "leagueLevel", $"CfgPlayerStaffRandom[{id}]") == config.Level)
                            matching.Add(id);
                });
                if (matching.Count != 1)
                    throw new InvalidDataException($"Expected one staff pool for league {config.LeagueId}.");
                using var opening = Table(openings, matching[0], "CfgPlayerStaffRandom");
                using var fixedStaff = Table(scope, "CfgStaff", "CfgStaff.lua");
                using var templates = Table(scope, "CfgStaffRandom", "CfgStaff.lua");
                using var skills = Table(scope, "CfgStaffSkillRandom", "CfgStaff.lua");
                using var functions = Table(scope, "CfgStaffFunctionRandom", "CfgStaff.lua");
                coaches = ReadPool(RequiredIds(opening, "coach", "CfgPlayerStaffRandom"), "Coach", 5);
                observers = ReadPool(RequiredIds(opening, "observer", "CfgPlayerStaffRandom"), "Observer", 2);
                using var recruitment = Table(scope, "CfgStaffRecruit", "CfgStaff.lua");
                using var attitudes = Table(scope, "CfgStaffContractAttitude", "CfgStaff.lua");
                var methods = new List<LegacyOpeningStaffRecruitment.Method>();
                recruitment.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                        if (row.Get<string>("game") == config.GameType.ToString())
                            methods.Add(new LegacyOpeningStaffRecruitment.Method(id, row, attitudes));
                });
                Recruitment = methods.OrderBy(method => method.Id).ToArray();
                var coachRecruits = ReadPool(Recruitment.Where(method => method.Role == Role.Coach)
                    .SelectMany(method => method.Pool).Distinct(), "Coach", 5);
                var observerRecruits = ReadPool(Recruitment.Where(method => method.Role == Role.Observer)
                    .SelectMany(method => method.Pool).Distinct(), "Observer", 2);
                recruits = coachRecruits.Select(candidate => (Candidate: candidate, Observer: false))
                    .Concat(observerRecruits.Select(candidate => (Candidate: candidate, Observer: true)))
                    .ToDictionary(entry => entry.Candidate.Id);
                var coachPool = coaches.Concat(coachRecruits);
                coachOptions = new LegacyOpeningCoachOptions.Catalog(training, scope,
                    coachPool.SelectMany(coach => coach.Skills), config.GameType == Game.MOBA
                        ? coachPool.SelectMany(coach => coach.Functions) : Enumerable.Empty<int>());
                scoutingCompetitions = ReadScoutingCompetitions(competitions, config.GameType,
                    observers.Concat(observerRecruits).SelectMany(observer => observer.Functions).ToHashSet());

                Candidate[] ReadPool(IEnumerable<int> ids, string type, int abilityCount) =>
                    ids.Select(id =>
                    {
                        string context = $"CfgStaff[{id}]";
                        using var identity = Table(fixedStaff, id, "CfgStaff");
                        int templateId = Integer(identity, "dataRandomId", context);
                        using var template = Table(templates, templateId, "CfgStaffRandom");
                        string templateContext = $"CfgStaffRandom[{templateId}]";
                        string name = identity.Get<string>("name");
                        string portrait = identity.Get<string>("headIcon");
                        if (Integer(identity, "id", context) != id || Integer(template, "id", templateContext) != templateId ||
                            identity.Get<string>("game") != config.GameType.ToString() ||
                            template.Get<string>("game") != config.GameType.ToString() || template.Get<string>("type") != type ||
                            string.IsNullOrEmpty(name) || string.IsNullOrEmpty(portrait) ||
                            !DateTime.TryParseExact(identity.Get<string>("birth"), "yyyy.M.d", CultureInfo.InvariantCulture,
                                DateTimeStyles.None, out DateTime birth))
                            throw new InvalidDataException($"{context} has an invalid fixed {type} identity or template.");
                        if (!string.IsNullOrEmpty(identity.Get<string>("nation")) || !string.IsNullOrEmpty(identity.Get<string>("region")) ||
                            Strings(template, "nation", templateContext).Length != 0 ||
                            Strings(template, "region", templateContext).Length != 0)
                            throw new NotSupportedException($"{context} overrides the staff nationality or region.");

                        using var min = Table(template, "abilityMin", templateContext);
                        using var max = Table(template, "abilityMax", templateContext);
                        if (min.Length != abilityCount || max.Length != abilityCount)
                            throw new InvalidDataException($"{templateContext} has an invalid ability count.");
                        var abilities = Enumerable.Range(1, abilityCount).Select(i =>
                        {
                            double lower = Number(min, i, templateContext), upper = Number(max, i, templateContext);
                            if (lower < 0 || upper > 100 || lower > upper)
                                throw new InvalidDataException($"{templateContext} has invalid ability bounds.");
                            return ((float)lower, (float)upper);
                        }).ToArray();
                        int heads = Integer(template, "headIconMax", templateContext);
                        if (heads < 1 || heads == int.MaxValue)
                            throw new InvalidDataException($"{templateContext} has an invalid portrait count.");
                        using var skillPool = Table(skills, Integer(template, "skillPool", templateContext), "CfgStaffSkillRandom");
                        using var functionPool = Table(functions, Integer(template, "functionPool", templateContext), "CfgStaffFunctionRandom");
                        int[] patience = Range(template, "patience", templateContext);
                        return new Candidate
                        {
                            Id = id, Name = name, Portrait = portrait, BirthDate = birth, HeadCount = heads,
                            Abilities = abilities,
                            Skills = RequiredIds(skillPool, "param", "CfgStaffSkillRandom"),
                            Functions = RequiredIds(functionPool, "param", "CfgStaffFunctionRandom"),
                            SkillCount = Limits(template, "skillPool", templateContext),
                            FunctionCount = Limits(template, "functionPool", templateContext),
                            Patience = (patience[0], patience[1]),
                            TeamClaims = RequiredIds(template, "teamClaim", templateContext).Select(i => growth.TeamPreset(i, templateContext)).ToArray(),
                            Attitudes = RequiredIds(template, "contractAttitude", templateContext),
                            Conversations = RequiredIds(template, "conversationPool", templateContext),
                            Value = Limits(template, "value", templateContext),
                            Salary = Limits(template, "salary", templateContext)
                        };
                    }).ToArray();
            }

            public (LegacyOpeningStaff[] Coaches, LegacyOpeningStaff[] Observers) Generate(Random gameRandom)
            {
                LegacyOpeningStaff[] GeneratePool(Candidate[] pool, bool isObserver) => pool.Select(candidate =>
                    new LegacyOpeningStaff(candidate, nations, new Random(gameRandom.Next()),
                        isObserver ? scoutingCompetitions : null, isObserver ? null : coachOptions)).ToArray();
                return (GeneratePool(coaches, false), GeneratePool(observers, true));
            }

            internal LegacyOpeningStaff RestoreOriginal(LegacyOriginalManager.Employee employee)
            {
                bool observer = employee.type == 2;
                if (!recruits.TryGetValue(employee.id, out var entry) || entry.Observer != observer ||
                    employee.abilities?.Length != (observer ? 2 : 5) || employee.abilities.Any(value => !float.IsFinite(value)))
                    throw new InvalidDataException("Unknown original staff member.");
                return new LegacyOpeningStaff(employee, observer ? scoutingCompetitions : null, observer ? null : coachOptions);
            }

            internal LegacyOpeningStaff GenerateRecruit(int id, int seed)
            {
                var (candidate, observer) = recruits[id];
                return new LegacyOpeningStaff(candidate, nations, new Random(seed),
                    observer ? scoutingCompetitions : null, observer ? null : coachOptions);
            }

            internal DateTime RecruitBirthDate(int id) => recruits[id].Candidate.BirthDate;

            private static Dictionary<int, (int Id, string NameKey, string Icon, string NameChinese)> ReadScoutingCompetitions(
                LuaTable competitions, Game game, HashSet<int> functions)
            {
                var result = new Dictionary<int, (int Id, string NameKey, string Icon, string NameChinese)>();
                string gameCode = game.ToString();
                competitions.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                    {
                        if (row.Get<string>("type") != gameCode + "LEAGUE" || row.Get<string>("game") != gameCode)
                            return;
                        int division = Array.IndexOf(Divisions, row.Get<string>("division"));
                        int level = Integer(row, "level", $"CfgCompetition[{id}]");
                        if (division < 1 || level is < 1 or > 9 || !functions.Contains(10 * division + level))
                            return;
                        string nameKey = row.Get<string>("name"), icon = row.Get<string>("icon");
                        string nameChinese = row.Get<string>("nameCN");
                        if (string.IsNullOrEmpty(nameKey) || string.IsNullOrEmpty(icon) || string.IsNullOrEmpty(nameChinese) ||
                            !result.TryAdd(10 * division + level, (id, nameKey, icon, nameChinese)))
                            throw new InvalidDataException($"CfgCompetition[{id}] has invalid or duplicate scouting league data.");
                    }
                });
                if (result.Count != functions.Count)
                    throw new InvalidDataException($"Missing scouting leagues for functions {string.Join(", ", functions.Except(result.Keys))}.");
                return result;
            }

            private static int[] RequiredIds(LuaTable row, string key, string context)
            {
                int[] ids = Integers(row, key, context);
                return ids.Length > 0 && ids.All(id => id > 0) ? ids :
                    throw new InvalidDataException($"{context}.{key} must have positive IDs.");
            }

            private static (int Min, int Max) Limits(LuaTable row, string key, string context)
            {
                int min = Integer(row, key + "Min", context), max = Integer(row, key + "Max", context);
                return min >= 0 && min <= max && max < int.MaxValue ? (min, max) :
                    throw new InvalidDataException($"{context}.{key} has invalid limits.");
            }
        }
    }
}
