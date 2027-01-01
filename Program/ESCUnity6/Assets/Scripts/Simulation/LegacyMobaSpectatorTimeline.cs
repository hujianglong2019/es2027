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

        // MobaCorePlayer.KillPlayer counts consecutive kills up to ten ticks apart,
        // independently of the streak it clears on respawn. Each event keeps its own counts.
        internal readonly struct KillSequence
        {
            private readonly int tick, deaths;
            internal readonly int Multi, Streak;
            internal readonly bool FirstBlood;

            internal KillSequence(KillSequence previous, int tick, int deaths, bool firstBlood)
            {
                this.tick = tick;
                this.deaths = deaths;
                FirstBlood = firstBlood;
                Multi = tick > previous.tick + 10 ? 1 : previous.Multi + 1;
                Streak = deaths == previous.deaths ? previous.Streak + 1 : 1;
            }
        }

        internal readonly struct MatchEvent : IEquatable<MatchEvent>
        {
            internal readonly EventKind Kind;
            internal readonly int Minute, Side;
            internal readonly Position Actor;
            internal readonly Position? Victim;
            internal readonly LegacyMobaTowerType? Tower;
            internal readonly KillSequence Kills;
            internal readonly IReadOnlyList<Position> Assistants;

            internal MatchEvent(int minute, int side, Position actor, Position victim, KillSequence kills,
                IReadOnlyList<Position> assistants) =>
                (Kind, Minute, Side, Actor, Victim, Tower, Kills, Assistants) =
                    (EventKind.Kill, minute, side, actor, victim, null, kills, assistants);

            internal MatchEvent(int minute, int side, Position actor, LegacyMobaTowerType tower) =>
                (Kind, Minute, Side, Actor, Victim, Tower, Kills, Assistants) =
                    (EventKind.Tower, minute, side, actor, null, tower, default, Array.Empty<Position>());

            // Full playback and the final chart rebuild independent read-only lists for each victim.
            public bool Equals(MatchEvent other) =>
                Kind == other.Kind && Minute == other.Minute && Side == other.Side && Actor == other.Actor &&
                Victim == other.Victim && Tower == other.Tower && Kills.Equals(other.Kills) &&
                (ReferenceEquals(Assistants, other.Assistants) || Assistants != null && other.Assistants != null &&
                    Assistants.SequenceEqual(other.Assistants));

            public override bool Equals(object obj) => obj is MatchEvent other && Equals(other);

            public override int GetHashCode()
            {
                var hash = new HashCode();
                hash.Add(Kind);
                hash.Add(Minute);
                hash.Add(Side);
                hash.Add(Actor);
                hash.Add(Victim);
                hash.Add(Tower);
                hash.Add(Kills);
                if (Assistants != null)
                    foreach (var role in Assistants)
                        hash.Add(role);
                return hash.ToHashCode();
            }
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
        private readonly Dictionary<LegacyMobaFighter, KillSequence> kills = new();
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

        private void RecordKill(LegacyMobaFighter killer, LegacyMobaFighter victim)
        {
            kills.TryGetValue(killer, out var previous);
            var sequence = new KillSequence(previous, match.Clock.TickCount, killer.Deaths, kills.Count == 0);
            kills[killer] = sequence;
            // MobaGame.AddKillEvent reads this victim's contributors before respawn clears them.
            // Assist counters are updated after this callback and can span several deaths in one tick.
            var assistants = victim.DamageByPlayer.Keys.OfType<LegacyMobaFighter>()
                .Where(player => player != killer).Select(player => player.Role).ToArray();
            Add(new MatchEvent(match.Clock.GameSeconds / 60, killer.Side, killer.Role, victim.Role, sequence,
                Array.AsReadOnly(assistants)));
        }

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
