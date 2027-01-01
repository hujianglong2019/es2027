using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using World = ESportsClub.Club.LegacyOpeningWorldCup;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        [Serializable]
        internal sealed class CupNotice
        {
            public Email type;
            public int cupId;
            public long dayTicks;
            public bool read, confirmed, returning, higherDivision;
            public string[] names, badges;
            public CupStar[] stars;

            internal int Seed => unchecked(Year * 1000003 + cupId * 397 + (int)type);

            internal DateTime Day => new(dayTicks);
            internal bool Ended => type == Email.CupOfficialEnd;
            internal bool Personal => type == Email.CupSecretaryBegin;
            internal bool Pending => !Personal && !confirmed;
            internal int Year => Day.AddDays(Ended ? -1 : 1).Year;
            internal (int, int, Email) Key => (Year, cupId, type);
        }

        [Serializable]
        internal sealed class CupStar
        {
            public string nickname, figure, custom;
        }

        // A published name is a snapshot. Resolve the linked team from this edition's finished bracket.
        internal LeagueTeam[] CupNoticePodium(CupNotice letter) => World.Supports(GameType, letter.cupId)
            ? WorldCups.Podium(letter.Year, letter.cupId)
            : GetOpeningCupEdition(letter.cupId, letter.Year).Podium();

        // The original cup uses one player per position from the two finalists, not a KDA leaderboard.
        // Take the portrait and nickname at publication so a transfer cannot rewrite yesterday's news.
        private void CaptureCupReport(CupNotice letter)
        {
            bool world = World.Supports(GameType, letter.cupId);
            var teams = letter.Ended ? CupNoticePodium(letter)
                : world ? GetWorldCupStatus(letter.cupId, letter.Day).Groups.SelectMany(group => group).ToArray()
                        : GetOpeningCupEdition(letter.cupId, letter.Year).Draw.Select(row => row.Team).ToArray();
            var rng = new Random(letter.Seed);
            if (!letter.Ended)
            {
                int player = PlayerTeam.Id;
                var draw = teams.OrderBy(team => team.Id == player ? 0 : rng.Next(1, int.MaxValue)).ToArray();
                letter.names = draw.Select(team => team.Name).ToArray();
                if (letter.Personal)
                {
                    letter.returning = !world && openingCups.Values.Any(previous =>
                        previous.Id == letter.cupId && previous.Year < letter.Year && previous.Entered);
                    var opponents = teams.Where(team => team.Id != player).Select(team => team.Id).ToHashSet();
                    int level = StaffLeagueLevel(letter.Day);
                    letter.higherDivision = opponents.Any(id => FindWorldRoster(id)?.Config.Level > level) ||
                        LeagueOptions.Where(option => option.Level > level).Any(option =>
                            GetCupDomesticTeams(option.Level, letter.Day).Any(team => opponents.Contains(team.Id)));
                }
                return;
            }

            letter.names = teams.Select(team => team.Name).ToArray();
            letter.badges = teams.Select(team => team.BadgeFigure).ToArray();
            letter.stars = Enumerable.Range(0, 5).Select(position =>
            {
                var candidates = teams.Take(2).Where(team => team.Members.Count > position).ToArray();
                if (candidates.Length == 0)
                    return new CupStar();
                var person = candidates[rng.Next(candidates.Length)].Members[position].Draft.PlayerIdentity;
                return new CupStar { nickname = person.Nickname, figure = person.Figure, custom = person.CustomFigure };
            }).ToArray();
        }

        internal (DateTime First, DateTime Last, int Cycle) CupNoticeDates(CupNotice letter)
        {
            if (World.Supports(GameType, letter.cupId))
            {
                var world = WorldCups.Definition(letter.cupId, letter.Year);
                return (world.FirstMatch.Date, world.KnockoutDates[^1].Date, 1);
            }
            var cup = GetOpeningCupEdition(letter.cupId, letter.Year);
            return (cup.FirstDay, cup.LastDay, config.OpeningCups[letter.cupId].RepeatYears);
        }

        private readonly Dictionary<(int, int, Email), CupNotice> cupNotices = new();
        internal bool HasPendingCupNotices => cupNotices.Values.Any(item => item.Pending);
        internal int CupNoticeUnread => cupNotices.Values.Count(item => !item.read);
        internal IEnumerable<CupNotice> VisibleCupNotices(DateTime today) => cupNotices.Values
            .Where(item => item.Day <= today.Date && (item.Pending || (today.Date - item.Day).Days < 30))
            .OrderByDescending(item => item.Day).ThenBy(item => item.cupId).ThenBy(item => item.type);

        internal bool ReadCupNotice(CupNotice letter, DateTime today, bool confirm)
        {
            if (letter == null || letter.Day > today.Date ||
                !cupNotices.TryGetValue(letter.Key, out var current) || letter != current)
                return false;
            bool acknowledge = letter.Pending && (confirm || Settings.IsEmailAutoConfirmed(letter.type));
            bool changed = !letter.read || acknowledge;
            letter.read = true;
            letter.confirmed |= acknowledge;
            return changed;
        }

        private void UpdateLateCupEntry(OpeningCup cup, DateTime day)
        {
            if (cupNotices.TryGetValue((cup.Year, cup.Id, Email.CupOfficialBegin), out var letter))
                CaptureCupReport(letter);
            AdvanceCupNotices(day);
        }

        private void AdvanceCupNotices(DateTime day)
        {
            foreach (var key in cupNotices.Values.Where(item => !item.Pending && (day.Date - item.Day).Days >= 30)
                         .Select(item => item.Key).ToArray())
                cupNotices.Remove(key);
            // These are announcements, separate from the secretary's prize and sponsor settlements.
            void Deliver(int id, Email type)
            {
                var notice = new CupNotice { cupId = id, type = type, dayTicks = day.Date.Ticks };
                if (!Settings.IsEmailEnabled(type) || cupNotices.ContainsKey(notice.Key))
                    return;
                CaptureCupReport(notice);
                cupNotices.Add(notice.Key, notice);
            }

            void Start(int id, bool joined)
            {
                Deliver(id, Email.CupOfficialBegin);
                if (joined)
                    Deliver(id, Email.CupSecretaryBegin);
            }

            foreach (var cup in openingCups.Values.Where(cup => cup.HasDraw))
            {
                if (cup.FirstDay == day.Date.AddDays(1))
                    Start(cup.Id, cup.Entered);
                if (cup.LastDay == day.Date.AddDays(-1) && cup.Completed)
                    Deliver(cup.Id, Email.CupOfficialEnd);
            }

            void CheckWorld(int id)
            {
                var cup = WorldCups.Definition(id, day.Year);
                bool starts = cup.FirstMatch.Date == day.Date.AddDays(1);
                if (!starts && cup.KnockoutDates[^1].Date != day.Date.AddDays(-1))
                    return;
                var status = GetWorldCupStatus(id, day);
                if (status.Entry is not (WorldCupEntry.PlayerQualified or WorldCupEntry.AiOnly))
                    return;
                if (starts)
                    Start(id, status.Entry == WorldCupEntry.PlayerQualified);
                else if (status.ChampionTeamId.HasValue)
                    Deliver(id, Email.CupOfficialEnd);
            }

            if (day.Date >= new DateTime(OpeningDate.Year, 6, 1))
            {
                bool fps = GameType == LegacyOpeningConfig.Game.FPS;
                CheckWorld(fps ? World.FpsMidSeason : World.MidSeason);
                CheckWorld(fps ? World.FpsGlobalFinals : World.GlobalFinals);
            }
        }

        internal LegacyOpeningCupRewards.Catalog.Cup CupNoticeDefinition(int id) =>
            config.CupRewards.TryFind(id, 1, out var cup) ? cup :
                throw new InvalidDataException("The cup announcement has no matching competition.");

        internal CupNotice[] CaptureCupNotices(DateTime day) => VisibleCupNotices(day).Select(item => new CupNotice
        {
            type = item.type, cupId = item.cupId, dayTicks = item.dayTicks, read = item.read, confirmed = item.confirmed,
            returning = item.returning, higherDivision = item.higherDivision,
            names = item.names, badges = item.badges, stars = item.stars
        }).ToArray();

        internal void RestoreCupNotices(CupNotice[] saved, DateTime day, bool importing = false)
        {
            cupNotices.Clear();
            foreach (var item in saved ?? Array.Empty<CupNotice>())
            {
                if (item == null || item.dayTicks < OpeningDate.Ticks || item.dayTicks > day.Date.Ticks ||
                    item.dayTicks % TimeSpan.TicksPerDay != 0 ||
                    item.type is not (Email.CupOfficialBegin or Email.CupOfficialEnd or Email.CupSecretaryBegin) ||
                    item.confirmed && (!item.read || item.Personal) || !cupNotices.TryAdd(item.Key, item))
                    throw new InvalidDataException("Invalid or duplicate cup announcement.");

                DateTime first, last;
                if (World.Supports(GameType, item.cupId))
                {
                    var world = GetWorldCupStatus(item.cupId, item.Day);
                    if (world.Entry is not (WorldCupEntry.AiOnly or WorldCupEntry.PlayerQualified) ||
                        item.Personal && world.Entry != WorldCupEntry.PlayerQualified ||
                        item.Ended && !world.ChampionTeamId.HasValue)
                        throw new InvalidDataException("World cup announcement without a matching edition.");
                    first = world.Definition.FirstMatch.Date;
                    last = world.Definition.KnockoutDates[^1].Date;
                }
                else
                {
                    var cup = GetOpeningCupEdition(item.cupId, item.Year);
                    if (!cup.HasDraw || item.Personal && !cup.Entered || item.Ended && !cup.Completed)
                        throw new InvalidDataException("Cup announcement without a matching draw.");
                    first = cup.FirstDay;
                    last = cup.LastDay;
                }
                if (item.Day != (item.Ended ? last.AddDays(1) : first.AddDays(-1)))
                    throw new InvalidDataException("The cup announcement date does not match its edition.");
                if (importing)
                    CaptureCupReport(item);
                int count = item.Ended ? 3 : CupNoticeDefinition(item.cupId).Entrants;
                if (item.names?.Length != count || item.names.Any(string.IsNullOrWhiteSpace) ||
                    item.Ended && (item.badges?.Length != 3 || item.stars?.Length != 5 || item.stars.Any(star => star == null)))
                    throw new InvalidDataException("Incomplete cup announcement.");
            }
        }
    }
}
