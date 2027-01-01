using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Random = UnityEngine.Random;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningInjuries
    {
        internal enum InjuryChannel { None, Mental, Physical }
        internal enum NoticeType { Deteriorated, Injured, Recovered }

        internal readonly struct Health
        {
            internal float Mental { get; }
            internal float Physical { get; }
            internal InjuryChannel Channel { get; }
            internal int InjuryId { get; }
            internal string InjuryName { get; }
            internal float TrainingFactor { get; }
            internal float MatchAbilityFactor { get; }
            internal int RecoveryDays { get; }
            internal bool Treated { get; }

            internal Health(float mental, float physical, InjuryChannel channel, int id, string name,
                float training, float ability, int days, bool treated = false) => (Mental, Physical, Channel, InjuryId, InjuryName,
                    TrainingFactor, MatchAbilityFactor, RecoveryDays, Treated) =
                (mental, physical, channel, id, name, training, ability, days, treated);
        }

        internal sealed class Notice
        {
            internal (DateTime Day, int MemberId, NoticeType Type) Id => (Day, MemberId, Type);
            internal DateTime Day { get; }
            internal int MemberId { get; }
            internal string MemberName { get; }
            internal NoticeType Type { get; }
            internal InjuryChannel Channel { get; }
            internal int InjuryId { get; }
            internal string InjuryName => InjuryId == 0 ? string.Empty : Rules.Value.Name(Channel, InjuryId);
            internal bool IsRead { get; set; }
            internal bool IsAcknowledged { get; set; }

            internal string Title => Type switch
            {
                NoticeType.Deteriorated => Localize("选手状态恶化", "Player condition declined"),
                NoticeType.Injured => Localize("选手受伤", "Player injured"),
                _ => Localize("选手伤病康复", "Player recovered")
            };

            internal string Body => Type switch
            {
                NoticeType.Deteriorated => Localize($"{MemberName}的{(Channel == InjuryChannel.Mental ? "心理" : "生理")}状态恶化，请查看训练安排。",
                    $"{MemberName}'s {(Channel == InjuryChannel.Mental ? "mental" : "physical")} condition has declined. Review their training schedule."),
                NoticeType.Injured => Localize($"{MemberName}出现{InjuryName}，训练和比赛能力受到影响。",
                    $"{MemberName} is affected by {InjuryName.ToLowerInvariant()}. Training and match performance will suffer."),
                _ => Localize($"{MemberName}已从{InjuryName}中康复。", $"{MemberName} has recovered from {InjuryName.ToLowerInvariant()}.")
            };

            internal Notice(DateTime day, int memberId, string name, NoticeType type, InjuryChannel channel, int injuryId) =>
                (Day, MemberId, MemberName, Type, Channel, InjuryId) = (day, memberId, name, type, channel, injuryId);
        }

        [Serializable]
        internal struct PlayerState
        {
            public int memberId, injuryId;
            public InjuryChannel channel;
            public float mental, physical;
            public bool mentalWarningArmed, physicalWarningArmed, playedToday;
            public long treatedTicks;

            internal PlayerState(int id) => (memberId, injuryId, channel, mental, physical, mentalWarningArmed,
                physicalWarningArmed, playedToday, treatedTicks) = (id, 0, InjuryChannel.None, 100f, 100f, false, false, false, 0L);
        }

        [Serializable]
        internal struct NoticeState
        {
            public long dayTicks;
            public int memberId, injuryId;
            public string memberName;
            public NoticeType type;
            public InjuryChannel channel;
            public bool read, acknowledged;

            internal NoticeState(Notice notice) => (dayTicks, memberId, injuryId, memberName, type, channel,
                read, acknowledged) = (notice.Day.Ticks, notice.MemberId, notice.InjuryId, notice.MemberName,
                notice.Type, notice.Channel, notice.IsRead, notice.IsAcknowledged);
        }

        [Serializable]
        internal sealed class Saved
        {
            public long openDayTicks;
            public PlayerState[] players;
            public NoticeState[] notices;
            public Treatment[] treatments;
        }

        private sealed class OriginalRules
        {
            private readonly struct Band
            {
                internal readonly float Upper, Chance, MinimumAbility;
                internal Band(float upper, float chance, float ability) =>
                    (Upper, Chance, MinimumAbility) = (upper, chance, ability);
            }

            internal readonly struct Injury
            {
                internal readonly float Weight, Training;
                internal Injury(float weight, float training) => (Weight, Training) = (weight, training);
            }

            private static readonly string[] MentalNames =
                { "抑郁症", "焦虑症", "神经衰弱", "恐惧症", "心情压抑", "失去自信", "郁闷", "压力过大" };
            private static readonly string[] PhysicalNames =
                { "手腕受伤", "手指受伤", "颈椎受伤", "腰椎受伤", "小感冒", "食物中毒", "肠胃炎", "疲劳过度" };
            private static readonly string[] EnglishMental =
                { "Depression", "Anxiety", "Neurasthenia", "Phobia", "Low mood", "Loss of confidence", "Frustration", "Excessive stress" };
            private static readonly string[] EnglishPhysical =
                { "Wrist injury", "Finger injury", "Neck injury", "Lower back injury", "Mild cold", "Food poisoning", "Gastroenteritis", "Exhaustion" };

            private readonly Band[] mental, physical;
            private readonly Injury[] mentalInjuries, physicalInjuries;
            private readonly (float Min, float Max)[] mentalCosts = new (float, float)[5];
            private readonly (float Min, float Max)[] physicalCosts = new (float, float)[5];
            private readonly float[] financeRecovery;
            internal readonly float MentalRecovery, PhysicalRecovery;

            internal OriginalRules()
            {
                using var lua = new LuaEnv();
                using var status = LuaConfigLoader.LoadScope(lua, Asset("Configuration/LegacyOpening/CfgTeamMemberStatus.lua"));
                mental = ReadBands(status, "CfgMental");
                physical = ReadBands(status, "CfgPhysical");
                mentalInjuries = ReadInjuries(status, "CfgMentalInjure", "word.mentalinjure", MentalNames.Length);
                physicalInjuries = ReadInjuries(status, "CfgPhysicalInjure", "word.physicalinjure", PhysicalNames.Length);
                using var competition = LuaConfigLoader.LoadScope(lua, Asset("Configuration/LegacyOpening/CfgCompetition.lua"));
                using var consume = Table(competition, "CfgMatchConsume", "CfgCompetition");
                for (int level = 0; level < mentalCosts.Length; level++)
                {
                    using var row = Table(consume, level, "CfgMatchConsume");
                    if (Integer(row, "competitionId", "CfgMatchConsume") != level)
                        throw new InvalidDataException("Original match costs do not match their league levels.");
                    mentalCosts[level] = ReadRange(row, "mentalConsumePerMatch");
                    physicalCosts[level] = ReadRange(row, "bodyConsumePerMatch");
                }

                using var training = LuaConfigLoader.LoadScope(lua, Asset("Configuration/LegacyOpening/CfgTraining.lua"));
                using var recovery = Table(training, "CfgTrainingRecover", "CfgTraining");
                using var initial = Table(recovery, 1, "CfgTrainingRecover");
                MentalRecovery = (float)Number(initial, "recoverMentalPerDay", "CfgTrainingRecover");
                PhysicalRecovery = (float)Number(initial, "recoverBodyPerDay", "CfgTrainingRecover");
                using var common = LuaConfigLoader.LoadTable(lua, Asset("Configuration/Lua/global_params.lua"), "CfgCommon");
                using var recoveryLevel = Table(common, "trainingRecoveLevel", "CfgCommon");
                using var multipliers = Table(recoveryLevel, "value", "trainingRecoveLevel");
                financeRecovery = Enumerable.Range(1, multipliers.Length)
                    .Select(index => (float)Number(multipliers, index, "trainingRecoveLevel")).ToArray();
                if (financeRecovery.Length != 3 || financeRecovery.Any(rate => !float.IsFinite(rate) || rate <= 0) ||
                    !float.IsFinite(MentalRecovery) || !float.IsFinite(PhysicalRecovery) || MentalRecovery <= 0 || PhysicalRecovery <= 0)
                    throw new InvalidDataException("Invalid original condition recovery rates.");
            }

            internal float RecoveryMultiplier(Finance finance) => financeRecovery[(int)finance] * 0.5f;
            internal string Name(InjuryChannel channel, int id) => (channel == InjuryChannel.Mental
                ? (English ? EnglishMental : MentalNames) : (English ? EnglishPhysical : PhysicalNames))[id - 1];
            internal int Count(InjuryChannel channel) => InjuryTable(channel).Length;
            internal Injury Definition(InjuryChannel channel, int injuryId) => InjuryTable(channel)[injuryId - 1];
            internal float InjuryChance(InjuryChannel channel, float condition) => GetBands(channel)[BandIndex(channel, condition)].Chance;
            internal bool PoorCondition(InjuryChannel channel, float condition) => BandIndex(channel, condition) < 2;
            internal float InjuryAbility(InjuryChannel channel) => GetBands(channel)[0].MinimumAbility;

            internal float MatchCost(InjuryChannel channel, int level, float endurance)
            {
                var (min, max) = (channel == InjuryChannel.Mental ? mentalCosts : physicalCosts)[level];
                return min + (max - min) * (100f - endurance) / 100f;
            }

            internal int DrawInjury(InjuryChannel channel)
            {
                var definitions = InjuryTable(channel);
                float roll = Random.Range(0f, definitions.Sum(item => item.Weight));
                // The original checks the same draw against each row, then draws a uniform fallback.
                int index = Array.FindIndex(definitions, item => roll < item.Weight);
                return index >= 0 ? index + 1 : Random.Range(0, definitions.Length) + 1;
            }

            private Injury[] InjuryTable(InjuryChannel channel) => channel == InjuryChannel.Mental ? mentalInjuries : physicalInjuries;
            private Band[] GetBands(InjuryChannel channel) => channel == InjuryChannel.Mental ? mental : physical;

            private int BandIndex(InjuryChannel channel, float condition)
            {
                var bands = GetBands(channel);
                int index = Array.FindIndex(bands, band => condition <= band.Upper);
                return index < 0 ? bands.Length - 1 : index;
            }

            private static Band[] ReadBands(LuaTable scope, string name)
            {
                using var rows = Table(scope, name, "CfgTeamMemberStatus");
                var bands = new Band[rows.Length];
                float previous = 0f;
                for (int i = 0; i < bands.Length; i++)
                {
                    using var row = Table(rows, i + 1, name);
                    var (min, max) = ReadRange(row, "range");
                    float chance = (float)Number(row, "injureFactor", name);
                    var (ability, _) = ReadRange(row, "attributeFactor");
                    if (Integer(row, "id", name) != i + 1 || min != previous || max <= min || !float.IsFinite(chance) ||
                        chance is < 0 or > 1 || ability <= 0)
                        throw new InvalidDataException($"Invalid original condition band {name}[{i + 1}].");
                    bands[i] = new Band(max, chance, ability / 100f);
                    previous = max;
                }
                if (bands.Length < 2 || previous != 100f)
                    throw new InvalidDataException($"Incomplete original condition bands in {name}.");
                return bands;
            }

            private static Injury[] ReadInjuries(LuaTable scope, string name, string key, int expected)
            {
                using var rows = Table(scope, name, "CfgTeamMemberStatus");
                if (rows.Length != expected)
                    throw new InvalidDataException($"Incomplete original injuries in {name}.");
                return Enumerable.Range(1, rows.Length).Select(id =>
                {
                    using var row = Table(rows, id, name);
                    float weight = (float)Number(row, "probability", name);
                    float training = (float)Number(row, "trainingFactor", name);
                    if (Integer(row, "id", name) != id || row.Get<string, string>("name") != key + id ||
                        !float.IsFinite(weight) || weight <= 0 || !float.IsFinite(training) || training is < 0 or > 1)
                        throw new InvalidDataException($"Invalid original injury {name}[{id}].");
                    return new Injury(weight, training);
                }).ToArray();
            }

            private static (float Min, float Max) ReadRange(LuaTable row, string key)
            {
                using var values = Table(row, key, key);
                float min = (float)Number(values, 1, key);
                float max = (float)Number(values, 2, key);
                if (values.Length != 2 || !float.IsFinite(min) || !float.IsFinite(max) || min < 0 || max < min)
                    throw new InvalidDataException($"Invalid original condition range {key}.");
                return (min, max);
            }

            private static TextAsset Asset(string resource) => Resources.Load<TextAsset>(resource) ??
                throw new InvalidDataException($"Missing original injury configuration {resource}.");
        }

        private static readonly Lazy<OriginalRules> Rules = new(() => new OriginalRules());
        private readonly LegacyOpeningLeague league;
        private readonly int seed;
        private readonly Finance finance;
        private readonly Dictionary<int, PlayerState> players = new();
        private readonly List<Notice> notices = new();
        private DateTime openDay;

        internal LegacyOpeningInjuries(LegacyOpeningLeague league, int seed, Finance finance) =>
            (this.league, this.seed, this.finance, openDay) = (league, seed, finance, league.OpeningDate);

        internal bool HasPending => notices.Any(notice => !notice.IsAcknowledged);
        internal int UnreadCount => notices.Count(notice => !notice.IsRead);

        internal IEnumerable<Notice> Visible(DateTime through) => notices.Where(notice =>
            notice.Day <= through.Date && (!notice.IsAcknowledged || notice.Day >= through.Date.AddDays(-30)))
            .OrderByDescending(notice => notice.Day);

        internal void MarkRead(Notice notice)
        {
            if (notices.Contains(notice))
                notice.IsRead = true;
        }

        internal bool TryAcknowledge(Notice notice)
        {
            if (notice == null || notice.IsAcknowledged || !notices.Contains(notice))
                return false;
            notice.IsRead = notice.IsAcknowledged = true;
            return true;
        }

        internal Health GetHealth(int memberId)
        {
            var state = players.TryGetValue(memberId, out var stored) ? stored : new PlayerState(memberId);
            if (state.channel == InjuryChannel.None)
                return new Health(state.mental, state.physical, state.channel, 0, string.Empty, 1f, 1f, 0);
            var rules = Rules.Value;
            var injury = rules.Definition(state.channel, state.injuryId);
            bool mental = state.channel == InjuryChannel.Mental;
            float missing = 100f - (mental ? state.mental : state.physical);
            float dailyRecovery = (mental ? rules.MentalRecovery : rules.PhysicalRecovery) * rules.RecoveryMultiplier(finance);
            return new Health(state.mental, state.physical, state.channel, state.injuryId,
                rules.Name(state.channel, state.injuryId), injury.Training, rules.InjuryAbility(state.channel),
                (int)Math.Ceiling(missing / dailyRecovery), state.treatedTicks != 0);
        }

        internal void RecordSeries(LegacyOpeningLeague.PlayerFixture fixture)
        {
            DateTime matchDay = fixture.Date.Date;
            if (league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || matchDay < openDay)
                return;
            AdvanceTo(matchDay);
            int level = fixture.IsFriendly || fixture.IsCup ? 0 : league.LeagueOptions.Single(option => option.Id == fixture.CompetitionId).Level;
            var roster = league.AllPlayerMembers.ToDictionary(member => member.Id);
            var rules = Rules.Value;
            // A series can use a different lineup in each game, including before a checkpoint reload.
            var participants = league.GetMobaGames(fixture).Where(game => game.Statistics != null)
                .SelectMany(game => game.Statistics.Player).Select(player => player.MemberId).Distinct();
            foreach (int memberId in participants)
            {
                if (!roster.TryGetValue(memberId, out var member))
                    continue;
                var state = players.TryGetValue(member.Id, out var stored) ? stored : new PlayerState(member.Id);
                int age = matchDay.Year - member.Draft.PlayerIdentity.BirthDate.Year;
                float ageFactor = age < 24 ? 1f : Math.Max(0f, 1f - 0.2f * (age - 23));
                state.mental = Math.Clamp(state.mental - rules.MatchCost(InjuryChannel.Mental, level,
                    member.Draft.MentalEndurance * ageFactor), 0f, 100f);
                state.physical = Math.Clamp(state.physical - rules.MatchCost(InjuryChannel.Physical, level,
                    member.Draft.BodyEndurance * ageFactor), 0f, 100f);
                state.playedToday = true;
                players[member.Id] = state;
            }
        }

        internal void AdvanceTo(DateTime day)
        {
            if (league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || day.Date <= openDay)
                return;
            var roster = league.AllPlayerMembers.OrderBy(member => member.Id).ToArray();
            var owned = roster.Select(member => member.Id).ToHashSet();
            foreach (int former in players.Keys.Where(id => !owned.Contains(id)).ToArray())
                players.Remove(former);
            while (openDay < day.Date)
            {
                DateTime delivery = openDay.AddDays(1);
                foreach (var member in roster)
                {
                    var state = players.TryGetValue(member.Id, out var stored) ? stored : new PlayerState(member.Id);
                    CloseDay(member, ref state, delivery);
                    players[member.Id] = state;
                }
                openDay = delivery;
            }
        }

        private void CloseDay(Member member, ref PlayerState state, DateTime delivery)
        {
            var rules = Rules.Value;
            if (state.playedToday)
            {
                if (state.channel == InjuryChannel.None)
                    CheckMatchInjury(member, ref state, delivery);
            }
            else
            {
                float recover = rules.RecoveryMultiplier(finance);
                state.mental = Math.Min(100f, state.mental + rules.MentalRecovery * recover);
                state.physical = Math.Min(100f, state.physical + rules.PhysicalRecovery * recover);
                RecoverIfReady(member, ref state, delivery);
            }

            if (state.mentalWarningArmed && rules.PoorCondition(InjuryChannel.Mental, state.mental))
            {
                AddNotice(member, delivery, NoticeType.Deteriorated, InjuryChannel.Mental, 0);
                state.mentalWarningArmed = false;
            }
            else if (state.physicalWarningArmed && rules.PoorCondition(InjuryChannel.Physical, state.physical))
            {
                AddNotice(member, delivery, NoticeType.Deteriorated, InjuryChannel.Physical, 0);
                state.physicalWarningArmed = false;
            }
            state.mentalWarningArmed |= state.mental > 90f;
            state.physicalWarningArmed |= state.physical > 90f;
            state.playedToday = false;
        }

        private void RecoverIfReady(Member member, ref PlayerState state, DateTime day)
        {
            if ((state.channel == InjuryChannel.Mental && state.mental >= 100f) ||
                (state.channel == InjuryChannel.Physical && state.physical >= 100f))
            {
                AddNotice(member, day, NoticeType.Recovered, state.channel, state.injuryId);
                state.channel = InjuryChannel.None;
                state.injuryId = 0;
                state.treatedTicks = 0;
            }
        }

        private void CheckMatchInjury(Member member, ref PlayerState state, DateTime delivery)
        {
            var rules = Rules.Value;
            var previous = Random.state;
            try
            {
                // Begin an isolated stream for this player and match day. Board and match RNG are unaffected.
                int ordinal = (openDay - league.OpeningDate).Days;
                Random.InitState(unchecked(seed * 397 ^ member.Id * 1664525 ^ ordinal * 1013904223));
                InjuryChannel channel = InjuryChannel.None;
                if (Random.Range(0f, 1f) < rules.InjuryChance(InjuryChannel.Mental, state.mental))
                    channel = InjuryChannel.Mental;
                else if (Random.Range(0f, 1f) < rules.InjuryChance(InjuryChannel.Physical, state.physical))
                    channel = InjuryChannel.Physical;
                if (channel == InjuryChannel.None)
                    return;
                state.injuryId = rules.DrawInjury(channel);
                state.channel = channel;
                if (channel == InjuryChannel.Mental)
                    state.mental = 0f;
                else
                    state.physical = 0f;
                AddNotice(member, delivery, NoticeType.Injured, channel, state.injuryId);
            }
            finally
            {
                Random.state = previous;
            }
        }

        private void AddNotice(Member member, DateTime delivery, NoticeType type, InjuryChannel channel, int injuryId)
        {
            if (!league.Settings.IsEmailEnabled(Email.PlayerInjury))
                return;
            var identity = member.Draft.PlayerIdentity;
            string name = !string.IsNullOrWhiteSpace(identity.Nickname) ? identity.Nickname :
                !string.IsNullOrWhiteSpace(identity.Name) ? identity.Name : $"选手 {member.Id}";
            var notice = new Notice(delivery, member.Id, name, type, channel, injuryId);
            if (league.Settings.IsEmailAutoConfirmed(Email.PlayerInjury))
                notice.IsRead = notice.IsAcknowledged = true;
            notices.Add(notice);
        }

        internal Saved Capture() => new()
        {
            openDayTicks = openDay.Ticks,
            players = league.AllPlayerMembers.Select(member => member.Id).Where(players.ContainsKey).OrderBy(id => id)
                .Select(id => players[id]).ToArray(),
            notices = notices.Select(notice => new NoticeState(notice)).ToArray(),
            treatments = treatments.ToArray()
        };

        internal void Restore(Saved saved, DateTime day)
        {
            if (players.Count != 0 || notices.Count != 0 || treatments.Count != 0 || openDay != league.OpeningDate)
                throw new InvalidOperationException("Restore player conditions into a fresh opening club.");
            if (saved == null || (saved.openDayTicks == 0 && (saved.players?.Length ?? 0) == 0 &&
                (saved.notices?.Length ?? 0) == 0 && (saved.treatments?.Length ?? 0) == 0))
            {
                openDay = day.Date;
                CheckOriginalTreatmentLocks();
                return;
            }
            openDay = SavedDay(saved.openDayTicks, day.Date);
            var roster = league.AllPlayerMembers.Select(member => member.Id).ToHashSet();
            foreach (var row in saved.players ?? Array.Empty<PlayerState>())
            {
                if (!roster.Contains(row.memberId) || !ValidCondition(row.mental) || !ValidCondition(row.physical) ||
                    !ValidInjury(row.channel, row.injuryId, row.channel == InjuryChannel.None) ||
                    (row.treatedTicks != 0 && row.injuryId == 0) ||
                    !players.TryAdd(row.memberId, row))
                    throw new InvalidDataException("Invalid saved player condition.");
            }
            var seen = new HashSet<(DateTime Day, int MemberId, NoticeType Type)>();
            foreach (var row in saved.notices ?? Array.Empty<NoticeState>())
            {
                DateTime delivered = SavedDay(row.dayTicks, openDay);
                if (row.memberId <= 0 || string.IsNullOrWhiteSpace(row.memberName) ||
                    row.type is < NoticeType.Deteriorated or > NoticeType.Recovered ||
                    row.channel is < InjuryChannel.Mental or > InjuryChannel.Physical ||
                    !ValidInjury(row.channel, row.injuryId, row.type == NoticeType.Deteriorated) ||
                    (row.acknowledged && !row.read) || !seen.Add((delivered, row.memberId, row.type)))
                    throw new InvalidDataException("Invalid saved player condition mail.");
                notices.Add(new Notice(delivered, row.memberId, row.memberName, row.type, row.channel, row.injuryId)
                    { IsRead = row.read, IsAcknowledged = row.acknowledged });
            }
            CheckOriginalTreatmentLocks();
            RestoreTreatments(saved.treatments);
        }

        private DateTime SavedDay(long ticks, DateTime latest)
        {
            if (ticks < league.OpeningDate.Ticks || ticks > latest.Ticks || ticks % TimeSpan.TicksPerDay != 0)
                throw new InvalidDataException("Invalid saved player condition date.");
            return new DateTime(ticks);
        }

        private static bool ValidCondition(float value) => float.IsFinite(value) && value is >= 0f and <= 100f;

        private static bool ValidInjury(InjuryChannel channel, int id, bool allowZero) => allowZero ? id == 0 :
            (channel is InjuryChannel.Mental or InjuryChannel.Physical) && id > 0 && id <= Rules.Value.Count(channel);
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningInjuries injuries;
        internal LegacyOpeningInjuries Injuries => injuries ??= new LegacyOpeningInjuries(this, unitySeed, config.FinanceLevel);
    }
}
