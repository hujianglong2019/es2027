using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;
using Candidate = ESportsClub.Club.LegacyOpeningRecruitment.Candidate;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningScouting
    {
        internal enum SeekStatus { Running, Completed, Cancelled }

        [Serializable]
        internal sealed class Seek
        {
            public int id, observerId;
            public long startTicks, endTicks;
            public SeekStatus status;
            public bool delivered, read, confirmed;
            internal DateTime Start => new(startTicks);
            internal DateTime End => new(endTicks);
            internal bool Pending => delivered && !confirmed;

            internal Seek Copy() => (Seek)MemberwiseClone();
        }

        internal sealed partial class Rules
        {
            internal int SeekDays { get; private set; }
            private readonly Dictionary<(int, int), (int[] Templates, float[] Weights)> seekPools = new();

            internal IEnumerable<int> SeekTemplateIds => seekPools.Values.SelectMany(pool => pool.Templates).Distinct();

            internal IEnumerable<(int[] Templates, float[] Weights)> PoolsFor(LegacyOpeningStaff observer)
            {
                var areas = observer.ScoutingAreas.Select(area => (area.CompetitionId, area.Expertise)).ToHashSet();
                return seekPools.Where(pair => areas.Contains(pair.Key)).OrderBy(pair => pair.Key.Item1)
                    .ThenBy(pair => pair.Key.Item2).Select(pair => pair.Value);
            }

            private void LoadSeekPools(LuaTable members, LuaTable leagues, Game game)
            {
                var leaguesByTier = new Dictionary<(string Division, int Level), int>();
                leagues.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                        if (row.Get<string>("game") == game.ToString() &&
                            row.Get<string>("type") == (game == Game.MOBA ? "MOBALEAGUE" : "FPSLEAGUE"))
                            leaguesByTier.Add((row.Get<string>("division"), Integer(row, "level", "CfgCompetition")), id);
                });

                using var rows = Table(members, "CfgFreeMemberSeekPool", "CfgTeamMember.lua");
                rows.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                    {
                        if (row.Get<string>("game") != game.ToString() ||
                            !leaguesByTier.TryGetValue((row.Get<string>("division"), Integer(row, "level", "CfgFreeMemberSeekPool")),
                                out int leagueId))
                            return;
                        string context = $"CfgFreeMemberSeekPool[{id}]";
                        int expertise = Integer(row, "knowledge", context);
                        int[] templates = Integers(row, "memberPool", context);
                        using var rate = Table(row, "weight", context);
                        float[] weights = Enumerable.Range(1, rate.Length)
                            .Select(index => (float)Number(rate, index, context)).ToArray();
                        if (templates.Length == 0 || templates.Length != weights.Length || expertise is < 1 or > 3 ||
                            templates.Any(template => template < 1) || weights.Any(weight => weight < 0f) || weights.Sum() <= 0f)
                            throw new InvalidDataException($"Invalid scouting pool {id}.");
                        seekPools.Add((leagueId, expertise), (templates, weights));
                    }
                });
            }
        }

        private const int FirstSeekSequence = 60000000;
        private const int SeekSequenceRange = 1024;
        private readonly List<Seek> seeks = new();
        private readonly Dictionary<int, Candidate[]> scoutReports = new();

        internal int SeekDays => rules.SeekDays;
        internal bool HasPendingSeek => seeks.Any(item => item.Pending);
        internal int UnreadSeeks => VisibleSeeks(league.StaffDate).Count(item => !item.read);

        internal Seek CurrentSeek(int observerId)
        {
            int id = observerId == 0 ? league.Observer?.Staff.Id ?? 0 : observerId;
            return seeks.LastOrDefault(item => item.observerId == id && item.status == SeekStatus.Running);
        }

        internal bool CanSeek(int observerId, DateTime day) =>
            league.Stage == LegacyOpeningLeague.OpeningStage.Confirmed && day.Date >= league.OpeningDate &&
            league.ObserverOn(observerId, day) is { } appointment && CurrentSeek(appointment.Staff.Id) == null &&
            rules.PoolsFor(appointment.Staff).Any();

        internal bool TrySeek(int observerId, DateTime day)
        {
            if (!CanSeek(observerId, day))
                return false;
            seeks.Add(new Seek
            {
                id = seeks.Count + 1, observerId = league.ObserverOn(observerId, day).Value.Staff.Id,
                startTicks = day.Date.Ticks
            });
            return true;
        }

        internal bool StopSeek(int observerId, DateTime day)
        {
            var active = CurrentSeek(observerId);
            if (active == null || day.Date < active.Start || day.Date >= active.Start.AddDays(SeekDays))
                return false;
            active.status = SeekStatus.Cancelled;
            active.endTicks = day.Date.Ticks;
            return true;
        }

        internal IEnumerable<Seek> VisibleSeeks(DateTime day) => seeks.Where(item => item.delivered &&
            item.End <= day.Date && (item.Pending || item.End >= day.Date.AddDays(-30)));

        internal IReadOnlyList<Candidate> SeekResults(Seek seek) => scoutReports.GetValueOrDefault(seek.id) ?? Array.Empty<Candidate>();

        internal bool OwnsReport(Seek seek) => seek != null && seek.delivered && seeks.Contains(seek);

        internal IEnumerable<Candidate> SeekCandidates(DateTime day) => scoutReports.Values.SelectMany(items => items)
            .Where(candidate => candidate.AvailableOn(day));

        internal bool TryConfirmSeek(Seek seek)
        {
            if (seek == null || !seek.Pending || !seeks.Contains(seek))
                return false;
            seek.read = seek.confirmed = true;
            return true;
        }

        internal void AdvanceSeek(DateTime day)
        {
            foreach (var pair in prospects.ToArray())
                if (!pair.Value.AvailableOn(day))
                    ForgetProspect(pair.Key);
            foreach (var mission in seeks.Where(item => item.status == SeekStatus.Running))
            {
                DateTime due = mission.Start.AddDays(SeekDays);
                if (due > day.Date)
                    continue;
                mission.endTicks = due.Ticks;
                if (!league.StaffRecruitment.StaysEmployed(mission.observerId, mission.Start, due,
                    beforeDismissal: true, beforeRetirement: true))
                {
                    mission.status = SeekStatus.Cancelled;
                    continue;
                }
                mission.status = SeekStatus.Completed;
                mission.delivered = league.Settings.IsEmailEnabled(Email.PlayerMarket);
                scoutReports.Add(mission.id, GenerateSeekResults(mission));
            }
        }

        internal LegacyOpeningStaff ScoutFor(Seek seek) => SeekObserver(seek.observerId);
        internal string ScoutName(Seek seek) => ScoutFor(seek).Name;

        private LegacyOpeningStaff SeekObserver(int id) =>
            id == league.Observer?.Staff.Id ? league.Observer.Value.Staff : league.StaffRecruitment.Candidate(id);

        private Candidate[] GenerateSeekResults(Seek mission)
        {
            var observer = SeekObserver(mission.observerId);
            if (!rules.PoolsFor(observer).Any())
                throw new InvalidDataException("A scout cannot report candidates from an unavailable area.");
            var random = new Random(unchecked(seed * 397 ^ mission.observerId ^ (int)mission.startTicks));
            var candidates = new List<Candidate>();
            foreach (var (templates, weights) in rules.PoolsFor(observer))
            {
                float expertises = observer.ScoutingAreas.Count;
                int count = (int)(2.2f + expertises / 4f + random.NextDouble() * expertises / 4f);
                float total = weights.Sum();
                int generated = 0;
                while (generated < count)
                    for (int index = 0; index < templates.Length && generated < count; index++)
                    {
                        if (random.NextDouble() * total >= weights[index])
                            continue;
                        if (candidates.Count >= SeekSequenceRange)
                            throw new InvalidDataException("Scouting report exceeds its candidate sequence.");
                        int sequence = checked(FirstSeekSequence + (mission.id - 1) * SeekSequenceRange + candidates.Count);
                        var (player, lifetime) = league.CreateSoughtProspect(templates[index], sequence, mission.End);
                        candidates.Add(new Candidate(sequence, player, mission.End, mission.End.AddDays(lifetime),
                            (observer.Abilities[0] / 200f, observer.Abilities[1] / 200f)));
                        generated++;
                    }
            }
            return candidates.ToArray();
        }

        internal Seek[] CaptureSeeks() => seeks.Select(seek => seek.Copy()).ToArray();

        internal void RestoreSeekCandidates(Seek[] saved, DateTime day)
        {
            foreach (var row in saved ?? Array.Empty<Seek>())
            {
                if (row == null || row.id != seeks.Count + 1 || row.observerId <= 0 ||
                    row.startTicks < league.OpeningDate.Ticks || row.startTicks > day.Date.Ticks ||
                    row.startTicks % TimeSpan.TicksPerDay != 0 || !Enum.IsDefined(typeof(SeekStatus), row.status) ||
                    row.endTicks > day.Date.Ticks || row.endTicks % TimeSpan.TicksPerDay != 0 ||
                    row.endTicks != 0 && row.endTicks < row.startTicks ||
                    row.delivered && row.status != SeekStatus.Completed || row.read && !row.delivered ||
                    row.confirmed && !row.read)
                    throw new InvalidDataException("Invalid scouting search state.");
                long due = row.Start.AddDays(SeekDays).Ticks;
                if ((row.status == SeekStatus.Running && (row.endTicks != 0 || due <= day.Date.Ticks)) ||
                    (row.status == SeekStatus.Completed && row.endTicks != due) ||
                    (row.status == SeekStatus.Cancelled && (row.endTicks == 0 || row.endTicks > due)) ||
                    seeks.Any(item => item.observerId == row.observerId && item.startTicks <= row.startTicks &&
                        (item.status == SeekStatus.Running || item.endTicks > row.startTicks)))
                    throw new InvalidDataException("Invalid scouting search dates.");
                seeks.Add(row);
                if (row.status == SeekStatus.Completed)
                    scoutReports.Add(row.id, GenerateSeekResults(row));
            }
        }

        internal void ValidateSeekObservers()
        {
            foreach (var seek in seeks)
                if (league.ObserverOn(seek.observerId, seek.Start) == null ||
                    seek.status == SeekStatus.Completed && !league.StaffRecruitment.StaysEmployed(seek.observerId,
                        seek.Start, seek.End, beforeDismissal: true, beforeRetirement: true))
                    throw new InvalidDataException("A scouting search lacks its active observer.");
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        internal (LegacyStarterRoster.Starter Player, int Lifetime) CreateSoughtProspect(int template, int sequence, DateTime day)
        {
            var generator = new LegacyStarterRoster(config, gameSeed ^ sequence, unitySeed ^ sequence);
            return generator.CreateRetirementYouth(template, day);
        }
    }
}
