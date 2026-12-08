using System;
using System.Collections.Generic;
using System.Linq;
using Position = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;

namespace ESportsClub.Simulation
{
    internal sealed class LegacyMobaSpectatorTimeline
    {
        internal readonly struct Point
        {
            internal readonly int Minute, GoldGap;
            internal Point(int minute, int goldGap) => (Minute, GoldGap) = (minute, goldGap);
        }

        internal enum EventKind { Kill, Tower }

        internal readonly struct MatchEvent
        {
            internal readonly EventKind Kind;
            internal readonly int Minute, Side;
            internal readonly Position Actor;
            internal readonly Position? Victim;
            internal readonly LegacyMobaTowerType? Tower;

            internal MatchEvent(int minute, int side, Position actor, Position victim) =>
                (Kind, Minute, Side, Actor, Victim, Tower) = (EventKind.Kill, minute, side, actor, victim, null);

            internal MatchEvent(int minute, int side, Position actor, LegacyMobaTowerType tower) =>
                (Kind, Minute, Side, Actor, Victim, Tower) = (EventKind.Tower, minute, side, actor, null, tower);
        }

        internal sealed class Snapshot
        {
            internal readonly IReadOnlyList<Point> Points;
            internal readonly IReadOnlyList<MatchEvent> Events;

            internal Snapshot(IEnumerable<Point> points, IEnumerable<MatchEvent> events) =>
                (Points, Events) = (Array.AsReadOnly(points.ToArray()), Array.AsReadOnly(events.ToArray()));
        }

        private readonly LegacyMobaMatchSimulation match;
        private readonly LegacyMobaHeroActor[][] heroes = new LegacyMobaHeroActor[2][];
        private readonly SortedDictionary<int, int> timed = new();
        private readonly Dictionary<int, int> eventGold = new();
        private readonly List<MatchEvent> events = new();
        private readonly HashSet<(EventKind, int)> marked = new();
        private Snapshot snapshot;
        private int previousMinute;

        internal LegacyMobaSpectatorTimeline(LegacyMobaNativeRuntime runtime)
        {
            match = runtime.Match;
            for (int side = 0; side < heroes.Length; side++)
            {
                heroes[side] = match.Battlefield.GetPlayers(side).Cast<LegacyMobaHeroActor>().ToArray();
                foreach (var hero in heroes[side])
                    hero.KilledPlayer += RecordKill;
            }
            match.Battlefield.TowerDestroyed += RecordTower;
            RecordMinute();
        }

        internal void RecordMinute()
        {
            int minute = match.Clock.GameSeconds / 60;
            if (minute == previousMinute || match.Clock.Result.HasValue)
                return;
            timed.Add(minute, Gap());
            previousMinute = minute;
            snapshot = null;
        }

        private int Gap()
        {
            // Preserve the same accumulation order as MobaCoreTeam.GetTeamMoney.
            float blue = 0, red = 0;
            foreach (var hero in heroes[0])
                blue += hero.Gold;
            foreach (var hero in heroes[1])
                red += hero.Gold;
            return (int)(blue - red);
        }

        private void RecordKill(LegacyMobaFighter killer, LegacyMobaFighter victim) =>
            Add(new MatchEvent(match.Clock.GameSeconds / 60, killer.Side, killer.Role, victim.Role));

        private void RecordTower(LegacyMobaTowerCombat tower)
        {
            if (tower.LastAttackingPlayer is LegacyMobaHeroActor hero)
                Add(new MatchEvent(match.Clock.GameSeconds / 60, hero.Side, hero.Role, tower.Type));
        }

        private void Add(MatchEvent entry)
        {
            events.Add(entry);
            if (marked.Add((entry.Kind, entry.Minute)))
                eventGold[entry.Minute] = Gap();
            snapshot = null;
        }

        internal Snapshot Capture()
        {
            if (snapshot != null)
                return snapshot;

            // UITeamMobaEconomicItem keeps each change of lead or slope, plus kill and tower milestones.
            var points = new SortedDictionary<int, int>();
            int previousGap = 0, previousSlope = 0;
            foreach (var (minute, gap) in timed)
            {
                int slope = gap.CompareTo(previousGap);
                if (gap == 0 || Opposite(previousGap, gap) || Opposite(previousSlope, slope))
                    points.Add(minute, gap);
                previousGap = gap;
                previousSlope = slope;
            }
            foreach (var (minute, gap) in eventGold)
                points.TryAdd(minute, gap);

            snapshot = new Snapshot(points.Select(point => new Point(point.Key, point.Value)), events);
            return snapshot;
        }

        private static bool Opposite(int left, int right) => left < 0 && right > 0 || left > 0 && right < 0;
    }
}
