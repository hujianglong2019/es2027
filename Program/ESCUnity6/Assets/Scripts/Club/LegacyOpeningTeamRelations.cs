using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;
using Activity = ESportsClub.Club.LegacyOpeningCoachOptions.TeamActivity;
using ActivityType = ESportsClub.Club.LegacyOpeningCoachOptions.ActivityType;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTeamRelations
    {
        internal enum RelationState { Bad = -2, Indifferent = -1, Normal = 0, Friendly = 1, Close = 2 }
        internal enum MoraleState { Poor = -2, Bad = -1, Normal = 0, Good = 1, High = 2 }
        internal enum EmotionState { Excited, Calm, Low, Sad }

        private sealed class Rules
        {
            internal readonly Activity[] Initial;
            internal readonly Dictionary<int, Activity> Activities = new();
            internal readonly (int Above, int Morale)[] Endurance;
            internal readonly float StarterAppearance, ReserveAppearance;

            internal Rules()
            {
                using var lua = new LuaEnv();
                using var common = LuaConfigLoader.LoadTable(lua, Asset("Configuration/Lua/global_params.lua"), "CfgCommon");
                using var initial = Table(common, "initialTeamBuilding", "CfgCommon");
                using var staff = LuaConfigLoader.LoadScope(lua, Asset("Configuration/LegacyOpening/CfgStaff.lua"));
                using var rows = Table(staff, "CfgTeamBuilding", "CfgStaff.lua");
                rows.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                        Activities.Add(id, new Activity(id, row));
                });
                Initial = Integers(initial, "value", "initialTeamBuilding").Select(id => Activities[id]).ToArray();
                using var starter = Table(common, "memberStartAppearRate", "CfgCommon");
                using var reserve = Table(common, "memberBenchAppearRate", "CfgCommon");
                StarterAppearance = (float)Number(starter, "value", "memberStartAppearRate");
                ReserveAppearance = (float)Number(reserve, "value", "memberBenchAppearRate");
                using var members = LuaConfigLoader.LoadScope(lua, Asset("Configuration/LegacyOpening/CfgTeamMember.lua"));
                const string key = "CfgTeamMemberEnduranceMorale";
                using var bands = Table(members, key, "CfgTeamMember.lua");
                Endurance = Enumerable.Range(1, bands.Length).Select(index =>
                {
                    using var band = Table(bands, index, key);
                    return (Integer(band, "endurance", key), Integer(band, "morale", key));
                }).ToArray();
            }

            private static TextAsset Asset(string path) => Resources.Load<TextAsset>(path) ??
                throw new InvalidDataException($"Team relations configuration {path} is missing.");
        }

        internal sealed class Plan
        {
            internal int Id { get; }
            internal Activity Activity { get; }
            internal IReadOnlyList<int> MemberIds { get; }
            internal DateTime Started { get; }
            internal DateTime EndsOn => Started.AddDays(Activity.Days);

            internal Plan(int id, Activity activity, IEnumerable<int> members, DateTime started) =>
                (Id, Activity, MemberIds, Started) = (id, activity, Array.AsReadOnly(members.ToArray()), started);
        }

        [Serializable]
        internal struct MoraleChange
        {
            public int MemberId;
            public MoraleState Before, After;
            public float Amount;
            public bool Diminished;

            internal MoraleChange(int memberId, MoraleState before, MoraleState after, float amount, bool diminished) =>
                (MemberId, Before, After, Amount, Diminished) = (memberId, before, after, amount, diminished);
        }

        [Serializable]
        internal struct RelationChange
        {
            public int FirstId, SecondId;
            public float Before, After;

            internal RelationChange(int firstId, int secondId, float before, float after) =>
                (FirstId, SecondId, Before, After) = (firstId, secondId, before, after);
        }

        internal sealed class Result
        {
            internal int Id { get; }
            internal DateTime Day { get; }
            internal Activity Activity { get; }
            internal bool Success { get; }
            internal IReadOnlyList<int> MemberIds { get; }
            internal IReadOnlyList<string> MemberNames { get; }
            internal IReadOnlyList<MoraleChange> MoraleChanges { get; }
            internal IReadOnlyList<RelationChange> RelationChanges { get; }
            internal float RelationDelta { get; }
            internal MediationChange Mediation { get; }
            internal bool IsRead { get; set; }
            internal bool IsAcknowledged { get; set; }
            internal Email EmailType => EmailFor(Activity.Type);

            internal Result(int id, Activity activity, DateTime day, bool success, int[] members, string[] names,
                MoraleChange[] morale, RelationChange[] relations, float relationDelta, MediationChange mediation, bool read, bool acknowledged)
            {
                (Id, Activity, Day, Success, RelationDelta, IsRead, IsAcknowledged) =
                    (id, activity, day, success, relationDelta, read, acknowledged);
                Mediation = mediation;
                MemberIds = Array.AsReadOnly(members);
                MemberNames = Array.AsReadOnly(names);
                MoraleChanges = Array.AsReadOnly(morale);
                RelationChanges = Array.AsReadOnly(relations);
            }
        }

        private static readonly Lazy<Rules> ActivityRules = new(() => new Rules());
        private readonly LegacyOpeningLeague league;
        private readonly int seed;
        private readonly List<Plan> plans = new();
        private readonly List<Result> results = new();
        private readonly Dictionary<(int First, int Second), float> distances = new();
        private readonly Dictionary<int, PlayerState> players = new();
        private DateTime through;
        private int nextId = 1;

        internal LegacyOpeningTeamRelations(LegacyOpeningLeague league, int seed) =>
            (this.league, this.seed, through) = (league, seed, league.OpeningDate);

        internal IReadOnlyList<Activity> Activities => ActivitiesOn(league.StaffDate);
        private IReadOnlyList<Activity> ActivitiesOn(DateTime day) => ActivityRules.Value.Initial
            .Concat(league.CoachesOn(day).SelectMany(coach => coach.Staff.TeamActivities))
            .GroupBy(activity => activity.Id).Select(group => group.First()).ToArray();

        internal IReadOnlyList<Plan> ActivePlans => plans.AsReadOnly();
        internal bool IsBusy(int memberId) => plans.Any(plan => plan.MemberIds.Contains(memberId));
        internal int UnreadCount => results.Count(result => !result.IsRead);
        internal bool HasPending => results.Any(result => !result.IsAcknowledged);

        internal IEnumerable<Result> Visible(DateTime day) => results
            .Where(result => result.Day <= day.Date && (!result.IsAcknowledged || result.Day >= day.Date.AddDays(-30)))
            .OrderByDescending(result => result.Day).ThenByDescending(result => result.Id);

        internal void MarkRead(Result result)
        {
            if (results.Contains(result))
                result.IsRead = true;
        }

        internal bool TryAcknowledge(Result result)
        {
            if (result == null || result.IsAcknowledged || !results.Contains(result))
                return false;
            result.IsRead = result.IsAcknowledged = true;
            return true;
        }

        internal float RelationValue(int first, int second)
        {
            if (first == second)
                return 0f;
            if (distances.TryGetValue(Pair(first, second), out float distance))
                return distance;
            var from = FindMember(first);
            var to = FindMember(second);
            if (from == null || to == null)
                return 0f;
            if (from.Relations.TryGetValue(second, out float existing))
                return existing;
            float difference = Math.Abs(from.Personality - to.Personality);
            return Math.Min(difference, 150f - difference);
        }

        internal RelationState GetRelation(int first, int second) => RelationValue(first, second) switch
        {
            <= 5f => RelationState.Close,
            <= 20f => RelationState.Friendly,
            <= 37.5f => RelationState.Normal,
            <= 67.5f => RelationState.Indifferent,
            _ => RelationState.Bad
        };

        internal EmotionState GetEmotion(int memberId) =>
            players.TryGetValue(memberId, out var player) && player.moodUntilTicks > through.Ticks ? player.emotion : EmotionState.Calm;

        internal bool HasDiscontent(int memberId) =>
            (players.TryGetValue(memberId, out var player) && player.concern != Concern.None) ||
            (salaryConcerns.TryGetValue(memberId, out var salary) && salary.Active);

        internal bool HasWaitingEmotion(int memberId) =>
            (players.TryGetValue(memberId, out var player) && LegacyWaiting(player)) ||
            (salaryConcerns.TryGetValue(memberId, out var salary) && salary.Active && salary.Waiting(through));

        private bool LegacyWaiting(PlayerState player) => player.concern != Concern.None &&
            (player.angry ? player.waitingUntilTicks != 0 : player.waitingUntilTicks > through.Ticks);

        internal void RecordMatchMorale(LegacyOpeningLeague.PlayerFixture fixture, bool won,
            IEnumerable<(int MemberId, float Rating)> lineup)
        {
            var ranked = lineup.OrderByDescending(item => item.Rating).ToArray();
            var (chance, gain) = league.Construction.RoomBonusOn("DiningRoom", fixture.Date);
            foreach (var starter in ranked)
            {
                if (FindMember(starter.MemberId) == null)
                    continue;
                var state = Player(starter.MemberId);
                if (won && state.baseMorale < 5f)
                {
                    var random = new System.Random(unchecked(seed * 397 ^ fixture.SeasonId ^ fixture.MatchId * 47 ^ starter.MemberId));
                    float amount = 1f + (float)random.NextDouble() * 0.5f;
                    if (chance > 0f && random.NextDouble() <= chance)
                        amount += gain;
                    state.baseMorale += amount;
                }
                else if (!won && state.baseMorale > -5f && Array.FindIndex(ranked, item => item.Rating == starter.Rating) >= 2)
                    state.baseMorale -= 1f;
            }
        }

        internal float GetMoraleAdjustment(int memberId)
        {
            float baseMorale = players.TryGetValue(memberId, out var player) ? player.baseMorale : 0f;
            if (HasUnsettledConcern(memberId))
                return baseMorale - 10f;
            return baseMorale + (GetEmotion(memberId) switch
            {
                EmotionState.Excited => 1f,
                EmotionState.Low => -1f,
                EmotionState.Sad => -4f,
                _ => 0f
            });
        }

        internal float GetMorale(int memberId)
        {
            var member = FindMember(memberId);
            return member == null ? 0f : GetMoraleAdjustment(memberId) +
                Array.Find(ActivityRules.Value.Endurance, row => member.Draft.Endurance > row.Above).Morale;
        }

        internal MoraleState GetMoraleState(int memberId) => GetMorale(memberId) switch
        {
            >= 7f => MoraleState.High,
            >= 3f => MoraleState.Good,
            > -3f => MoraleState.Normal,
            > -5f => MoraleState.Bad,
            _ => MoraleState.Poor
        };

        internal string ParticipantBlock(int activityId, int memberId, bool organizer, int organizerId)
        {
            var activity = Activities.FirstOrDefault(item => item.Id == activityId);
            return activity == null ? "该活动尚未解锁" : ParticipantIssue(activity, memberId, organizer, organizerId);
        }

        private string ParticipantIssue(Activity activity, int memberId, bool organizer, int organizerId)
        {
            if (FindMember(memberId) == null)
                return "该选手已离队";
            if (IsBusy(memberId))
                return "该选手正在参加另一项团建";
            if (!organizer && (memberId == organizerId || FindMember(organizerId) == null ||
                !activity.Scope.Contains((int)GetRelation(memberId, organizerId))))
                return "该选手与组织者的关系不符合要求";
            if (activity.Type == ActivityType.Emotion &&
                (organizer ? HasDiscontent(memberId) : !HasWaitingEmotion(memberId)))
                return organizer ? "组织者不能有未解决的不满" : "调解对象需要处于观望状态";
            return string.Empty;
        }

        internal string StartBlock(int activityId, IReadOnlyList<int> memberIds, DateTime day)
        {
            if (league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || day.Date < through || league.RunningMobaDraft != null)
                return "当前无法安排团建";
            var activity = ActivitiesOn(day).FirstOrDefault(item => item.Id == activityId);
            if (activity == null)
                return "该活动尚未解锁";
            if (memberIds == null || memberIds.Count < activity.MinMembers || memberIds.Count > activity.MaxMembers ||
                memberIds.Distinct().Count() != memberIds.Count)
                return "请选择符合人数要求的组织者和参加者";
            for (int index = 0; index < memberIds.Count; index++)
            {
                string blocked = ParticipantIssue(activity, memberIds[index], index == 0, memberIds[0]);
                if (blocked.Length != 0)
                    return blocked;
            }
            return string.Empty;
        }

        internal bool TryStart(int activityId, IReadOnlyList<int> memberIds, DateTime day)
        {
            if (StartBlock(activityId, memberIds, day).Length != 0)
                return false;
            AdvanceThrough(day);
            if (StartBlock(activityId, memberIds, day).Length != 0)
                return false;
            // The original activity card shows its configured cost, but starting the plan does not debit funds.
            plans.Add(new Plan(nextId++, ActivityRules.Value.Activities[activityId], memberIds, day.Date));
            return true;
        }

        internal void AdvanceThrough(DateTime day)
        {
            if (league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || day.Date <= through)
                return;
            var owned = league.AllPlayerMembers.ToDictionary(member => member.Id);
            moodTransitions.RemoveAll(item => !owned.ContainsKey(item.memberId));
            while (through < day.Date)
            {
                through = through.AddDays(1);
                var available = ActivitiesOn(through).Select(activity => activity.Id).ToHashSet();
                UpdateSalaryConcerns(owned);
                UpdateAppearanceConcerns(owned);
                UpdateTeammateConcerns(owned);
                ExpireConcerns();
                for (int index = plans.Count - 1; index >= 0; index--)
                {
                    var plan = plans[index];
                    if (!owned.ContainsKey(plan.MemberIds[0]) || !available.Contains(plan.Activity.Id) ||
                        (plan.Activity.Type == ActivityType.Emotion && plan.MemberIds.Any(id => !owned.ContainsKey(id))))
                    {
                        plans.RemoveAt(index);
                        continue;
                    }
                    if (plan.EndsOn <= through)
                    {
                        plans.RemoveAt(index);
                        Complete(plan, plan.MemberIds.Where(owned.ContainsKey).Select(id => owned[id]).ToArray());
                    }
                }
            }
        }

        private void Complete(Plan plan, Member[] members)
        {
            var activity = plan.Activity;
            var random = new System.Random(unchecked(((seed * 397 ^ plan.Id) * 397 ^ activity.Id) * 397 ^ (int)plan.Started.Ticks));
            bool success;
            float delta = 0f;
            var relations = new List<RelationChange>();
            var morale = new List<MoraleChange>();
            MediationChange mediation = default;
            if (activity.Type == ActivityType.Normal)
            {
                if (members.Length < 2)
                    return;
                success = !Roll(random, activity.Risk / 20f);
                // The original nested loop visits each unordered pair twice in both directions.
                float perVisit = (activity.Effect * 3f + 3f) * (success ? -1f : 1f);
                delta = perVisit * 2f;
                for (int first = 0; first < members.Length; first++)
                    for (int second = first + 1; second < members.Length; second++)
                    {
                        int a = members[first].Id, b = members[second].Id;
                        float before = RelationValue(a, b);
                        float after = Math.Clamp(Math.Clamp(before + perVisit, 0f, 75f) + perVisit, 0f, 75f);
                        distances[Pair(a, b)] = after;
                        relations.Add(new RelationChange(a, b, before, after));
                    }
            }
            else if (activity.Type == ActivityType.Morale)
            {
                success = Roll(random, 1f - activity.Risk * 0.1f);
                foreach (var member in members)
                {
                    var before = GetMoraleState(member.Id);
                    var player = Player(member.Id);
                    player.moraleJoins.RemoveAll(joined => (through - joined).Days >= 5);
                    float amount = 0f;
                    bool diminished = false;
                    if (!HasDiscontent(member.Id) && (!success || (int)before <= (int)MoraleState.Good))
                    {
                        amount = Math.Max(0f, (0.25f * activity.Effect + 0.75f - player.moraleJoins.Count * 0.4f) *
                            ((int)before <= (int)MoraleState.Normal ? 2f : 0.5f));
                        if (success)
                        {
                            diminished = player.moraleJoins.Count > 0;
                            player.moraleJoins.Add(through);
                        }
                        else
                            amount = -amount;
                        player.baseMorale += amount;
                    }
                    morale.Add(new MoraleChange(member.Id, before, GetMoraleState(member.Id), amount, diminished));
                }
            }
            else
                success = Mediate(activity, members[0], members[1], random, out mediation);

            Email email = EmailFor(activity.Type);
            if (league.Settings.IsEmailEnabled(email))
            {
                bool automatic = league.Settings.IsEmailAutoConfirmed(email);
                results.Add(new Result(plan.Id, activity, through, success, members.Select(member => member.Id).ToArray(),
                    members.Select(PlayerName).ToArray(), morale.ToArray(), relations.ToArray(), delta, mediation, automatic, automatic));
            }
        }

        private static bool Roll(System.Random random, float chance) => (float)random.NextDouble() <= chance;

        private static Email EmailFor(ActivityType type) => type switch
        {
            ActivityType.Normal => Email.TeamBuildResult_Character,
            ActivityType.Emotion => Email.TeamBuildResult_Mood,
            ActivityType.Morale => Email.TeamBuildResult_Morale,
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };

        private Member FindMember(int id) => league.AllPlayerMembers.FirstOrDefault(member => member.Id == id);
        private static (int, int) Pair(int first, int second) => first < second ? (first, second) : (second, first);

        private static string PlayerName(Member member)
        {
            var identity = member.Draft.PlayerIdentity;
            return !string.IsNullOrWhiteSpace(identity.Nickname) ? identity.Nickname :
                !string.IsNullOrWhiteSpace(identity.Name) ? identity.Name : $"选手 {member.Id}";
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningTeamRelations teamRelations;
        internal LegacyOpeningTeamRelations TeamRelations =>
            teamRelations ??= new LegacyOpeningTeamRelations(this, gameSeed);

        internal bool HasPendingTeamRelations => teamRelations?.HasPending == true;
        internal int TeamRelationsUnread => teamRelations?.UnreadCount ?? 0;
        internal float TeamMoraleAdjustment(int memberId) => teamRelations?.GetMoraleAdjustment(memberId) ?? 0f;
    }
}
