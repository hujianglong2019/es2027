using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Plan = ESportsClub.Club.LegacyOpeningCoachOptions.TrainingPlan;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTraining
    {
        private static readonly string[] MobaPositions = { "Top", "Jungle", "Mid", "Adc", "Support" };
        private static readonly IReadOnlyList<float> NoFacilityBonus = Array.AsReadOnly(new float[MobaPositions.Length]);
        private static readonly Lazy<Rules> TrainingRules = new(() => new Rules());
        private readonly Dictionary<int, float> recoveryCredits = new();

        private sealed class Rules
        {
            internal readonly Plan[] MobaInitial, FpsInitial;
            internal readonly (int Threshold, float Factor)[] Age, Third;
            internal readonly Dictionary<int, float> TraitBonus = new();
            internal readonly int RecoveryDays;

            internal Rules()
            {
                using var lua = new LuaEnv();
                using var common = LuaConfigLoader.LoadTable(lua, Asset("Configuration/Lua/global_params.lua"), "CfgCommon");
                using var recovery = Table(common, "baseEnduranceRecover", "CfgCommon");
                RecoveryDays = Integer(recovery, "value", "baseEnduranceRecover");
                using var scope = LuaConfigLoader.LoadScope(lua, Asset("Configuration/LegacyOpening/CfgTraining.lua"));
                using var plans = Table(scope, "CfgTraining", "CfgTraining.lua");
                MobaInitial = InitialPlans(common, plans, "initialTrainingPlanMOBA");
                FpsInitial = InitialPlans(common, plans, "initialTrainingPlanFPS");
                Age = Coefficients(scope, "CfgTrainingAgeEffect", "trainingEffect");
                Third = Coefficients(scope, "CfgTopHighAbility", "num");

                using var members = LuaConfigLoader.LoadScope(lua, Asset("Configuration/LegacyOpening/CfgTeamMember.lua"));
                using var effects = Table(members, "CfgTeamMemberEffect", "CfgTeamMember.lua");
                using var traits = Table(members, "CfgTeamMemberCharacteristic", "CfgTeamMember.lua");
                traits.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                    {
                        float bonus = 0f;
                        foreach (int effect in Integers(row, "effect", $"CfgTeamMemberCharacteristic[{id}]"))
                        {
                            using var entry = Table(effects, effect, "CfgTeamMemberEffect");
                            if (entry.Get<string>("type") != "trainingAdd")
                                continue;
                            using var values = Table(entry, "param", $"CfgTeamMemberEffect[{effect}]");
                            bonus += (float)Number(values, 1, "trainingAdd");
                        }
                        if (bonus != 0f)
                            TraitBonus.Add(id, bonus);
                    }
                });
            }

            private static TextAsset Asset(string path) => Resources.Load<TextAsset>(path) ??
                throw new InvalidDataException($"Training configuration {path} is missing.");

            private static Plan[] InitialPlans(LuaTable common, LuaTable plans, string key)
            {
                using var initial = Table(common, key, "CfgCommon");
                return Integers(initial, "value", key).Select(id =>
                {
                    using var row = Table(plans, id, "CfgTraining");
                    return new Plan(id, row);
                }).ToArray();
            }

            private static (int, float)[] Coefficients(LuaTable scope, string name, string factor)
            {
                using var rows = Table(scope, name, "CfgTraining.lua");
                var values = new SortedDictionary<int, float>();
                rows.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                        values.Add(id, (float)Number(row, factor, $"{name}[{id}]"));
                });
                return values.Select(pair => (pair.Key, pair.Value)).ToArray();
            }
        }

        internal sealed class ActivePlan
        {
            internal int MemberId { get; }
            internal int PlanId => Definition.Id;
            internal Plan Definition { get; }
            internal DateTime Started { get; }
            internal DateTime EndsOn => Started.AddDays(Definition.Days);
            internal int CoachId { get; set; }
            internal bool WithCoach => CoachId != 0;
            internal IReadOnlyList<float> Before { get; }
            internal float EventMultiplier { get; set; } = 1f;

            internal ActivePlan(int memberId, Plan plan, DateTime started, int coachId, IReadOnlyList<float> before) =>
                (MemberId, Definition, Started, CoachId, Before) = (memberId, plan, started, coachId, before);
        }

        internal sealed class Completion
        {
            internal int MemberId { get; }
            internal string MemberName { get; }
            internal int PlanId { get; }
            internal DateTime Started { get; }
            internal IReadOnlyList<float> Before { get; }
            internal IReadOnlyList<float> After { get; }
            internal IReadOnlyList<float> FacilityBonus { get; }
            internal IReadOnlyList<float> AgingReduction { get; }

            internal Completion(int id, string name, int planId, DateTime started,
                IReadOnlyList<float> before, IReadOnlyList<float> after, IReadOnlyList<float> facilityBonus,
                IReadOnlyList<float> agingReduction) =>
                (MemberId, MemberName, PlanId, Started, Before, After, FacilityBonus, AgingReduction) =
                (id, name, planId, started, before, after, facilityBonus, agingReduction);
        }

        // Report order is the lineup at delivery, even if a player later leaves. A finisher's
        // before/after values already live in Completion and are not duplicated in the checkpoint.
        [Serializable]
        internal struct ReportPlayer
        {
            public int id;
            public string name;
            public float[] attributes;
            public bool training;

            internal ReportPlayer Copy()
            {
                var result = this;
                if (attributes != null) result.attributes = (float[])attributes.Clone();
                return result;
            }
        }

        internal sealed class Report
        {
            internal const int HistoryDays = 30;
            internal bool IsRecent(DateTime day) => Day <= day.Date && Day >= day.Date.AddDays(-HistoryDays);
            internal DateTime Day { get; }
            internal IReadOnlyList<Completion> Completions { get; }
            internal IReadOnlyList<ReportPlayer> Players { get; }
            internal bool IsRead { get; set; }
            internal bool IsAcknowledged { get; set; }

            internal bool HistoryOnly { get; }

            internal Report(DateTime day, Completion[] completions, bool read = false, bool acknowledged = false,
                bool historyOnly = false, ReportPlayer[] players = null)
            {
                (Day, Completions, IsRead, IsAcknowledged, HistoryOnly) =
                    (day, Array.AsReadOnly(completions), read, acknowledged, historyOnly);
                // Older reports have no roster. Never fill past results with today's lineup.
                if (players == null || players.Length == 0)
                    players = completions.Select(item => new ReportPlayer { id = item.MemberId }).ToArray();
                var ids = players.Select(player => player.id).ToHashSet();
                if (ids.Count != players.Length || completions.Any(result => !ids.Contains(result.MemberId)))
                    throw new InvalidDataException("Invalid training report lineup.");
                var finished = completions.Select(item => item.MemberId).ToHashSet();
                var snapshot = new ReportPlayer[players.Length];
                for (int i = 0; i < players.Length; ++i)
                {
                    var player = players[i];
                    if (finished.Contains(player.id))
                        snapshot[i] = new ReportPlayer { id = player.id };
                    else
                    {
                        if (string.IsNullOrWhiteSpace(player.name))
                            throw new InvalidDataException("Invalid training report player.");
                        snapshot[i] = player;
                        snapshot[i].attributes = SavedAbilities(player.attributes).ToArray();
                    }
                }
                Players = Array.AsReadOnly(snapshot);
            }
        }

        [Serializable]
        internal sealed class Saved
        {
            public long throughTicks;
            public int recovery;
            public PlayerEntry[] players;
            public CourseEntry[] courses;
            public ReportEntry[] reports;
        }

        [Serializable]
        internal struct PlayerEntry
        {
            public int id, endurance;
            public long lastTrainingTicks;
            public PotentialEntry potential;
            public float experience, recoveryCredit;
            public float[] abilities;
            public Benchmark[] benchmarks;
        }

        [Serializable]
        internal struct Benchmark
        {
            public long ticks;
            public float[] values;

            internal Benchmark(DateTime day, IReadOnlyList<float> values)
            {
                ticks = day.Ticks;
                this.values = values.ToArray();
            }
        }

        private readonly Dictionary<int, Benchmark[]> benchmarks = new();

        private static Benchmark[] InitialBenchmarks(Member member, DateTime day) =>
            Enumerable.Range(0, 3).Select(_ => new Benchmark(day, member.Draft.Abilities)).ToArray();

        internal Benchmark BenchmarkFor(Member member, int period) =>
            benchmarks.TryGetValue(member.Id, out var saved)
                ? saved[period] : new Benchmark(through, member.Draft.Abilities);

        // TrainingData.RecordData samples before daily training. Show live differences from those anchors.
        private void RecordBenchmarks(Member member)
        {
            if (!benchmarks.TryGetValue(member.Id, out var periods))
                benchmarks.Add(member.Id, periods = InitialBenchmarks(member, through.AddDays(-1)));
            if (through.DayOfWeek == DayOfWeek.Friday)
                periods[0] = new Benchmark(through, member.Draft.Abilities);
            if (through.Day == 1)
                periods[1] = new Benchmark(through, member.Draft.Abilities);
            if (through.DayOfYear == 1)
                periods[2] = new Benchmark(through, member.Draft.Abilities);
        }

        [Serializable]
        internal struct CourseEntry
        {
            public int id, planId, coachId;
            public long startedTicks;
            public bool withCoach;
            public float[] before;
            public float eventMultiplier;
        }

        [Serializable]
        internal struct ReportEntry
        {
            public long dayTicks;
            public bool read, acknowledged, historyOnly;
            public CompletionEntry[] completions;
            public ReportPlayer[] players;
        }

        [Serializable]
        internal struct CompletionEntry
        {
            public int id, planId;
            public long startedTicks;
            public string name;
            public float[] before, after, facilityBonus, agingReduction;
        }

        private readonly LegacyOpeningLeague league;
        private readonly int gameSeed;
        private readonly Dictionary<int, ActivePlan> active = new();
        private readonly List<Report> reports = new();
        private readonly Dictionary<int, DateTime> lastTraining = new();
        private DateTime through;
        private int recovery;

        internal LegacyOpeningTraining(LegacyOpeningLeague league, int gameSeed) =>
            (this.league, this.gameSeed, through) = (league, gameSeed, league.OpeningDate);

        internal IReadOnlyList<Plan> Plans => PlansOn(league.StaffDate);
        internal IReadOnlyList<Plan> PlansOn(DateTime day) => PlansFor(day, beforeDismissal: false);
        private IReadOnlyList<Plan> PlansFor(DateTime day, bool beforeDismissal)
        {
            var rules = TrainingRules.Value;
            var initial = league.GameType == Game.FPS ? rules.FpsInitial : rules.MobaInitial;
            var coaches = beforeDismissal ? league.CoachesBeforeDismissalOn(day) : league.CoachesOn(day);
            return initial.Concat(coaches.SelectMany(coach => coach.Staff.TrainingPlans))
                .GroupBy(plan => plan.Id).Select(group => group.First()).ToArray();
        }
        internal bool IsBasicPlan(int id)
        {
            var rules = TrainingRules.Value;
            var plans = league.GameType == Game.FPS ? rules.FpsInitial : rules.MobaInitial;
            return plans.Any(plan => plan.Id == id);
        }

        internal int GuidedCount => active.Values.Count(plan => plan.WithCoach);
        internal int UnreadCount => reports.Count(report => !report.IsRead);
        internal bool HasPending => reports.Any(report => !report.IsAcknowledged);
        internal ActivePlan GetActive(int memberId) => active.GetValueOrDefault(memberId);

        internal void ApplyMemberEventMultiplier(int memberId, float multiplier)
        {
            if (active.TryGetValue(memberId, out var course))
                course.EventMultiplier = multiplier;
        }
        internal Plan FindPlan(int planId) => Plans.FirstOrDefault(plan => plan.Id == planId);
        internal Plan FindPlanOn(int planId, DateTime day, bool beforeDismissal = false) =>
            PlansFor(day, beforeDismissal).FirstOrDefault(plan => plan.Id == planId);

        internal string StartBlock(int memberId, int planId, bool withCoach, DateTime day) =>
            StartBlockWithCoach(memberId, planId, withCoach ? league.CoachesOn(day).FirstOrDefault().Staff?.Id ?? -1 : 0, day);

        internal string StartBlockWithCoach(int memberId, int planId, int coachId, DateTime day)
        {
            if (league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || day.Date < through)
                return Localize("当前无法安排特训", "Training is unavailable now.");
            var member = league.AllPlayerMembers.FirstOrDefault(player => player.Id == memberId);
            if (member == null)
                return Localize("选手已离开俱乐部", "The player has left the club.");
            if (active.ContainsKey(memberId))
                return Localize("选手已有特训计划", "The player is already training.");
            if (league.RunningMobaDraft != null)
                return Localize("比赛进行中", "A match is in progress.");
            if (member.Draft.GetOverallAbility() >= member.Draft.Potential)
                return Localize("选手能力已达到当前潜力", "The player has reached their current potential.");
            var plan = FindPlanOn(planId, day);
            if (plan == null)
                return Localize("此特训方案尚未解锁", "This plan is still locked.");
            if (coachId != 0 && !league.CoachesOn(day).Any(coach => coach.Staff.Id == coachId))
                return Localize("此教练当前无法指导", "This coach is unavailable.");
            if (member.Draft.Endurance < plan.EnduranceCost)
                return Localize("选手体力不足", "Not enough stamina.");
            if (member.Experience < plan.ExperienceCost)
                return Localize("选手经验不足", "Not enough XP.");
            return string.Empty;
        }

        internal bool TryStart(int memberId, int planId, bool withCoach, DateTime day) =>
            TryStartWithCoach(memberId, planId, withCoach ? league.CoachesOn(day).FirstOrDefault().Staff?.Id ?? -1 : 0, day);

        internal bool TryStartWithCoach(int memberId, int planId, int coachId, DateTime day)
        {
            if (league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || day.Date < through)
                return false;
            AdvanceThrough(day);
            if (StartBlockWithCoach(memberId, planId, coachId, day).Length != 0)
                return false;
            var member = league.AllPlayerMembers.First(player => player.Id == memberId);
            var plan = FindPlanOn(planId, day);
            league.ReplaceTrainingMember(member, member.Experience - plan.ExperienceCost, member.Draft.Abilities,
                member.Draft.Endurance - plan.EnduranceCost);
            active.Add(memberId, new ActivePlan(memberId, plan, day.Date, coachId, member.Draft.Abilities));
            return true;
        }

        internal bool TryStop(int memberId, DateTime day)
        {
            if (league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || day.Date < through ||
                league.RunningMobaDraft != null)
                return false;
            AdvanceThrough(day);
            if (!active.Remove(memberId))
                return false;
            lastTraining[memberId] = day.Date;
            return true;
        }

        internal void RemoveRetiredPlayer(int memberId)
        {
            active.Remove(memberId);
            recoveryCredits.Remove(memberId);
            lastTraining.Remove(memberId);
            benchmarks.Remove(memberId);
        }

        // EMGameAdvise uses the date the previous course ended or was stopped, even if
        // the result mail was muted and the 30-day history entry has already expired.
        internal bool NeedsTraining(LegacyOpeningLeague.LeagueMember member, DateTime day) =>
            !active.ContainsKey(member.Id) && member.Experience > 6 && member.Draft.Endurance > 4 &&
            member.Draft.GetOverallAbility() < member.Draft.Potential &&
            (day.Date - lastTraining.GetValueOrDefault(member.Id)).Days >= 60;

        internal void DetachCoach(int coachId)
        {
            foreach (var course in active.Values.Where(course => course.CoachId == coachId))
                course.CoachId = 0;
        }

        internal void AdvanceThrough(DateTime day)
        {
            if (league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || day.Date <= through)
                return;
            var rules = TrainingRules.Value;
            while (through < day.Date)
            {
                through = through.AddDays(1);
                var members = league.AllPlayerMembers.OrderBy(member => member.Id).ToArray();
                foreach (int id in potentials.Keys.Except(members.Select(member => member.Id)).ToArray())
                    potentials.Remove(id);
                foreach (int id in benchmarks.Keys.Except(members.Select(member => member.Id)).ToArray())
                    benchmarks.Remove(id);
                foreach (int id in active.Keys.Except(members.Select(member => member.Id)).ToArray())
                    active.Remove(id);
                var availableCoaches = league.StaffBeforeRetirementOn(LegacyOpeningStaff.Role.Coach, through)
                    .Select(item => item.Staff.Id).ToHashSet();
                foreach (var course in active.Values)
                    if (course.WithCoach && !availableCoaches.Contains(course.CoachId))
                        course.CoachId = 0;

                bool recover = --recovery <= 0;
                if (recover)
                    recovery = rules.RecoveryDays;
                var completions = new List<Completion>();
                foreach (var member in members)
                {
                    var draft = member.Draft;
                    AdvancePotential(member, through);
                    RecordBenchmarks(member);
                    int endurance = recover ? RecoverEndurance(member, through) : draft.Endurance;
                    var abilities = draft.Abilities;
                    if (active.TryGetValue(member.Id, out var course))
                    {
                        if (through >= course.EndsOn)
                        {
                            active.Remove(member.Id);
                            lastTraining[member.Id] = through;
                            var bonus = CompleteFacilityTraining(course, draft, through);
                            abilities = bonus.Abilities;
                            string name = PlayerName(member);
                            var reduction = league.Aging.GetTrainingAgingReduction(member.Id, course.Started, through);
                            completions.Add(new Completion(member.Id, name,
                                course.PlanId, course.Started, course.Before, abilities, bonus.Added, reduction));
                        }
                        else
                            abilities = Train(member, course, through, rules);
                    }
                    if (endurance != draft.Endurance || abilities != draft.Abilities)
                        league.ReplaceTrainingMember(member, member.Experience, abilities, endurance);
                }
                // Mail preferences affect delivery only. Keep the same completion snapshot for the training screen.
                if (completions.Count != 0)
                {
                    bool muted = !league.Settings.IsEmailEnabled(Email.PlayerTrainingResult);
                    var players = muted ? null : league.AllPlayerMembers.Select(member => new ReportPlayer
                    {
                        id = member.Id, name = PlayerName(member), training = active.ContainsKey(member.Id),
                        attributes = member.Draft.Abilities.ToArray()
                    }).ToArray();
                    reports.Add(new Report(through, completions.ToArray(), read: muted, acknowledged: muted,
                        historyOnly: muted, players: players));
                }
                foreach (var course in active.Values)
                    if (course.WithCoach && league.StaffRecruitment.RetiresOn(course.CoachId, through))
                        course.CoachId = 0;
                league.Aging.AdvanceOn(through);
                league.Injuries.AdvanceTo(through);
            }
            reports.RemoveAll(report => report.HistoryOnly && !report.IsRecent(through));
        }

        private int RecoverEndurance(Member member, DateTime day)
        {
            var (bedChance, bedGain) = league.Construction.RoomBonusOn("BedRoom", day);
            var (healthChance, healthGain) = league.Construction.RoomBonusOn("HealthCenter", day);
            int endurance = member.Draft.Endurance;
            int limit = member.Draft.Growth.Endurance;
            if (bedChance > 0f && FacilityRoll(gameSeed, member.Id, -1, day, day) <= bedChance)
            {
                float credit = recoveryCredits.GetValueOrDefault(member.Id) + bedGain;
                if (credit > 1f)
                {
                    endurance = Math.Min(limit, endurance + 1);
                    credit -= 1f;
                }
                recoveryCredits[member.Id] = credit;
            }
            if (endurance <= 3 && healthChance > 0f && FacilityRoll(gameSeed, member.Id, -2, day, day) <= healthChance)
                endurance += (int)healthGain;
            return Math.Min(limit, endurance + 1);
        }

        private (IReadOnlyList<float> Abilities, IReadOnlyList<float> Added) CompleteFacilityTraining(
            ActivePlan course, LegacyStarterRoster.Starter player, DateTime day)
        {
            var effect = league.Construction.GetTrainingEffectOn(day);
            if (effect.Chance == 0f || FacilityRoll(gameSeed, course.MemberId, course.PlanId, course.Started, day) > effect.Chance)
                return (player.Abilities, NoFacilityBonus);

            float[] abilities = player.Abilities.ToArray();
            float[] added = new float[abilities.Length];
            // EMTrainingManager checks potential before each attribute, in order, and can cross it on the final add.
            for (int index = 0; index < abilities.Length; index++)
            {
                if (player.Potential <= AbilityTotal(abilities))
                    continue;
                abilities[index] += (player.Abilities[index] - course.Before[index]) * effect.Growth;
                added[index] = abilities[index] - player.Abilities[index];
            }
            return (Array.AsReadOnly(abilities), Array.AsReadOnly(added));
        }

        internal static float FacilityRoll(int seed, int memberId, int planId, DateTime start, DateTime end)
        {
            unchecked
            {
                int courseSeed = seed ^ 0x17E4B0F5;
                courseSeed = courseSeed * 397 ^ memberId;
                courseSeed = courseSeed * 397 ^ planId;
                courseSeed = courseSeed * 397 ^ (int)(start.Ticks / TimeSpan.TicksPerDay);
                courseSeed = courseSeed * 397 ^ (int)(end.Ticks / TimeSpan.TicksPerDay);
                return (float)new System.Random(courseSeed).NextDouble();
            }
        }

        private static float AbilityTotal(float[] abilities)
        {
            float total = 0f;
            foreach (float ability in abilities)
                total += ability;
            return total;
        }

        internal float CoachBonus(Member member, int coachId) => CalculateCoachBonus(member, coachId, 0);

        internal float BonusWithAdditionalTrainee(Member member, int coachId) => CalculateCoachBonus(member, coachId, 1);

        private float CalculateCoachBonus(Member member, int coachId, int additionalTrainees)
        {
            int others = active.Values.Count(item => item.CoachId == coachId && item.MemberId != member.Id);
            return CoachEffectForCount(member, coachId, others + 1 + additionalTrainees);
        }

        // UIStaffHead uses the count on the card. A candidate only joins the count when selected.
        internal float CoachEffectForCount(Member member, int coachId, int count)
        {
            var positions = league.GameType == Game.FPS ? LegacyStarterRoster.FpsSlots : MobaPositions;
            int position = Array.IndexOf(positions, member.Draft.Positions[0]);
            if (position < 0 || league.TrainingCoach(coachId) is not { } instructor)
                return 0f;
            return Math.Clamp(instructor.Abilities[position] * 0.003f - 0.06f * Math.Max(0, count - 1), 0f, 0.3f);
        }

        private IReadOnlyList<float> Train(Member member, ActivePlan course, DateTime day, Rules rules)
        {
            var draft = member.Draft;
            int age = day.Year - draft.PlayerIdentity.BirthDate.Year;
            var plan = course.Definition;
            float ageFactor = age >= plan.MinAge && age <= plan.MaxAge ? plan.AgeEffect :
                Coefficient(rules.Age, age, true);
            float injuryFactor = league.Injuries.GetHealth(member.Id).TrainingFactor;
            float traits = 1f;
            foreach (int trait in draft.Growth.Traits)
                traits += rules.TraitBonus.GetValueOrDefault(trait);
            float coach = CoachBonus(member, course.CoachId);
            float[] abilities = draft.Abilities.ToArray();
            for (int index = 0; index < abilities.Length; index++)
            {
                if (abilities[index] >= 100f)
                {
                    abilities[index] = 100f;
                    continue;
                }
                float third = abilities.OrderByDescending(value => value).ElementAt(2);
                float growth = plan.Factors[index] / plan.Days * Coefficient(rules.Third, third, false)
                    * ageFactor * injuryFactor * (1f + traits + coach) * course.EventMultiplier;
                if (draft.Potential > AbilityTotal(abilities))
                    abilities[index] += growth;
            }
            return Array.AsReadOnly(abilities);
        }

        private static float Coefficient((int Threshold, float Factor)[] rows, float value, bool inclusive)
        {
            foreach (var row in rows)
            {
                if (value < row.Threshold || (inclusive && value == row.Threshold))
                    return row.Factor;
            }
            return 1f;
        }

        internal IReadOnlyList<LegacyOpeningMatchDevelopment> RecordGame(LegacyOpeningMobaResult result)
        {
            AdvanceThrough(result.Fixture.Date);
            var opponent = league.GetMatchTeam(result.Fixture.Team2Id);
            var players = result.Statistics.Player.Select(player =>
                (player.MemberId, MatchRating(player.Kills, player.Deaths, player.Assists), player.Kills)).ToArray();
            return RecordMatchDevelopment(result.WinnerSide == 0,
                opponent.Members.Max(member => member.Draft.GetOverallAbility()), players);
        }

        internal IReadOnlyList<LegacyOpeningMatchDevelopment> RecordGame(LegacyOpeningFpsMatchResult result)
        {
            AdvanceThrough(result.Fixture.Date);
            var players = result.Statistics.Players.Where(player => player.Side == 0)
                .Select(player => (player.MemberId, MatchRating(player.Kills, player.Deaths, player.Assists), player.Kills)).ToArray();
            float enemyAbility = result.Statistics.Players.Where(player => player.Side == 1).Max(player => player.OverallAbility);
            return RecordMatchDevelopment(result.Statistics.WinnerSide == 0, enemyAbility, players);
        }

        private IReadOnlyList<LegacyOpeningMatchDevelopment> RecordMatchDevelopment(bool won, float enemyAbility,
            IReadOnlyList<(int MemberId, float Rating, int Kills)> players)
        {
            var members = league.PlayerTeam.Members.ToDictionary(member => member.Id);
            var changes = new List<LegacyOpeningMatchDevelopment>(players.Count);
            foreach (var result in players)
            {
                if (!members.Remove(result.MemberId, out var member))
                    continue;

                RecordPotentialGame(member.Id, result.Kills, won);
                int rank = 1 + players.Count(other => other.Rating > result.Rating);
                float experience = member.Draft.GetOverallAbility() > enemyAbility + 240f ? 0f : 0.34f;
                experience *= 1f + (rank <= 2 ? 0.5f : 0f) + (won && rank == 1 ? 0.5f : 0f) + (won ? 0.5f : 0f);
                float nextExperience = Math.Min(member.Draft.Growth.ExperienceMax, member.Experience + experience);
                int nextEndurance = Math.Max(0, member.Draft.Endurance - 1);
                changes.Add(new LegacyOpeningMatchDevelopment(member.Id, member.Draft.Endurance, nextEndurance,
                    member.Experience, nextExperience, member.Draft.Growth.Endurance, member.Draft.Growth.ExperienceMax));
                league.ReplaceTrainingMember(member, nextExperience, member.Draft.Abilities, nextEndurance);
            }
            return changes.AsReadOnly();
        }

        // EMMatch.DMatchResultPerson uses this rating for settlement in both game modes.
        internal static float MatchRating(int kills, int deaths, int assists) =>
            (kills + assists) / (float)(deaths + 1);

        private static string PlayerName(Member member)
        {
            var identity = member.Draft.PlayerIdentity;
            if (!string.IsNullOrWhiteSpace(identity.Nickname))
                return identity.Nickname;
            return !string.IsNullOrWhiteSpace(identity.Name) ? identity.Name : $"选手 {member.Id}";
        }

        internal IEnumerable<Report> RecentResults(int memberId, DateTime day) => reports
            .Where(report => report.IsRecent(day) &&
                report.Completions.Any(result => result.MemberId == memberId))
            .OrderByDescending(report => report.Day);

        internal IEnumerable<Report> Visible(DateTime day) => reports
            .Where(report => !report.HistoryOnly && report.Day <= day.Date &&
                (!report.IsAcknowledged || report.IsRecent(day)))
            .OrderByDescending(report => report.Day);

        internal void MarkRead(Report report)
        {
            if (reports.Contains(report))
                report.IsRead = true;
        }

        internal bool TryAcknowledge(Report report)
        {
            if (!reports.Contains(report) || report.IsAcknowledged)
                return false;
            report.IsRead = report.IsAcknowledged = true;
            return true;
        }

        internal Saved Capture(DateTime day)
        {
            var owned = league.AllPlayerMembers.OrderBy(member => member.Id).ToArray();
            return new Saved
            {
                throughTicks = through.Ticks,
                recovery = recovery,
                players = owned.Select(member => new PlayerEntry
                {
                    id = member.Id, endurance = member.Draft.Endurance, experience = member.Experience,
                    potential = PotentialFor(member.Id),
                    lastTrainingTicks = lastTraining.GetValueOrDefault(member.Id).Ticks,
                    recoveryCredit = recoveryCredits.GetValueOrDefault(member.Id),
                    benchmarks = benchmarks.TryGetValue(member.Id, out var periods)
                        ? periods.Select(item => new Benchmark(new DateTime(item.ticks), item.values)).ToArray()
                        : InitialBenchmarks(member, through),
                    abilities = member.Draft.Abilities.ToArray()
                }).ToArray(),
                courses = owned.Select(member => GetActive(member.Id)).Where(course => course != null)
                    .Select(course => new CourseEntry
                    {
                        id = course.MemberId, planId = course.PlanId, startedTicks = course.Started.Ticks,
                        withCoach = course.WithCoach, coachId = course.CoachId,
                        before = course.Before.ToArray(), eventMultiplier = course.EventMultiplier
                    }).ToArray(),
                reports = reports.Select(report => new ReportEntry
                {
                    dayTicks = report.Day.Ticks, read = report.IsRead, acknowledged = report.IsAcknowledged,
                    historyOnly = report.HistoryOnly,
                    players = report.Players.Select(player => player.Copy()).ToArray(),
                    completions = report.Completions.Select(result => new CompletionEntry
                    {
                        id = result.MemberId, planId = result.PlanId, name = result.MemberName,
                        startedTicks = result.Started.Ticks, before = result.Before.ToArray(), after = result.After.ToArray(),
                        facilityBonus = result.FacilityBonus.ToArray(), agingReduction = result.AgingReduction.ToArray()
                    }).ToArray()
                }).ToArray()
            };
        }

        internal void Restore(Saved saved, DateTime day)
        {
            // Unity's JsonUtility may deserialize a missing object as an empty instance.
            if (saved == null || (saved.throughTicks == 0 && (saved.players?.Length ?? 0) == 0))
            {
                through = day.Date;
                return;
            }
            DateTime restoredThrough = SavedDay(saved.throughTicks, day);
            if (active.Count != 0 || reports.Count != 0)
                throw new InvalidOperationException("Restore training only into a fresh opening club.");
            var owned = league.AllPlayerMembers.ToDictionary(member => member.Id);
            if (saved.players == null || saved.players.Length != owned.Count ||
                saved.players.Select(entry => entry.id).Distinct().Count() != owned.Count ||
                saved.recovery < 0 || saved.recovery > TrainingRules.Value.RecoveryDays)
                throw new InvalidDataException("Invalid opening training roster.");

            foreach (var entry in saved.players)
            {
                if (!owned.TryGetValue(entry.id, out var member) || !float.IsFinite(entry.experience) ||
                    entry.experience < 0f || entry.experience > member.Draft.Growth.ExperienceMax ||
                    entry.endurance < 0 || entry.endurance > member.Draft.Growth.Endurance ||
                    !float.IsFinite(entry.recoveryCredit) || entry.recoveryCredit is < 0f or > 1f)
                    throw new InvalidDataException("Invalid opening player development.");
                if (entry.lastTrainingTicks != 0)
                    lastTraining[member.Id] = SavedDay(entry.lastTrainingTicks, restoredThrough);
                var abilities = SavedAbilities(entry.abilities);
                // Older slots have no period history. Start at the restored values, never at a guessed opening value.
                if (entry.benchmarks is { Length: > 0 } periods)
                {
                    if (periods.Length != 3)
                        throw new InvalidDataException("Invalid training benchmark count.");
                    int daysSinceFriday = ((int)restoredThrough.DayOfWeek - (int)DayOfWeek.Friday + 7) % 7;
                    if (periods[0].ticks < restoredThrough.AddDays(-daysSinceFriday).Ticks ||
                        periods[1].ticks < restoredThrough.AddDays(1 - restoredThrough.Day).Ticks ||
                        periods[2].ticks < restoredThrough.AddDays(1 - restoredThrough.DayOfYear).Ticks)
                        throw new InvalidDataException("Expired training benchmark.");
                    benchmarks.Add(entry.id, periods.Select(item =>
                        new Benchmark(SavedDay(item.ticks, restoredThrough), SavedAbilities(item.values))).ToArray());
                }
                else
                    benchmarks.Add(entry.id, Enumerable.Range(0, 3)
                        .Select(_ => new Benchmark(restoredThrough, abilities)).ToArray());
                var restored = RestorePotential(member, entry.potential, restoredThrough);
                league.ReplaceOwnedMember(member, restored.WithDevelopment(entry.experience,
                    restored.Draft.WithTraining(abilities, entry.endurance)));
                if (entry.recoveryCredit > 0f)
                    recoveryCredits.Add(entry.id, entry.recoveryCredit);
            }
            foreach (var entry in saved.courses ?? Array.Empty<CourseEntry>())
            {
                DateTime started = SavedDay(entry.startedTicks, restoredThrough);
                var plan = FindPlanOn(entry.planId, started, beforeDismissal: true);
                int coachId = entry.coachId == 0 && entry.withCoach ? league.Coach?.Staff.Id ?? -1 : entry.coachId;
                if (!owned.ContainsKey(entry.id) || plan == null || started.AddDays(plan.Days) <= restoredThrough ||
                    (coachId != 0 && !league.CoachesOn(started).Any(coach => coach.Staff.Id == coachId)) ||
                    !float.IsFinite(entry.eventMultiplier) || entry.eventMultiplier < 0f ||
                    !active.TryAdd(entry.id, new ActivePlan(entry.id, plan, started, coachId, SavedAbilities(entry.before))
                    { EventMultiplier = entry.eventMultiplier == 0f ? 1f : entry.eventMultiplier }))
                    throw new InvalidDataException("Invalid opening training course.");
            }
            var dates = new HashSet<DateTime>();
            foreach (var entry in saved.reports ?? Array.Empty<ReportEntry>())
            {
                DateTime delivered = SavedDay(entry.dayTicks, restoredThrough);
                if (!dates.Add(delivered) || (entry.acknowledged && !entry.read) ||
                    (entry.historyOnly && !entry.acknowledged) ||
                    entry.completions == null || entry.completions.Length == 0 ||
                    entry.completions.Select(result => result.id).Distinct().Count() != entry.completions.Length)
                    throw new InvalidDataException("Invalid opening training report.");
                var completions = entry.completions.Select(result =>
                {
                    DateTime started = SavedDay(result.startedTicks, delivered);
                    var plan = FindPlanOn(result.planId, started, beforeDismissal: true);
                    if (plan == null || started.AddDays(plan.Days) != delivered || string.IsNullOrWhiteSpace(result.name))
                        throw new InvalidDataException("Invalid opening training completion.");
                    return new Completion(result.id, result.name, plan.Id, started,
                        SavedAbilities(result.before), SavedAbilities(result.after), SavedFacilityBonus(result.facilityBonus),
                        result.agingReduction is { Length: > 0 } ? SavedAbilities(result.agingReduction) : Array.Empty<float>());
                }).ToArray();
                // Earlier checkpoints have no per-player lastTrainingTicks. Retained reports
                // can still recover the most recent completion without overwriting a later stop.
                foreach (var result in completions)
                    if (owned.ContainsKey(result.MemberId) && lastTraining.GetValueOrDefault(result.MemberId) < delivered)
                        lastTraining[result.MemberId] = delivered;
                reports.Add(new Report(delivered, completions, entry.read, entry.acknowledged, entry.historyOnly, entry.players));
            }
            through = restoredThrough;
            recovery = saved.recovery;
        }

        private DateTime SavedDay(long ticks, DateTime latest)
        {
            if (ticks < league.OpeningDate.Ticks || ticks > latest.Date.Ticks || ticks % TimeSpan.TicksPerDay != 0)
                throw new InvalidDataException("Invalid opening training date.");
            return new DateTime(ticks);
        }

        private static IReadOnlyList<float> SavedAbilities(float[] abilities)
        {
            if (abilities == null || abilities.Length != MobaPositions.Length ||
                abilities.Any(ability => !float.IsFinite(ability) || ability < 0f))
                throw new InvalidDataException("Invalid opening training abilities.");
            return Array.AsReadOnly((float[])abilities.Clone());
        }

        private static IReadOnlyList<float> SavedFacilityBonus(float[] bonus)
        {
            if (bonus == null || bonus.Length == 0)
                return NoFacilityBonus;
            if (bonus.Length != MobaPositions.Length || bonus.Any(value => !float.IsFinite(value)))
                throw new InvalidDataException("Invalid opening training room bonus.");
            return Array.AsReadOnly((float[])bonus.Clone());
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningTraining training;
        internal LegacyOpeningTraining Training => training ??= new LegacyOpeningTraining(this, gameSeed);

        internal void ReplaceTrainingMember(LeagueMember member, float experience, IReadOnlyList<float> abilities, int endurance)
        {
            ReplaceOwnedMember(member, member.WithDevelopment(experience, member.Draft.WithTraining(abilities, endurance)));
        }

        internal void ReplaceOwnedMember(LeagueMember member, LeagueMember updated)
        {
            var team = PlayerTeam;
            var lineup = team.Members.ToArray();
            int index = Array.IndexOf(lineup, member);
            if (index >= 0)
            {
                lineup[index] = updated;
                PlayerSlot = team.WithMembers(lineup);
            }
            else if (Reserves.Contains(member))
                Recruitment.ExchangeReserve(member, updated);
        }
    }
}
