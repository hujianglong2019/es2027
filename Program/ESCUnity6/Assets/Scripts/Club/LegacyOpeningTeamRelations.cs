using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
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
            internal IReadOnlyList<int> Departed { get; }
            internal DateTime Started { get; }
            internal DateTime EndsOn => Started.AddDays(Activity.Days);

            internal Plan(int id, Activity activity, IEnumerable<int> members, DateTime started, IEnumerable<int> departed = null)
            {
                (Id, Activity, MemberIds, Started) = (id, activity, Array.AsReadOnly(members.ToArray()), started);
                Departed = departed?.ToArray() ?? Array.Empty<int>();
            }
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
            return InitialDistance(from, second, to.Personality);
        }

        // A candidate is not in FindMember yet. Preview the same directed pair that signing
        // will create without adding a club member or writing a relationship to the save.
        internal float CandidateDistance(Member teammate, int id, float personality, Member rival, bool fromCandidate)
        {
            if (distances.TryGetValue(Pair(teammate.Id, id), out float distance))
                return distance;
            if (!fromCandidate)
                return InitialDistance(teammate, id, personality);
            // Free agents enter with an empty relation table.
            return rival == null ? PersonalityDistance(personality, teammate.Personality)
                : InitialDistance(rival, teammate.Id, teammate.Personality);
        }

        private static float InitialDistance(Member from, int second, float personality)
        {
            if (from.Relations.TryGetValue(second, out float existing))
                return existing;
            return PersonalityDistance(from.Personality, personality);
        }

        private static float PersonalityDistance(float first, float second)
        {
            float difference = Math.Abs(first - second);
            return Math.Min(difference, 150f - difference);
        }

        internal RelationState GetRelation(int first, int second) => ClassifyRelation(RelationValue(first, second));

        internal static RelationState ClassifyRelation(float distance) => distance switch
        {
            <= 5f => RelationState.Close,
            <= 20f => RelationState.Friendly,
            <= 37.5f => RelationState.Normal,
            <= 67.5f => RelationState.Indifferent,
            _ => RelationState.Bad
        };

        internal static string MoraleName(MoraleState state) => state switch
        {
            MoraleState.High => Localize("高昂", "High"),
            MoraleState.Good => Localize("良好", "Good"),
            MoraleState.Bad => Localize("较差", "Low"),
            MoraleState.Poor => Localize("低落", "Very low"),
            _ => Localize("普通", "Normal")
        };

        internal static string MoodName(EmotionState emotion) => emotion switch
        {
            EmotionState.Excited => Localize("兴奋", "Excited"),
            EmotionState.Low => Localize("低落", "Low"),
            EmotionState.Sad => Localize("悲伤", "Sad"),
            _ => Localize("平静", "Calm")
        };

        internal EmotionState GetEmotion(int memberId) =>
            players.TryGetValue(memberId, out var player) ? CombinedMood(player, through) : EmotionState.Calm;

        // EMTeamMember.get_emotion sums sources before mapping to a visible mood.
        private static EmotionState CombinedMood(PlayerState player, DateTime date)
        {
            int score = player.matchMoodUntilTicks > date.Ticks ? player.matchMood : 0;
            if (player.promotionMoodUntilTicks > date.Ticks)
                score += 2;
            if (player.moodUntilTicks > date.Ticks)
                score += player.emotion switch
                {
                    EmotionState.Excited => 2, EmotionState.Low => -1, EmotionState.Sad => -2, _ => 0
                };
            return score switch
            {
                >= 2 => EmotionState.Excited, -1 => EmotionState.Low, <= -2 => EmotionState.Sad, _ => EmotionState.Calm
            };
        }

        internal (int PromotionDays, EmotionState Match, int MatchDays, EmotionState Personal, int PersonalDays)
            MoodEffects(int memberId)
        {
            if (!players.TryGetValue(memberId, out var player))
                return default;
            int Days(long expiry) => expiry > through.Ticks ? (int)((expiry - through.Ticks) / TimeSpan.TicksPerDay) : 0;
            var match = player.matchMood switch
            {
                2 => EmotionState.Excited, -1 => EmotionState.Low, -2 => EmotionState.Sad, _ => EmotionState.Calm
            };
            return (Days(player.promotionMoodUntilTicks), match, Days(player.matchMoodUntilTicks),
                player.emotion, Days(player.moodUntilTicks));
        }

        internal string MatchMoodSummary(int memberId)
        {
            var (promotionDays, effect, days, _, _) = MoodEffects(memberId);
            string promotion = promotionDays > 0 ? Localize($"联赛晋级：兴奋，剩余{promotionDays}天",
                $"Promotion: Excited ({promotionDays} {(promotionDays == 1 ? "day" : "days")} left)") : "";
            if (days <= 0)
                return promotion;
            string mood = MoodName(effect);
            string match = effect == EmotionState.Sad
                ? Localize($"好友离队：悲伤，剩余{days}天", $"Friend left: Sad ({days} {(days == 1 ? "day" : "days")} left)")
                : Localize($"比赛影响：{mood}，剩余{days}天", $"Match effect: {mood} ({days} {(days == 1 ? "day" : "days")} left)");
            return promotionDays > 0 ? promotion + "\n" + match : match;
        }

        internal void ApplyPromotionMood(int seasonId, DateTime day)
        {
            // Keep this draw independent of matches, activities and future season schedules.
            var random = new System.Random(unchecked(seed * 397 ^ seasonId ^ 0x50524F4D));
            foreach (var member in league.AllPlayerMembers)
            {
                if (!Roll(random, 0.2f) || HasUnsettledConcern(member.Id))
                    continue;
                int days = HasWaitingEmotion(member.Id) ? 7 / 2 : 7;
                Player(member.Id).promotionMoodUntilTicks = day.Date.AddDays(days).Ticks;
            }
        }

        // EMMatch.SimMatch rolls recovery and the new match effect separately.
        // EmotionChange(Calm) clears only the Match source, never salary or endorsement.
        private void ApplyMatchMood(int memberId, DateTime day, bool won, float recoveryRoll, float effectRoll)
        {
            if (HasUnsettledConcern(memberId))
                return;
            var player = Player(memberId);
            var opposite = won ? EmotionState.Low : EmotionState.Excited;
            if (CombinedMood(player, day) == opposite && recoveryRoll <= 0.8f)
            {
                player.matchMood = 0;
                player.matchMoodUntilTicks = 0;
            }
            if (effectRoll > 0.05f)
                return;
            int days = won && HasWaitingEmotion(memberId) ? 1 : 3;
            int effect = won ? 2 : -1;
            long expiry = day.AddDays(days).Ticks;
            player.matchMoodUntilTicks = player.matchMood == effect ? Math.Max(player.matchMoodUntilTicks, expiry) : expiry;
            player.matchMood = effect;
        }

        internal bool HasDiscontent(int memberId) =>
            (players.TryGetValue(memberId, out var player) && player.concern != Concern.None) ||
            (salaryConcerns.TryGetValue(memberId, out var salary) && salary.Active);

        private static string ConcernName(PlayerState player) => player.concern switch
        {
            Concern.Appearance => Localize("出场机会", "Playing time"),
            Concern.Teammate when player.teammate.promise == 2 => Localize("杯赛夺冠承诺", "Cup title promise"),
            Concern.Teammate => Localize("阵容要求", "Squad requirement"),
            _ => Localize("薪资", "Salary")
        };

        internal string MediationTopic(int memberId)
        {
            if (FirstWaitingSalary(memberId) != null)
                return Localize("薪资", "Salary");
            return players.TryGetValue(memberId, out var player) && LegacyWaiting(player)
                ? ConcernName(player) : Localize("暂无观望中的诉求", "No pending mediation");
        }

        internal static string ConcernStatus(bool angry, bool waiting) => angry ? Localize("愤怒", "Angry") :
            waiting ? Localize("观望", "Reconsidering") : Localize("不满", "Unhappy");

        // EMTeamMember.HaveDiscontentEmotion counts every active event, including wait-and-see.
        // A match mood or a notification that a concern was resolved is not an active event.
        internal (string Lineup, string Salary) ConcernSummaries(int memberId)
        {
            string lineup = players.TryGetValue(memberId, out var player) && player.concern != Concern.None
                ? ConcernName(player) + " · " + ConcernStatus(player.angry, LegacyWaiting(player)) : "";
            var salary = SalaryConcernOn(memberId);
            string pay = salary.Active ? Localize("薪资", "Salary") + " · " + ConcernStatus(salary.Angry, salary.Waiting) : "";
            return (lineup, pay);
        }

        internal string RenewalConcernSummary(int memberId)
        {
            var (lineup, pay) = ConcernSummaries(memberId);
            if (lineup.Length == 0 || pay.Length == 0)
                return lineup + pay;
            return LineupPrecedesSalary(memberId) ? lineup + " / " + pay : pay + " / " + lineup;
        }

        internal AppearanceDialogue? RenewalDialogueFor(int memberId) =>
            LineupDialogueFor(memberId) ?? SalaryDialogueFor(memberId);

        // UITeamMemberEmotionItem lets the manager reopen an unhappy event even after
        // its HUD notification has been dismissed. Only salary can be revisited while waiting.
        internal AppearanceDialogue? LineupDialogueFor(int memberId)
        {
            if (!players.TryGetValue(memberId, out var player) || player.angry || player.waitingUntilTicks != 0 ||
                player.discontentUntilTicks <= through.Ticks || FindMember(memberId) is not { } member)
                return null;
            if (player.concern == Concern.Appearance &&
                player.appearanceComplaintTicks != 0 && !player.appearancePromise)
                return new AppearanceDialogue(member, new DateTime(player.appearanceComplaintTicks),
                    reopened: !player.appearancePending);
            if (player.concern == Concern.Teammate && player.teammate is { promise: 0, resolvedTicks: 0 } claim)
                return new AppearanceDialogue(member, new DateTime(claim.startedTicks), Concern.Teammate,
                    claimId: claim.claimId, cupLevel: claim.cupLevel, reopened: !claim.pending);
            return null;
        }

        private bool CurrentLineupReply(AppearanceDialogue reply, Concern cause) =>
            reply.Kind == cause && reply.Transition == null && reply.Member != null &&
            LineupDialogueFor(reply.Member.Id) is { } current && current.Kind == cause &&
            current.Member == reply.Member && current.Day == reply.Day && current.Reopened == reply.Reopened &&
            current.ClaimId == reply.ClaimId && current.CupLevel == reply.CupLevel;

        internal (string Caption, bool Angry, bool Waiting, int Days) LineupConcernOn(int memberId)
        {
            if (!players.TryGetValue(memberId, out var player) ||
                player.concern is not (Concern.Appearance or Concern.Teammate) || FindMember(memberId) is not { } member)
                return default;
            bool waiting = LegacyWaiting(player);
            long end = waiting ? player.waitingUntilTicks : player.discontentUntilTicks;
            string caption;
            if (player.concern == Concern.Appearance)
            {
                caption = player.angry ? Localize("出场机会太少", "Too little playing time") : AppearanceProgress(member);
            }
            else if (player.teammate.promise == 2)
            {
                string cup = CupTarget(player.teammate.cupLevel);
                caption = Localize($"赢得{cup}或更高级别的杯赛", $"Win {cup} or a higher-tier cup.");
            }
            else if (waiting && !player.angry && player.teammate.promise == 1 &&
                league.ContractMarket.SatisfiesTeammateClaim(member, player.teammate.claimId, through))
                caption = RenewalPromise(member, through);
            else
                caption = league.ContractMarket.DescribeTeammateClaim(player.teammate.claimId);
            return (caption, player.angry, waiting, Math.Max(0, (new DateTime(end) - through).Days));
        }

        internal bool PromisedPlayingTime(int memberId) =>
            players.TryGetValue(memberId, out var player) &&
            player is { concern: Concern.Appearance, appearancePromise: true, angry: false };

        internal string RenewalPromise(Member member, DateTime day)
        {
            if (!players.TryGetValue(member.Id, out var player) || player.angry || !LegacyWaiting(player))
                return "";
            var deadline = FormatDate(new DateTime(player.waitingUntilTicks));
            if (PromisedPlayingTime(member.Id))
            {
                string ratio = AppearanceTarget(league.ContractAt(member, day));
                return Localize($"每月 1 日统计上月系列赛，末局首发比例达到 {ratio} 即兑现。承诺截止日 {deadline}。",
                    $"Start the final game in at least {ratio} of a month's series. Checked on the 1st through {deadline}.");
            }
            if (player.concern != Concern.Teammate)
                return "";
            var request = player.teammate;
            if (request.promise == 1)
                return league.ContractMarket.SatisfiesTeammateClaim(member, request.claimId, day)
                    ? Localize("阵容已达标，次日核对承诺。", "Squad meets the target. The promise is checked tomorrow.")
                    : Localize($"补强阵容承诺截止 {deadline}。", $"Strengthen the squad by {deadline}.");
            if (request.promise != 2)
                return "";
            string cup = CupTarget(request.cupLevel);
            return Localize($"夺冠承诺截止 {deadline}，须赢得{cup}或更高级别的杯赛。",
                $"Win {cup} or a higher-tier cup by {deadline}.");
        }

        internal static string CupTarget(int level) => level switch
        {
            1 => Localize("城市杯", "a city cup"), 2 => Localize("地区杯", "a regional cup"),
            3 => Localize("洲际杯", "a continental cup"), _ => Localize("全球杯", "a world cup")
        };

        internal bool HasWaitingEmotion(int memberId) =>
            (players.TryGetValue(memberId, out var player) && LegacyWaiting(player)) ||
            (salaryConcerns.TryGetValue(memberId, out var salary) && salary.Active && salary.Waiting(through));

        // UIGameAdvisePlayer shows the first waiting event, in the same order as mediation.
        internal (Concern Kind, int Days)? WaitingAdvice(int memberId)
        {
            if (FirstWaitingSalary(memberId) is { } salary)
                return (Concern.Salary, Remaining(salary.waitingTicks));
            if (players.TryGetValue(memberId, out var player) && LegacyWaiting(player))
                return (player.concern, Remaining(player.waitingUntilTicks));
            return null;

            int Remaining(long deadline) => Math.Max(0, (new DateTime(deadline) - through).Days);
        }

        private bool LegacyWaiting(PlayerState player) => player.concern != Concern.None &&
            (player.angry ? player.waitingUntilTicks != 0 : player.waitingUntilTicks > through.Ticks);

        internal void RecordMatchMorale(LegacyOpeningLeague.PlayerFixture fixture, bool won,
            IEnumerable<(int MemberId, float Rating)> lineup)
        {
            var ranked = lineup.OrderByDescending(item => item.Rating).ToArray();
            ApplyMatchMorale(fixture, won, ranked.Select(starter => (starter.MemberId,
                1 + Array.FindIndex(ranked, item => item.Rating == starter.Rating))));
        }

        internal LegacyOpeningMobaResult.MoraleEntry[] RecordSeriesMorale(LegacyOpeningLeague.PlayerFixture fixture, bool won)
        {
            // EMMatch.SimMatch uses GetFinalTeam1Player: keep each player's first game and its own rating rank.
            var ranks = league.MatchFollowerRanks(fixture);
            var receipt = new List<LegacyOpeningMobaResult.MoraleEntry>(ranks.Count);
            ApplyMatchMorale(fixture, won, ranks.Select(pair => (pair.Key, pair.Value)), receipt);
            return receipt.Count == ranks.Count ? receipt.ToArray() : Array.Empty<LegacyOpeningMobaResult.MoraleEntry>();
        }

        internal static LegacyOpeningMobaResult.MoraleEntry[] RestoreMatchMorale(LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture, bool won, LegacyOpeningMobaResult.MoraleEntry[] matchMorale)
        {
            var ranks = league.MatchFollowerRanks(fixture);
            string game = league.GameType == LegacyOpeningConfig.Game.FPS ? "FPS" : "MOBA";
            if (matchMorale.Length != ranks.Count)
                throw new InvalidDataException($"Incomplete {game} match morale receipt.");
            foreach (var row in matchMorale)
            {
                // The dining room can add one point. Allow for subtraction of rounded base morale.
                if (row.hasMood != matchMorale[0].hasMood ||
                    !Enum.IsDefined(typeof(LegacyOpeningTeamRelations.EmotionState), row.beforeMood) ||
                    !Enum.IsDefined(typeof(LegacyOpeningTeamRelations.EmotionState), row.afterMood) ||
                    (!row.hasMood && (row.beforeMood != default || row.afterMood != default)))
                    throw new InvalidDataException($"Invalid {game} match mood receipt.");
                if (!ranks.Remove(row.memberId, out int rank) || !float.IsFinite(row.amount) ||
                    (row.amount != 0f && (won
                        ? row.amount < 0.99999f || row.amount > 2.50001f
                        : rank < 3 || Math.Abs(row.amount + 1f) > 0.00001f)))
                    throw new InvalidDataException($"Invalid {game} match morale participant or amount.");
            }
            return matchMorale.ToArray();
        }

        private void ApplyMatchMorale(LegacyOpeningLeague.PlayerFixture fixture, bool won,
            IEnumerable<(int MemberId, int Rank)> participants, List<LegacyOpeningMobaResult.MoraleEntry> receipt = null)
        {
            var (chance, gain) = league.Construction.RoomBonusOn("DiningRoom", fixture.Date);
            foreach (var starter in participants)
            {
                if (FindMember(starter.MemberId) == null)
                    continue;
                var state = Player(starter.MemberId);
                float before = state.baseMorale;
                if (won && state.baseMorale < 5f)
                {
                    var random = new System.Random(unchecked(seed * 397 ^ fixture.SeasonId ^ fixture.MatchId * 47 ^ starter.MemberId));
                    float amount = 1f + (float)random.NextDouble() * 0.5f;
                    if (chance > 0f && random.NextDouble() <= chance)
                        amount += gain;
                    state.baseMorale += amount;
                }
                else if (!won && state.baseMorale > -5f && starter.Rank >= 3)
                    state.baseMorale -= 1f;
                if (receipt == null)
                    continue;
                var day = fixture.Date.Date;
                var original = CombinedMood(state, day);
                // Independent per-fixture stream keeps existing morale and dining-room rolls stable.
                var moodRandom = new System.Random(unchecked(seed * 397 ^ fixture.SeasonId ^ fixture.MatchId * 47 ^
                    starter.MemberId ^ (int)(day.Ticks / TimeSpan.TicksPerDay) ^ 0x4D4F4241));
                ApplyMatchMood(starter.MemberId, day, won, (float)moodRandom.NextDouble(), (float)moodRandom.NextDouble());
                receipt.Add(new LegacyOpeningMobaResult.MoraleEntry
                {
                    memberId = starter.MemberId, amount = state.baseMorale - before,
                    hasMood = true, beforeMood = original, afterMood = CombinedMood(state, day)
                });
            }
        }

        internal void GrantCupMorale(int memberId, float amount) => Player(memberId).baseMorale += amount;

        internal float GetBaseMorale(int memberId) =>
            players.TryGetValue(memberId, out var player) ? player.baseMorale : 0f;

        internal float GetMoraleAdjustment(int memberId)
        {
            float baseMorale = GetBaseMorale(memberId);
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
            return member == null ? 0f : MatchMorale(member);
        }

        // Both sides use their own endurance, including AI players outside the club roster.
        internal float MatchMorale(Member member) => GetMoraleAdjustment(member.Id) +
            Array.Find(ActivityRules.Value.Endurance, row => member.Draft.Endurance > row.Above).Morale;

        internal MoraleState GetMoraleState(int memberId) => ClassifyMorale(GetMorale(memberId));

        internal static MoraleState ClassifyMorale(float value) => value switch
        {
            >= 7f => MoraleState.High,
            >= 3f => MoraleState.Good,
            > -3f => MoraleState.Normal,
            > -5f => MoraleState.Bad,
            _ => MoraleState.Poor
        };

        // EMTeamMemberMorale.GetMoraleAblilityBuffer, enabled in the original GameManager prefab.
        internal static float AbilityMoraleModifier(float ability, int index, MoraleState morale) => morale switch
        {
            MoraleState.High when index < 5 => ability >= 90f ? 3f : 5f,
            MoraleState.Good when index < 5 => ability >= 90f ? 1f : 3f,
            MoraleState.Bad when index < 5 && ability > 5f => -5f,
            MoraleState.Poor when ability > 5f => -Math.Min(ability - 5f, 10f),
            _ => 0f
        };

        internal string ParticipantBlock(int activityId, int memberId, bool organizer, int organizerId)
        {
            var activity = Activities.FirstOrDefault(item => item.Id == activityId);
            return activity == null ? Localize("该活动尚未解锁", "Activity locked") : ParticipantIssue(activity, memberId, organizer, organizerId);
        }

        private string ParticipantIssue(Activity activity, int memberId, bool organizer, int organizerId)
        {
            if (FindMember(memberId) == null)
                return Localize("该选手已离队", "Player has left");
            if (IsBusy(memberId))
                return Localize("该选手正在参加另一项团建", "Already attending another activity");
            if (!organizer && (memberId == organizerId || FindMember(organizerId) == null ||
                !activity.Scope.Contains((int)GetRelation(memberId, organizerId))))
                return Localize("该选手与组织者的关系不符合要求", "Relationship with organizer does not qualify");
            if (activity.Type == ActivityType.Emotion &&
                (organizer ? HasDiscontent(memberId) : !HasWaitingEmotion(memberId)))
                return organizer ? Localize("组织者不能有未解决的不满", "The organizer has an unresolved concern") : Localize("调解对象需要处于观望状态", "Choose a player who is reconsidering");
            return string.Empty;
        }

        internal string StartBlock(int activityId, IReadOnlyList<int> memberIds, DateTime day)
        {
            if (league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || day.Date < through || league.RunningMobaDraft != null)
                return Localize("当前无法安排团建", "Team activities are unavailable");
            var activity = ActivitiesOn(day).FirstOrDefault(item => item.Id == activityId);
            if (activity == null)
                return Localize("该活动尚未解锁", "Activity locked");
            if (memberIds == null || memberIds.Count < activity.MinMembers || memberIds.Count > activity.MaxMembers ||
                memberIds.Distinct().Count() != memberIds.Count)
                return Localize("请选择符合人数要求的组织者和参加者", "Select an organizer and the required number of participants");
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

        internal void ApplyTerminationMood(int id, DateTime day)
        {
            // EMTeamMember.Termination puts a close friend's sadness in the Match slot.
            if (!GetPlayerCardEmotion(id).Angry)
                return;
            foreach (var teammate in league.AllPlayerMembers)
            {
                if (teammate.Id == id || GetRelation(id, teammate.Id) is not (RelationState.Close or RelationState.Friendly))
                    continue;
                var friend = Player(teammate.Id);
                friend.matchMood = -2;
                friend.matchMoodUntilTicks = day.Date.AddDays(20).Ticks;
            }
        }

        internal void OnPlayerDeparture(int id)
        {
            players.Remove(id);
            salaryConcerns.Remove(id);
            moodTransitions.RemoveAll(item => item.memberId == id);
            foreach (var key in distances.Keys.Where(key => key.First == id || key.Second == id).ToArray())
                distances.Remove(key);
            for (int i = plans.Count - 1; i >= 0; --i)
            {
                var plan = plans[i];
                if (!plan.MemberIds.Contains(id))
                    continue;
                if (plan.MemberIds[0] == id || plan.Activity.Type == ActivityType.Emotion)
                    plans.RemoveAt(i);
                else
                    plans[i] = new Plan(plan.Id, plan.Activity, plan.MemberIds.Where(member => member != id),
                        plan.Started, plan.Departed.Append(id));
            }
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
