using System;
using System.Collections.Generic;
using UnityEngine;
using Role = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;

namespace ESportsClub.Simulation
{
    internal sealed class LegacyMobaLaneCreeps
    {
        internal sealed class Wave : LegacyMobaCombatActor
        {
            private readonly LegacyMobaLaneCreeps owner;
            private Vector2Int nextPosition;
            private int healthLockTick;
            private int spawnGameSeconds;
            internal int SpawnGameSeconds => spawnGameSeconds;
            private float experience;

            public int Side { get; private set; }
            public LegacyMobaLane Lane { get; private set; }
            public Vector2Int Position { get; private set; }
            internal Wave Target { get; set; }

            internal Wave(LegacyMobaLaneCreeps owner) : base(0, 0)
            {
                this.owner = owner;
            }

            internal void Spawn(int side, LegacyMobaLane lane, int gameSeconds)
            {
                Side = side;
                Lane = lane;
                var (x, y) = LegacyMobaCreepRules.SpawnPosition(side);
                Position = nextPosition = new Vector2Int(x, y);
                Target = null;
                healthLockTick = -1;
                var stats = LegacyMobaCreepRules.GetInitialWaveStats(gameSeconds, LegacyMobaMatchClock.SecondsPerTick);
                experience = stats.Experience;
                MaximumHealth = stats.Health;
                Attack = stats.Attack;
                ResetHealth();
                spawnGameSeconds = gameSeconds;
            }

            internal void Move()
            {
                if (owner.MeetsEnemy(1 - Side, Lane, Position))
                    return;

                Position = nextPosition;
                IReadOnlyList<Vector2Int> route = owner.world.Map.GetLanePath(Lane);
                for (int index = 0; index < route.Count; index++)
                {
                    if (route[index] != Position)
                        continue;
                    int nextIndex = index + (Side == 0 ? 1 : -1);
                    if ((uint)nextIndex < route.Count)
                        nextPosition = route[nextIndex];
                    return;
                }
            }

            internal Wave Fight()
            {
                if (Target == null && !owner.world.Early)
                    Target = owner.FindTarget(1 - Side, Lane, Position, 0);

                if (Target != null && Target.Position == Position)
                {
                    Target.ReceiveDamage(this, GetAttack());
                    return Target.IsDead ? Target : null;
                }

                var tower = owner.world.TowerAt(Position);
                if (tower != null && tower.Side != Side && !tower.IsDead && tower.Type != LegacyMobaTowerType.Nexus)
                    tower.ReceiveDamage(this, GetAttack() / 100);
                return null;
            }

            public override float GetAttack() =>
                owner.world.DeepLate && Side != owner.world.InferiorSide ? base.GetAttack() * 2 : base.GetAttack();

            public override float ReceiveDamage(LegacyMobaCombatActor attacker, float damage)
            {
                if (IsDead)
                    return 0;

                var nearby = owner.world.PlayersWithin(Side, Position, 1);
                if (nearby.Count > 0 && owner.FrontWaveCount(Side, Lane, owner.FrontPosition(Side, Lane)) == 1)
                {
                    if (!owner.world.InLate || SumBattlePower(nearby) >
                        SumBattlePower(owner.world.PlayersWithin(1 - Side, Position, 1)))
                        return 0;

                    if (CurrentHealth > 1 && CurrentHealth - damage < 1)
                    {
                        healthLockTick = owner.tick;
                        damage = CurrentHealth - 1;
                    }
                    else if (CurrentHealth <= 1 && (owner.tick == healthLockTick || owner.tick == healthLockTick + 1))
                    {
                        damage = 0;
                    }
                }

                base.ReceiveDamage(attacker, damage);
                if (IsDead)
                    AwardResources();
                return damage;
            }

            internal void ForceClear()
            {
                if (IsDead)
                    return;
                base.ReceiveDamage(null, CurrentHealth);
                AwardResources();
            }

            private void AwardResources()
            {
                int minionCount = LegacyMobaCreepRules.WaveMembers.Count;
                var nearby = owner.world.PlayersWithin(1 - Side, Position, 2);
                foreach (var player in nearby)
                    player.AwardCreepExperience(experience / nearby.Count, experience / minionCount);

                var lastHitPlayers = owner.world.PlayersWithin(1 - Side, Position, 0);
                if (lastHitPlayers.Count == 0)
                    return;

                var minions = LegacyMobaCreepRules.WaveMembers;
                int perPlayer = minionCount / lastHitPlayers.Count;
                int unallocated = minionCount;
                var carry = lastHitPlayers.Find(player => player.Role == Role.Adc);
                for (int index = 0; index < lastHitPlayers.Count; index++)
                {
                    // The original grants the remaining count at each iteration as its list grows.
                    unallocated -= perPlayer;
                    int awardedCount = perPlayer + unallocated;
                    var player = lastHitPlayers[index];
                    var recipient = player.Role == Role.Support && carry != null ? carry : player;
                    var hits = new LegacyMobaCreepType[awardedCount];
                    for (int hit = 0; hit < hits.Length; hit++)
                        hits[hit] = minions[index * perPlayer + hit];
                    recipient.AwardCreepLastHits(hits, spawnGameSeconds);
                }
            }

            private static float SumBattlePower(IEnumerable<LegacyMobaBattlefieldPlayer> players)
            {
                float power = 0;
                foreach (var player in players)
                    power += player.BattlePower;
                return power;
            }
        }

        private readonly LegacyMobaBattlefield world;
        private readonly LegacyMobaCreepSchedule schedule = new();
        private readonly List<Wave> pool = new();
        private readonly List<Wave> ticking = new();
        private readonly Wave[] spawn = new Wave[LegacyMobaCreepRules.SpawnOrder.Count];
        private int tick;

        internal LegacyMobaLaneCreeps(LegacyMobaBattlefield world)
        {
            this.world = world;
            Waves = pool.AsReadOnly();
        }

        internal IReadOnlyList<Wave> Waves { get; }
        internal int WaveNumber => schedule.WaveNumber;

        internal void Tick(int tickCount)
        {
            tick = tickCount;
            int gameSeconds = tick * LegacyMobaMatchClock.SecondsPerTick;
            if (schedule.Tick(gameSeconds))
            {
                var order = LegacyMobaCreepRules.SpawnOrder;
                for (int index = 0; index < spawn.Length; index++)
                {
                    var wave = pool.Find(item => item.IsDead);
                    if (wave == null)
                    {
                        wave = new Wave(this);
                        pool.Add(wave);
                    }
                    wave.Spawn(order[index].Side, order[index].Lane, gameSeconds);
                    spawn[index] = wave;
                }
                for (int index = 0; index < spawn.Length; index++)
                    spawn[index].Target = spawn[order[index].OpposingWaveIndex];
            }

            ticking.Clear();
            foreach (var wave in pool)
                if (!wave.IsDead)
                    ticking.Add(wave);

            foreach (var wave in ticking)
                wave.Move();
            foreach (var wave in ticking)
            {
                var killed = wave.Fight();
                if (killed == null)
                    continue;
                foreach (var other in ticking)
                    if (other.Target == killed)
                        other.Target = null;
            }
        }

        internal Wave FindTarget(int side, LegacyMobaLane lane, Vector2Int position, int range)
        {
            var candidates = new List<Wave>();
            foreach (var wave in pool)
                if (Matches(wave, side, lane) && LegacyMobaBattlefield.GridDistance(wave.Position, position) <= range)
                    candidates.Add(wave);
            LegacyMobaOrdering.Sort(candidates, (left, right) => left.CurrentHealth.CompareTo(right.CurrentHealth));
            return candidates.Count == 0 ? null : candidates[0];
        }

        internal Vector2Int FrontPosition(int side, LegacyMobaLane lane)
        {
            var home = world.Fountain(side);
            var front = world.OuterLiveTower(side, lane).Position;
            Vector2Int towerPosition = new(front.X, front.Y);
            Vector2Int farthest = home;
            int distance = int.MinValue;
            foreach (var wave in pool)
            {
                if (wave.IsDead || wave.Side != side || wave.Lane != lane)
                    continue;
                int waveDistance = (wave.Position - home).sqrMagnitude;
                if (waveDistance > distance)
                {
                    distance = waveDistance;
                    farthest = wave.Position;
                }
            }
            return (towerPosition - home).sqrMagnitude > distance ? towerPosition : farthest;
        }

        internal void Clear(int side, Vector2Int position, int range)
        {
            foreach (var wave in pool)
                if (!wave.IsDead && wave.Side == side && LegacyMobaBattlefield.GridDistance(wave.Position, position) <= range)
                    wave.ForceClear();
        }

        private bool MeetsEnemy(int side, LegacyMobaLane lane, Vector2Int position)
        {
            foreach (var wave in pool)
                if (Matches(wave, side, lane) && wave.Position == position)
                    return true;

            var tower = world.TowerAt(position);
            return (tower != null && !tower.IsDead && tower.Side == side) || world.HasPlayerAt(side, position);
        }

        internal int FrontWaveCount(int side, LegacyMobaLane lane, Vector2Int front)
        {
            int count = 0;
            foreach (var wave in pool)
                if (!wave.IsDead && wave.Side == side && wave.Lane == lane &&
                    LegacyMobaBattlefield.GridDistance(wave.Position, front) <= 1)
                    count++;
            return count;
        }

        private static bool Matches(Wave wave, int side, LegacyMobaLane lane) =>
            !wave.IsDead && wave.Side == side && (wave.Lane == lane || lane == LegacyMobaLane.Base);
    }
}
