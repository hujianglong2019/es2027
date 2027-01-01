using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Activity = ESportsClub.Club.LegacyOpeningCoachOptions.TeamActivity;
using ActivityType = ESportsClub.Club.LegacyOpeningCoachOptions.ActivityType;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTeamRelations
    {
        internal enum Concern { None, Salary, Appearance, Teammate }

        [Serializable]
        internal struct MediationChange
        {
            public bool GreatSuccess, MadeAngry;
            public int DaysRemaining, SalaryReduced;
        }

        private sealed class PlayerState
        {
            internal float baseMorale, salaryDemand;
            internal readonly List<DateTime> moraleJoins = new();
            internal EmotionState emotion = EmotionState.Calm;
            internal int matchMood;
            internal long matchMoodUntilTicks, promotionMoodUntilTicks;
            internal long moodUntilTicks, waitingUntilTicks, discontentUntilTicks;
            internal Concern concern;
            internal bool angry, appearancePending, appearancePromise;
            internal long appearanceComplaintTicks;
            internal int successfulMediations;
            internal TeammateConcern teammate;
        }

        [Serializable]
        internal sealed class Saved
        {
            public long throughTicks;
            public int nextId;
            public PlayerEntry[] players;
            public PairEntry[] pairs;
            public PlanEntry[] plans;
            public ResultEntry[] results;
            public SalaryConcern[] salaryConcerns;
            public SalaryChange[] salaryChanges;
            public MoodTransition[] moodTransitions;
        }

        [Serializable]
        internal struct PlayerEntry
        {
            public int memberId, successfulMediations;
            public float baseMorale, salaryDemand;
            public EmotionState emotion;
            public int matchMood;
            public long matchMoodUntilTicks, promotionMoodUntilTicks;
            public Concern concern;
            public bool angry, appearancePending, appearancePromise;
            public long appearanceComplaintTicks;
            public long moodUntilTicks, waitingUntilTicks, discontentUntilTicks;
            public long[] moraleJoins;
            public TeammateConcern teammate;
        }

        [Serializable]
        internal struct PairEntry
        {
            public int first, second;
            public float distance;
        }

        [Serializable]
        internal struct PlanEntry
        {
            public int id, activity;
            public long startedTicks;
            public int[] memberIds, departed;
        }

        [Serializable]
        internal struct ResultEntry
        {
            public int id, activity;
            public long dayTicks;
            public bool success, read, acknowledged;
            public int[] memberIds;
            public string[] memberNames;
            public MoraleChange[] morale;
            public RelationChange[] relations;
            public float relationDelta;
            public MediationChange mediation;
        }

        private PlayerState Player(int id)
        {
            if (!players.TryGetValue(id, out var player))
                players.Add(id, player = new PlayerState());
            return player;
        }

        private void ExpireConcerns()
        {
            foreach (var (memberId, player) in players)
                if (!player.angry && player.concern != Concern.None &&
                    (player.waitingUntilTicks != 0 ? player.waitingUntilTicks <= through.Ticks :
                        player.discontentUntilTicks != 0 && player.discontentUntilTicks <= through.Ticks))
                {
                    AddMoodTransition(memberId, player.concern,
                        player.waitingUntilTicks != 0 ? MoodChange.BrokenPromise : MoodChange.Ignored);
                    player.waitingUntilTicks = 0;
                    player.appearancePending = false;
                    player.appearancePromise = false;
                    if (player.concern == Concern.Teammate)
                        player.teammate.pending = false;
                    player.angry = true;
                }
        }

        private bool Mediate(Activity activity, Member organizer, Member participant, System.Random random, out MediationChange outcome)
        {
            outcome = default;
            if (!HasWaitingEmotion(participant.Id))
                return false;

            var player = Player(participant.Id);
            var salary = FirstWaitingSalary(participant.Id);
            if (!Roll(random, 1f - activity.Risk * 0.2f))
            {
                var reduction = league.Construction.RoomEffect("EntertainmentRoom", league.Construction.GetLevel("EntertainmentRoom"));
                if (reduction.Chance == 0f || !Roll(random, reduction.Chance) || !Roll(random, reduction.Gain))
                {
                    outcome.MadeAngry = true;
                    if (salary != null)
                        salary.angry = true;
                    else
                        player.angry = true;
                }
                return false;
            }
            float greatChance = GetRelation(participant.Id, organizer.Id) switch
            {
                RelationState.Close => 0.1f,
                RelationState.Friendly => 0.05f,
                RelationState.Normal => 0.02f,
                _ => 0f
            };
            if (greatChance > 0f && Roll(random, greatChance))
            {
                outcome.GreatSuccess = true;
                player.successfulMediations++;
                if (salary != null)
                    ClearSalary(salary);
                else
                    ClearConcern(participant.Id, player);
                return true;
            }
            if (salary != null)
            {
                outcome.SalaryReduced = ReduceSalary(activity, player.successfulMediations++, ref salary.demand);
                return true;
            }
            if (player.concern == Concern.Salary)
            {
                outcome.SalaryReduced = ReduceSalary(activity, player.successfulMediations, ref player.salaryDemand);
            }
            else
            {
                int days = (int)Math.Max(0f, 2f * activity.Effect + 10f - player.successfulMediations * 4f);
                player.waitingUntilTicks = new DateTime(player.waitingUntilTicks).AddDays(days).Ticks;
                outcome.DaysRemaining = Math.Max(0, (new DateTime(player.waitingUntilTicks) - through).Days);
            }
            player.successfulMediations++;
            return true;
        }

        private static int ReduceSalary(Activity activity, int previous, ref float salary)
        {
            float amount = Math.Clamp(0.025f * activity.Effect + 0.075f - previous * 0.06f, 0f, 0.5f);
            int before = (int)salary;
            salary *= 1f - amount;
            return before - (int)salary;
        }

        internal Saved Capture()
        {
            var owned = league.AllPlayerMembers.Select(member => member.Id).ToHashSet();
            return new Saved
            {
                throughTicks = through.Ticks,
                nextId = nextId,
                salaryConcerns = salaryConcerns.Values.Where(salary => owned.Contains(salary.memberId)).OrderBy(salary => salary.memberId)
                    .Select(salary => salary.Copy()).ToArray(),
                salaryChanges = salaryChanges.ToArray(),
                moodTransitions = moodTransitions.Where(item => owned.Contains(item.memberId)).ToArray(),
                players = players.Where(item => owned.Contains(item.Key)).OrderBy(item => item.Key).Select(item =>
                {
                    var player = item.Value;
                    return new PlayerEntry
                    {
                        memberId = item.Key, baseMorale = player.baseMorale, emotion = player.emotion,
                        moodUntilTicks = player.moodUntilTicks, concern = player.concern,
                        matchMood = player.matchMood, matchMoodUntilTicks = player.matchMoodUntilTicks,
                        promotionMoodUntilTicks = player.promotionMoodUntilTicks > through.Ticks ? player.promotionMoodUntilTicks : 0,
                        waitingUntilTicks = player.waitingUntilTicks, discontentUntilTicks = player.discontentUntilTicks,
                        angry = player.angry, salaryDemand = player.salaryDemand, successfulMediations = player.successfulMediations,
                        appearanceComplaintTicks = player.appearanceComplaintTicks, appearancePending = player.appearancePending,
                        appearancePromise = player.appearancePromise,
                        teammate = player.teammate?.Copy(),
                        moraleJoins = player.moraleJoins.Where(joined => (through - joined).Days < 5).Select(joined => joined.Ticks).ToArray()
                    };
                }).ToArray(),
                pairs = distances.Where(item => owned.Contains(item.Key.First) && owned.Contains(item.Key.Second))
                    .OrderBy(item => item.Key.First).ThenBy(item => item.Key.Second)
                    .Select(item => new PairEntry { first = item.Key.First, second = item.Key.Second, distance = item.Value }).ToArray(),
                plans = plans.Select(plan => new PlanEntry
                {
                    id = plan.Id, activity = plan.Activity.Id, startedTicks = plan.Started.Ticks,
                    memberIds = plan.MemberIds.ToArray(), departed = plan.Departed.ToArray()
                }).ToArray(),
                results = results.Select(result => new ResultEntry
                {
                    id = result.Id, activity = result.Activity.Id, dayTicks = result.Day.Ticks, success = result.Success,
                    read = result.IsRead, acknowledged = result.IsAcknowledged, memberIds = result.MemberIds.ToArray(),
                    memberNames = result.MemberNames.ToArray(), morale = result.MoraleChanges.ToArray(),
                    relations = result.RelationChanges.ToArray(), relationDelta = result.RelationDelta, mediation = result.Mediation
                }).ToArray()
            };
        }

        internal void Restore(Saved saved, DateTime day)
        {
            if (saved == null || (saved.throughTicks == 0 && saved.nextId == 0))
            {
                through = day.Date;
                return;
            }
            through = SavedDay(saved.throughTicks, day.Date);
            if (saved.nextId < 1)
                throw new InvalidDataException("Invalid team building sequence in checkpoint.");
            nextId = saved.nextId;
            var owned = league.AllPlayerMembers.Select(member => member.Id).ToHashSet();
            RestoreSalary(saved, owned, day.Date);
            RestoreMoodTransitions(saved.moodTransitions, owned);
            foreach (var entry in saved.players ?? Array.Empty<PlayerEntry>())
            {
                if (!owned.Contains(entry.memberId) || players.ContainsKey(entry.memberId) || !float.IsFinite(entry.baseMorale) ||
                    !Enum.IsDefined(typeof(EmotionState), entry.emotion) || !Enum.IsDefined(typeof(Concern), entry.concern) ||
                    !float.IsFinite(entry.salaryDemand) || entry.salaryDemand < 0f || entry.successfulMediations < 0 ||
                    entry.matchMood is not (-2 or -1 or 0 or 2) || !ValidExpiry(entry.matchMoodUntilTicks) ||
                    (entry.matchMood == 0) != (entry.matchMoodUntilTicks == 0) ||
                    entry.matchMoodUntilTicks - day.Date.Ticks > (entry.matchMood == -2 ? 20 : 3) * TimeSpan.TicksPerDay ||
                    !ValidExpiry(entry.promotionMoodUntilTicks) ||
                    entry.promotionMoodUntilTicks - day.Date.Ticks > 7 * TimeSpan.TicksPerDay ||
                    (entry.matchMood == -2 && !league.ContractDepartures.Any(departure =>
                        departure.Day.Ticks == entry.matchMoodUntilTicks - 20 * TimeSpan.TicksPerDay)) ||
                    !ValidExpiry(entry.moodUntilTicks) || !ValidExpiry(entry.waitingUntilTicks) || !ValidExpiry(entry.discontentUntilTicks))
                    throw new InvalidDataException("Invalid team member conditions in checkpoint.");
                var player = Player(entry.memberId);
                player.baseMorale = entry.baseMorale;
                player.emotion = entry.emotion;
                player.matchMood = entry.matchMood;
                player.matchMoodUntilTicks = entry.matchMoodUntilTicks;
                player.promotionMoodUntilTicks = entry.promotionMoodUntilTicks;
                player.moodUntilTicks = entry.moodUntilTicks;
                player.concern = entry.concern;
                player.waitingUntilTicks = entry.waitingUntilTicks;
                player.discontentUntilTicks = entry.discontentUntilTicks;
                player.angry = entry.angry;
                player.salaryDemand = entry.salaryDemand;
                player.successfulMediations = entry.successfulMediations;
                if (entry.appearanceComplaintTicks != 0)
                    player.appearanceComplaintTicks = SavedDay(entry.appearanceComplaintTicks, through).Ticks;
                if ((entry.appearancePending || entry.appearancePromise) &&
                    (entry.concern != Concern.Appearance || player.appearanceComplaintTicks == 0 ||
                     (entry.appearancePending && entry.appearancePromise)))
                    throw new InvalidDataException("Invalid appearance dialogue in checkpoint.");
                RestoreTeammateConcern(entry, player);
                player.appearancePending = entry.appearancePending;
                player.appearancePromise = entry.appearancePromise;
                foreach (long joined in entry.moraleJoins ?? Array.Empty<long>())
                    player.moraleJoins.Add(SavedDay(joined, through));
            }

            foreach (var entry in saved.pairs ?? Array.Empty<PairEntry>())
                if (entry.first >= entry.second || !owned.Contains(entry.first) || !owned.Contains(entry.second) ||
                    !ValidDistance(entry.distance) || !distances.TryAdd((entry.first, entry.second), entry.distance))
                    throw new InvalidDataException("Invalid pair relation in checkpoint.");

            var ids = new HashSet<int>();
            var busy = new HashSet<int>();
            foreach (var entry in saved.plans ?? Array.Empty<PlanEntry>())
            {
                var activity = SavedActivity(entry.id, entry.activity, entry.memberIds, ids);
                var started = SavedDay(entry.startedTicks, through);
                // EMStaffManager removes ordinary guests without cancelling a running activity.
                // Require a real departure during this plan before counting a missing guest.
                var departed = entry.departed ?? Array.Empty<int>();
                if (started.AddDays(activity.Days) <= through || entry.memberIds.Length + departed.Length < activity.MinMembers ||
                    entry.memberIds.Length + departed.Length > activity.MaxMembers ||
                    (departed.Length > 0 && (activity.Type == ActivityType.Emotion || departed.Distinct().Count() != departed.Length ||
                        departed.Any(id => owned.Contains(id) || !league.LeftClubBetween(id, started, started.AddDays(activity.Days))))) ||
                    entry.memberIds.Any(id => !owned.Contains(id) || !busy.Add(id)))
                    throw new InvalidDataException("Invalid active team building plan in checkpoint.");
                plans.Add(new Plan(entry.id, activity, entry.memberIds, started, departed));
            }
            foreach (var entry in saved.results ?? Array.Empty<ResultEntry>())
            {
                var activity = SavedActivity(entry.id, entry.activity, entry.memberIds, ids);
                DateTime delivered = SavedDay(entry.dayTicks, through);
                var morale = entry.morale ?? Array.Empty<MoraleChange>();
                var relations = entry.relations ?? Array.Empty<RelationChange>();
                if (entry.memberNames?.Length != entry.memberIds.Length || entry.memberNames.Any(string.IsNullOrWhiteSpace) ||
                    (entry.acknowledged && !entry.read) || !float.IsFinite(entry.relationDelta) ||
                    morale.Any(change => !entry.memberIds.Contains(change.MemberId) || !float.IsFinite(change.Amount) ||
                        !Enum.IsDefined(typeof(MoraleState), change.Before) || !Enum.IsDefined(typeof(MoraleState), change.After)) ||
                    relations.Any(change => change.FirstId == change.SecondId || !entry.memberIds.Contains(change.FirstId) ||
                        !entry.memberIds.Contains(change.SecondId) || !ValidDistance(change.Before) || !ValidDistance(change.After)))
                    throw new InvalidDataException("Invalid team building report in checkpoint.");
                results.Add(new Result(entry.id, activity, delivered, entry.success, entry.memberIds, entry.memberNames,
                    morale, relations, entry.relationDelta, entry.mediation, entry.read, entry.acknowledged));
            }
        }

        private Activity SavedActivity(int id, int activityId, int[] members, HashSet<int> ids)
        {
            if (id < 1 || id >= nextId || !ids.Add(id) || !ActivityRules.Value.Activities.TryGetValue(activityId, out var activity) ||
                members == null || members.Length == 0 || members.Length > activity.MaxMembers ||
                members.Any(member => member <= 0) || members.Distinct().Count() != members.Length)
                throw new InvalidDataException("Invalid team building activity in checkpoint.");
            return activity;
        }

        private DateTime SavedDay(long ticks, DateTime latest)
        {
            if (ticks < league.OpeningDate.Ticks || ticks > latest.Ticks || ticks % TimeSpan.TicksPerDay != 0)
                throw new InvalidDataException("Invalid team building date in checkpoint.");
            return new DateTime(ticks);
        }

        private static bool ValidExpiry(long ticks) => ticks >= 0 && ticks <= DateTime.MaxValue.Ticks &&
            ticks % TimeSpan.TicksPerDay == 0;
        private static bool ValidDistance(float distance) => float.IsFinite(distance) && distance >= 0f && distance <= 75f;
    }
}
