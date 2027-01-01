using System;
using static ESportsClub.Club.LegacyTitleGameSettings;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cup = ESportsClub.Club.LegacyOpeningLeague.OpeningCup;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningCupRegistration
    {
        internal readonly struct Option
        {
            internal readonly int Id;
            internal readonly Cup Cup;
            internal readonly LegacyOpeningWorldCup World;
            internal readonly string Icon;
            internal readonly bool DidNotQualify;
            internal Option(int id, Cup cup) => (Id, Cup, World, Icon, DidNotQualify) = (id, cup, null, cup.Rewards?.Icon, false);
            internal Option(LegacyOpeningWorldCup world, string icon, bool qualified) =>
                (Id, Cup, World, Icon, DidNotQualify) = (world.Id, null, world, icon, !qualified);
            internal bool Entered => World != null ? !DidNotQualify : Cup?.Entered == true;
            internal string Name => World?.Name ?? Cup.Name;
            internal DateTime FirstDay => World?.FirstMatch.Date ?? Cup.FirstDay;
            internal DateTime LastDay => World?.KnockoutDates[^1].Date ?? Cup.LastDay;
        }

        [Serializable]
        internal sealed class Saved
        {
            public long dayTicks;
            public bool read, confirmed;
            public int[] selected;
        }

        internal sealed class Mail
        {
            private readonly HashSet<int> selected = new();
            internal readonly DateTime Day;
            // Both automatic entry and a full world draw appear in the original letter.
            // Only regional cups participate in toggles, clearing, conflicts and the browser.
            internal readonly IReadOnlyList<Option> Options, Invitations;
            internal bool IsRead { get; set; }
            internal bool IsConfirmed { get; set; }

            internal Mail(DateTime day, Option[] options)
            {
                Day = day;
                Invitations = Array.AsReadOnly(options);
                Options = Array.AsReadOnly(options.Where(option => option.World == null).ToArray());
            }

            internal bool IsSelected(int id) => selected.Contains(id);
            internal bool TryAdd(int id) => selected.Add(id);
            internal bool Remove(int id) => selected.Remove(id);
            internal bool Clear()
            {
                if (selected.Count == 0)
                    return false;
                selected.Clear();
                return true;
            }

            internal Saved Capture() => new()
            {
                dayTicks = Day.Ticks, read = IsRead, confirmed = IsConfirmed, selected = selected.OrderBy(id => id).ToArray()
            };
        }

        private readonly LegacyOpeningLeague league;
        private readonly Dictionary<DateTime, Mail> mailed = new();

        internal LegacyOpeningCupRegistration(LegacyOpeningLeague league) => this.league = league;
        internal bool HasPending => mailed.Values.Any(mail => !mail.IsConfirmed);
        internal int UnreadCount => mailed.Values.Count(mail => !mail.IsRead);
        internal IEnumerable<Mail> Visible(DateTime day) => mailed.Values.Where(mail =>
            mail.Day <= day.Date && (!mail.IsConfirmed || mail.Day >= day.Date.AddDays(-30)))
            .OrderByDescending(mail => mail.Day);

        private Option[] OptionsFor(DateTime day) => league.RegistrationCupSources(day.Year)
            .Where(option => option.Cup.RegistrationOpen == day.Date)
            .Concat(league.WorldCupRegistrationRows(day)).OrderBy(option => option.FirstDay).ToArray();

        internal void ProcessDay(DateTime day)
        {
            if (day.Day != 1 || day.Date < league.OpeningDate || mailed.ContainsKey(day.Date))
                return;
            Cup.PrepareMonth(league, day.Date);
            if (!league.Settings.IsEmailEnabled(Email.CupRegister))
                return;
            var options = OptionsFor(day);
            if (options.Length > 0)
                mailed.Add(day.Date, new Mail(day.Date, options));
        }

        internal string BlockSelection(Mail mail, Option option, DateTime day)
        {
            if (!IsPending(mail, day) || option.World != null || option.Entered)
                return Localize("报名当前不可更改。", "Registration cannot be changed right now.");
            if (option.Cup.Conflict is { } entered)
                return ConflictText(entered);
            if (!option.Cup.CanRegister(day))
                return Localize("报名已结束", "Registration closed");
            foreach (var other in mail.Options)
                if (other.Id != option.Id && mail.IsSelected(other.Id) && Overlaps(option, other))
                {
                    string name = LegacyOpeningCupDefinition.DisplayName(other.Cup.Name);
                    return Localize($"日期重叠，请先取消选择「{name}」。", $"Dates overlap. Deselect {name} first.");
                }
            return "";
        }

        internal static string ConflictText(Cup entered)
        {
            string name = LegacyOpeningCupDefinition.DisplayName(entered.Name);
            return Localize($"与已报名的「{name}」日期重叠。", $"Dates overlap with {name} (registered).");
        }

        private static bool Overlaps(Option left, Option right) =>
            left.Cup.FirstDay <= right.Cup.LastDay && right.Cup.FirstDay <= left.Cup.LastDay;

        internal bool Toggle(Mail mail, int id, DateTime day)
        {
            if (!IsPending(mail, day))
                return false;
            foreach (var option in mail.Options)
                if (option.Id == id && !option.Cup.Entered)
                    return mail.Remove(id) || (BlockSelection(mail, option, day).Length == 0 && mail.TryAdd(id));
            return false;
        }

        internal bool Clear(Mail mail, DateTime day) => IsPending(mail, day) && mail.Clear();

        internal string Confirm(Mail mail, DateTime day)
        {
            if (!IsPending(mail, day))
                return Localize("报名已经处理。", "Registration already processed.");

            foreach (var option in mail.Options.Where(option => mail.IsSelected(option.Id) && !option.Cup.Entered))
            {
                string reason = BlockSelection(mail, option, day);
                if (reason.Length != 0)
                    return $"{LegacyOpeningCupDefinition.DisplayName(option.Cup.Name)} · {reason}";
            }
            foreach (var option in mail.Options.Where(option => mail.IsSelected(option.Id) && !option.Cup.Entered))
            {
                if (!option.Cup.Register(day))
                    return Localize($"无法将{option.Cup.Name}加入赛程，请调整报名选择。",
                        $"Could not schedule {LegacyOpeningCupDefinition.DisplayName(option.Cup.Name)}. Adjust your selection.");
            }

            mail.IsRead = mail.IsConfirmed = true;
            return "";
        }

        private bool IsPending(Mail mail, DateTime day) => mail != null && !mail.IsConfirmed && day.Date >= mail.Day &&
            mailed.TryGetValue(mail.Day, out var current) && current == mail;

        internal Saved[] Capture() => mailed.Values.OrderBy(mail => mail.Day).Select(mail => mail.Capture()).ToArray();

        internal void Restore(Saved[] entries, DateTime checkpointDay)
        {
            foreach (var entry in entries)
            {
                DateTime day = new(entry.dayTicks);
                if (day.Date != day || day.Day != 1 || day < league.OpeningDate || day > checkpointDay ||
                    mailed.ContainsKey(day) || (entry.confirmed && !entry.read))
                    throw new InvalidDataException("Invalid monthly cup registration mail.");
                var options = OptionsFor(day);
                if (options.Length == 0)
                    throw new InvalidDataException("Cup registration mail does not contain a supported opening tournament.");
                var mail = new Mail(day, options) { IsRead = entry.read, IsConfirmed = entry.confirmed };
                foreach (int id in entry.selected ?? Array.Empty<int>())
                {
                    if (!mail.Options.Any(option => option.Id == id && (!entry.confirmed || option.Cup.Entered)) || !mail.TryAdd(id))
                        throw new InvalidDataException("Invalid selected opening cup.");
                }
                var chosen = options.Where(option => mail.IsSelected(option.Id)).ToArray();
                for (int i = 0; i < chosen.Length; i++)
                    if (chosen.Skip(i + 1).Any(other => Overlaps(chosen[i], other)))
                        throw new InvalidDataException("Saved cup registrations overlap.");
                mailed.Add(day, mail);
            }
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningCupRegistration cupRegistration;

        internal LegacyOpeningCupRegistration CupRegistration =>
            cupRegistration ??= new LegacyOpeningCupRegistration(this);

        internal bool HasPendingCupRegistration => cupRegistration?.HasPending == true;
        internal int CupRegistrationUnread => cupRegistration?.UnreadCount ?? 0;

        internal IEnumerable<LegacyOpeningCupRegistration.Option> WorldCupRegistrationRows(DateTime day)
        {
            var ids = GameType == LegacyOpeningConfig.Game.FPS
                ? new[] { LegacyOpeningWorldCup.FpsMidSeason, LegacyOpeningWorldCup.FpsGlobalFinals }
                : new[] { LegacyOpeningWorldCup.MidSeason, LegacyOpeningWorldCup.GlobalFinals };
            foreach (int id in ids)
            {
                var definition = WorldCups.Definition(id, day.Year);
                if (definition.QualificationDate != day.Date)
                    continue;
                var status = GetWorldCupStatus(id, day);
                bool qualified = status.Entry == WorldCupEntry.PlayerQualified;
                // UIEmailContentCupSignUpItem locks a non-participant only when every first-stage group is full.
                // Incomplete standings and pre-migration editions do not have a registration to acknowledge.
                if (!qualified && (status.Entry != WorldCupEntry.AiOnly || status.Groups.Count != definition.PoolCount ||
                    status.Groups.Where((group, index) => group.Count != definition.PoolSize(index)).Any()))
                    continue;
                yield return new LegacyOpeningCupRegistration.Option(definition, CupNoticeDefinition(id).Icon, qualified);
            }
        }

        internal IEnumerable<LegacyOpeningCupRegistration.Option> RegistrationCupSources(int year)
        {
            foreach (var cup in GetOpeningCups(year))
                yield return new LegacyOpeningCupRegistration.Option(cup.Id, cup);
        }

        internal LegacyOpeningCupRegistration.Saved[] CaptureCupRegistration() => cupRegistration?.Capture();
    }
}
