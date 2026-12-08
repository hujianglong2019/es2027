using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using static ESportsClub.Club.LegacyOpeningConfig;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMemberEvents
    {
        private enum EffectType { AddMemberEndurance, AddMemberMorale, PlusTraining, RandomMemberAbility }

        private sealed class Rules
        {
            private readonly Dictionary<string, string> strings = new(StringComparer.Ordinal);
            internal readonly Definition[] Definitions;

            internal Rules()
            {
                const string path = "Configuration/LegacyOpening/CfgTrainingMemberEvents.lua";
                var text = Resources.Load<TextAsset>(path) ?? throw new InvalidDataException($"Missing {path}.");
                using var lua = new LuaEnv();
                using var scope = LuaConfigLoader.LoadScope(lua, text);
                using var labels = Table(scope, "EventStrings", path);
                labels.ForEach<string, string>((key, value) => strings.Add(key, value));
                using var rows = Table(scope, "CfgEvent", path);
                var definitions = new List<Definition>();
                rows.ForEach<string, LuaTable>((id, row) =>
                {
                    using (row)
                    {
                        var conditions = Strings(row, "condition", id);
                        const string trait = "MemberHaveCharacteristic_";
                        string traitCondition = conditions.LastOrDefault() ?? "";
                        bool requiresTraining = conditions.Length == 2 && conditions[0] == "MemberIsTraining";
                        if (row.Get<string, string>("type") != "Member" ||
                            (conditions.Length != 1 && !requiresTraining) ||
                            !traitCondition.StartsWith(trait, StringComparison.Ordinal))
                            throw new InvalidDataException($"Invalid member event {id}.");
                        int required = int.Parse(traitCondition.Substring(trait.Length), CultureInfo.InvariantCulture);
                        var options = Strings(row, "option", id);
                        using var effects = Table(row, "effect", id);
                        if (options.Length != effects.Length)
                            throw new InvalidDataException($"Event choices and effects disagree for {id}.");
                        var choices = options.Select((key, index) =>
                        {
                            using var items = Table(effects, index + 1, id);
                            var decoded = Enumerable.Range(1, items.Length)
                                .Select(i => DecodeEffect(items.Get<int, string>(i))).ToArray();
                            return new Choice(Label(key), decoded);
                        }).ToArray();
                        definitions.Add(new Definition(id, required, requiresTraining, (float)Number(row, "probability", id), Integer(row, "cooldown", id),
                            Label(row.Get<string, string>("name")), Label(row.Get<string, string>("content")), choices));
                    }
                });
                Definitions = definitions.OrderBy(definition => definition.Id, StringComparer.Ordinal).ToArray();
            }

            internal string Label(string key) => strings[key];

            private static Effect DecodeEffect(string value)
            {
                string[] fields = value.Split('_');
                if (Enum.TryParse(fields[0], out EffectType kind))
                {
                    if (kind == EffectType.RandomMemberAbility && fields.Length == 4 && fields[1] == "1" && fields[2] == fields[3])
                        return new Effect(kind, float.Parse(fields[2], CultureInfo.InvariantCulture));
                    if ((kind == EffectType.PlusTraining && fields.Length == 2) ||
                        (kind is EffectType.AddMemberEndurance or EffectType.AddMemberMorale && fields.Length == 3 && fields[1] == fields[2]))
                        return new Effect(kind, float.Parse(fields[1], CultureInfo.InvariantCulture));
                }
                throw new InvalidDataException($"Unsupported member event effect {value}.");
            }
        }

        private readonly struct Effect
        {
            internal readonly EffectType Kind;
            internal readonly float Value;
            internal Effect(EffectType kind, float value) => (Kind, Value) = (kind, value);
        }

        private sealed class Choice
        {
            internal readonly string Title;
            internal readonly Effect[] Effects;
            internal Choice(string title, Effect[] effects) => (Title, Effects) = (title, effects);
        }

        private sealed class Definition
        {
            internal readonly string Id, Title, Content;
            internal readonly int Trait, Cooldown;
            internal readonly bool RequiresTraining;
            internal readonly float Probability;
            internal readonly Choice[] Choices;

            internal Definition(string id, int trait, bool requiresTraining, float probability, int cooldown, string title,
                string content, Choice[] choices) =>
                (Id, Trait, RequiresTraining, Probability, Cooldown, Title, Content, Choices) =
                (id, trait, requiresTraining, probability, cooldown, title, content, choices);
        }

        internal sealed class Notice
        {
            internal int Id { get; }
            internal string EventId { get; }
            internal int MemberId { get; }
            internal string MemberName { get; }
            internal DateTime Day { get; }
            internal int ReplySeed { get; }
            internal bool IsRead { get; set; }
            internal int Selected { get; set; }
            internal bool Pending => Selected < 0;

            internal Notice(int id, string eventId, int memberId, string name, DateTime day, int replySeed,
                bool read = false, int selected = -1) =>
                (Id, EventId, MemberId, MemberName, Day, ReplySeed, IsRead, Selected) =
                (id, eventId, memberId, name, day, replySeed, read, selected);
        }

        [Serializable]
        internal sealed class Saved
        {
            public long throughTicks;
            public Entry[] notices;
            public Cooldown[] cooldowns;
        }

        [Serializable]
        internal struct Cooldown
        {
            public int member;
            public string eventId;
            public long dayTicks;
        }

        [Serializable]
        internal struct Entry
        {
            public int id, member, selected, replySeed;
            public string eventId, name;
            public long dayTicks;
            public bool read;
        }

        private static readonly Lazy<Rules> Original = new(() => new Rules());
        private readonly LegacyOpeningLeague league;
        private readonly int seed;
        private readonly List<Notice> notices = new();
        private readonly Dictionary<(int MemberId, string EventId), DateTime> last = new();
        private DateTime through;

        internal LegacyOpeningMemberEvents(LegacyOpeningLeague league, int seed) =>
            (this.league, this.seed, through) = (league, seed, league.OpeningDate);

        internal bool HasPending => notices.Any(notice => notice.Pending);
        internal int UnreadCount => notices.Count(notice => !notice.IsRead);
        internal IEnumerable<Notice> Visible(DateTime day) => notices.Where(notice => notice.Day <= day.Date &&
            (notice.Pending || notice.Day >= day.Date.AddDays(-30))).Reverse();

        internal string Title(Notice notice) => DefinitionFor(notice.EventId).Title;
        internal string Body(Notice notice) => string.Format(CultureInfo.InvariantCulture, DefinitionFor(notice.EventId).Content, notice.MemberName);
        internal int ChoiceCount(Notice notice) => DefinitionFor(notice.EventId).Choices.Length;
        internal string ChoiceTitle(Notice notice, int choice) => DefinitionFor(notice.EventId).Choices[choice].Title;

        internal string ChoiceDetails(Notice notice, int choice)
        {
            var effects = DefinitionFor(notice.EventId).Choices[choice].Effects;
            if (effects.Length == 0)
                return Original.Value.Label("STRINGS.UI.LEAGUE.NONE");
            return string.Join("\n", effects.Select(effect =>
            {
                const string prefix = "STRINGS.GAME_EVENT.EFFECT.";
                if (effect.Kind == EffectType.PlusTraining)
                    return string.Format(CultureInfo.InvariantCulture, Original.Value.Label(prefix + "TRAINEFFECT_0S"), effect.Value);
                if (effect.Kind == EffectType.RandomMemberAbility)
                {
                    var names = LegacyOpeningCoachView.TrainingAbilityNames;
                    return names[ReplyAbilityIndex(notice, names.Count)] +
                        "    " + effect.Value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture);
                }
                string key = effect.Kind == EffectType.AddMemberEndurance ? "ENDURANCE_0S" : "MORALE_0S";
                string value = effect.Value.ToString(effect.Kind == EffectType.AddMemberMorale ? "+0.0;-0.0;0.0" : "+0;-0;0",
                    CultureInfo.InvariantCulture);
                return string.Format(CultureInfo.InvariantCulture, Original.Value.Label(prefix + key), notice.MemberName) +
                    "    " + value;
            }));
        }

        internal void AdvanceThrough(DateTime day)
        {
            if (league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || day.Date <= through)
                return;
            while (through < day.Date)
            {
                through = through.AddDays(1);
                bool sendMail = league.Settings.IsEmailEnabled(Email.Event);
                foreach (var member in league.AllPlayerMembers)
                {
                    bool training = league.Training.GetActive(member.Id) is { } course &&
                        through > course.Started && through < course.EndsOn;
                    foreach (var definition in Original.Value.Definitions)
                    {
                        var key = (member.Id, definition.Id);
                        if ((definition.RequiresTraining && !training) || !member.Draft.Growth.Traits.Contains(definition.Trait) ||
                            (last.TryGetValue(key, out var previous) && (through - previous).Days <= definition.Cooldown) ||
                            Draw(member.Id, definition.Trait, through) > definition.Probability)
                            continue;
                        last[key] = through;
                        if (!sendMail)
                            continue;
                        var identity = member.Draft.PlayerIdentity;
                        string name = !string.IsNullOrWhiteSpace(identity.Nickname) ? identity.Nickname : identity.Name;
                        notices.Add(new Notice(notices.Count + 1, definition.Id, member.Id,
                            string.IsNullOrWhiteSpace(name) ? $"选手 {member.Id}" : name, through,
                            CreateReplySeed(member.Id, definition.Trait, through)));
                    }
                }
            }
        }

        internal void MarkRead(Notice notice)
        {
            if (notices.Contains(notice))
                notice.IsRead = true;
        }

        internal bool TryRespond(Notice notice, int choice)
        {
            if (notice == null || !notices.Contains(notice) || !notice.Pending)
                return false;
            var choices = DefinitionFor(notice.EventId).Choices;
            if (choice < 0 || choice >= choices.Length)
                return false;
            var member = league.AllPlayerMembers.FirstOrDefault(candidate => candidate.Id == notice.MemberId);
            if (member != null)
                foreach (var effect in choices[choice].Effects)
                {
                    switch (effect.Kind)
                    {
                        case EffectType.AddMemberEndurance:
                            league.ReplaceTrainingMember(member, member.Experience, member.Draft.Abilities,
                                Math.Clamp(member.Draft.Endurance + (int)effect.Value, 0, member.Draft.Growth.Endurance));
                            break;
                        case EffectType.AddMemberMorale:
                            league.TeamRelations.ApplyMemberEventMorale(member.Id, effect.Value);
                            break;
                        case EffectType.PlusTraining:
                            league.Training.ApplyMemberEventMultiplier(member.Id, effect.Value);
                            break;
                        case EffectType.RandomMemberAbility:
                            float[] abilities = member.Draft.Abilities.ToArray();
                            int index = ReplyAbilityIndex(notice, abilities.Length);
                            abilities[index] = Math.Clamp(abilities[index] + effect.Value, 0f, 100f);
                            league.ReplaceTrainingMember(member, member.Experience, Array.AsReadOnly(abilities), member.Draft.Endurance);
                            break;
                    }
                }
            notice.Selected = choice;
            notice.IsRead = true;
            return true;
        }

        private float Draw(int member, int trait, DateTime day) =>
            (float)new System.Random(unchecked(seed * 16_777_619 ^ member * 397 ^ trait * 173 ^ (int)(day.Ticks / TimeSpan.TicksPerDay))).NextDouble();

        private int CreateReplySeed(int member, int trait, DateTime day) =>
            new System.Random(unchecked(seed * 397 ^ member * 16_777_619 ^ trait * 65537 ^ (int)(day.Ticks / TimeSpan.TicksPerDay)))
                .Next(1000);

        // UIEmailContentItemEvent and EMEventManager both start from the email seed for this single fixed-magnitude option.
        private static int ReplyAbilityIndex(Notice notice, int count) => new System.Random(notice.ReplySeed).Next() % count;

        private static Definition DefinitionFor(string id) => Original.Value.Definitions.First(definition => definition.Id == id);

        internal Saved Capture() => new()
        {
            throughTicks = through.Ticks,
            notices = notices.Select(notice => new Entry
            {
                id = notice.Id, eventId = notice.EventId, member = notice.MemberId, name = notice.MemberName,
                dayTicks = notice.Day.Ticks, selected = notice.Selected, read = notice.IsRead, replySeed = notice.ReplySeed
            }).ToArray(),
            cooldowns = last.Where(item => (through - item.Value).Days <= DefinitionFor(item.Key.EventId).Cooldown)
                .Select(item => new Cooldown { member = item.Key.MemberId, eventId = item.Key.EventId, dayTicks = item.Value.Ticks }).ToArray()
        };

        internal void Restore(Saved saved, DateTime checkpointDay)
        {
            through = checkpointDay.Date;
            if (saved == null || saved.throughTicks == 0 && (saved.notices?.Length ?? 0) == 0)
                return;
            through = ReadDay(saved.throughTicks, checkpointDay);
            foreach (var row in saved.notices ?? Array.Empty<Entry>())
            {
                var date = ReadDay(row.dayTicks, through);
                var definition = Original.Value.Definitions.FirstOrDefault(item => item.Id == row.eventId);
                var key = (row.member, row.eventId);
                if (definition == null || row.id != notices.Count + 1 || row.member <= 0 || string.IsNullOrWhiteSpace(row.name) ||
                    row.replySeed is < 0 or >= 1000 ||
                    row.selected < -1 || row.selected >= definition.Choices.Length || (row.selected >= 0 && !row.read) ||
                    (last.TryGetValue(key, out var previous) && (date - previous).Days <= definition.Cooldown))
                    throw new InvalidDataException("Invalid saved member event.");
                notices.Add(new Notice(row.id, row.eventId, row.member, row.name, date, row.replySeed, row.read, row.selected));
                last[key] = date;
            }
            var seen = new HashSet<(int, string)>();
            foreach (var row in saved.cooldowns ?? Array.Empty<Cooldown>())
            {
                var date = ReadDay(row.dayTicks, through);
                var key = (row.member, row.eventId);
                var definition = Original.Value.Definitions.FirstOrDefault(item => item.Id == row.eventId);
                if (!seen.Add(key) || definition == null || row.member <= 0 || (through - date).Days > definition.Cooldown ||
                    (last.TryGetValue(key, out var previous) && date < previous))
                    throw new InvalidDataException("Invalid member event cooldown.");
                last[key] = date;
            }
        }

        private DateTime ReadDay(long ticks, DateTime limit)
        {
            if (ticks < league.OpeningDate.Ticks || ticks > limit.Date.Ticks || ticks % TimeSpan.TicksPerDay != 0)
                throw new InvalidDataException("Invalid member event date.");
            return new DateTime(ticks);
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningMemberEvents memberEvents;
        internal LegacyOpeningMemberEvents MemberEvents => memberEvents ??= new LegacyOpeningMemberEvents(this, gameSeed);
    }

    internal sealed partial class LegacyOpeningTeamRelations
    {
        internal void ApplyMemberEventMorale(int memberId, float amount) => Player(memberId).baseMorale += amount;
    }
}
