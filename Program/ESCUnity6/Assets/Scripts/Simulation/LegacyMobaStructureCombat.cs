using System;
using System.Collections.Generic;

namespace ESportsClub.Simulation
{
    public sealed class LegacyMobaTowerCombat : LegacyMobaCombatActor
    {
        private readonly Func<LegacyMobaTowerCombat, bool> defendingTeamInCombat;
        private readonly Func<LegacyMobaTowerCombat, bool> friendlyPlayerAtNexus;

        public LegacyMobaTowerBalance Balance { get; }
        public LegacyMobaTowerType Type => Balance.Type;
        // GetTowerLane in the original uses MidLane as the fallback for Nexus and Any.
        public LegacyMobaLane Lane => Type == LegacyMobaTowerType.Nexus || Type == LegacyMobaTowerType.Any
            ? LegacyMobaLane.MidLane
            : Balance.Lane;
        public int Side { get; }
        public (int X, int Y) Position { get; }
        public LegacyMobaCombatActor LastAttackingPlayer { get; private set; }

        public event Action<LegacyMobaCombatActor> Killed;

        public LegacyMobaTowerCombat(LegacyMobaTowerType type, int side,
            Func<LegacyMobaTowerCombat, bool> defendingTeamInCombat,
            Func<LegacyMobaTowerCombat, bool> friendlyPlayerAtNexus)
            : this(LegacyMobaBalance.GetTower(type), side, defendingTeamInCombat, friendlyPlayerAtNexus)
        {
        }

        private LegacyMobaTowerCombat(LegacyMobaTowerBalance balance, int side,
            Func<LegacyMobaTowerCombat, bool> defendingTeamInCombat,
            Func<LegacyMobaTowerCombat, bool> friendlyPlayerAtNexus)
            : base(balance.BaseHealth, balance.Attack)
        {
            Balance = balance;
            Side = side;
            Position = balance.PositionForSide(side);
            this.defendingTeamInCombat = defendingTeamInCombat
                ?? throw new ArgumentNullException(nameof(defendingTeamInCombat));
            this.friendlyPlayerAtNexus = friendlyPlayerAtNexus
                ?? throw new ArgumentNullException(nameof(friendlyPlayerAtNexus));
        }

        public void Tick(IReadOnlyList<LegacyMobaCombatActor> enemiesOnTile, Func<LegacyMobaCombatActor> findEnemyCreep)
        {
            if (IsDead)
                return;

            foreach (var enemy in enemiesOnTile)
            {
                if (!enemy.IsInMobaEvent)
                    enemy.ReceiveDamage(this, GetAttack() / enemiesOnTile.Count / 5);
            }

            var enemyCreep = findEnemyCreep?.Invoke();
            enemyCreep?.ReceiveDamage(this, GetAttack());
        }

        public override float ReceiveDamage(LegacyMobaCombatActor attacker, float damage)
        {
            if (attacker?.IsPlayer == true)
                LastAttackingPlayer = attacker;

            if (damage >= CurrentHealth && defendingTeamInCombat(this))
                damage = CurrentHealth - 1;
            if (Type == LegacyMobaTowerType.Nexus && friendlyPlayerAtNexus(this))
                return 0;

            base.ReceiveDamage(attacker, damage);
            if (IsDead)
                Killed?.Invoke(attacker);

            return damage;
        }
    }

    public sealed class LegacyMobaMonsterCombat : LegacyMobaCombatActor
    {
        private bool killed;

        public LegacyMobaMonsterBalance Balance { get; }
        public LegacyMobaMonsterType Type => Balance.Type;
        public int Side { get; }
        public (int X, int Y) Position { get; }
        public int Level { get; set; }
        public bool HasSpawned { get; private set; }
        public bool InCombat { get; private set; }
        public int RespawnCountdown { get; private set; }

        public event Action<LegacyMobaCombatActor> Killed;

        public LegacyMobaMonsterCombat(LegacyMobaMonsterType type, int side, int level)
            : base(0, 0)
        {
            Balance = LegacyMobaBalance.GetMonster(type);
            Side = side;
            Position = Balance.PositionForSide(side);
            Level = level;
        }

        public void Tick(int gameTime, int secondsPerTick, Func<IReadOnlyList<LegacyMobaCombatActor>> playersOnTile)
        {
            if (Balance.ShouldDisappear(gameTime, InCombat))
            {
                CurrentHealth = 0;
                return;
            }

            if (!HasSpawned && Balance.HasReachedInitialSpawnTime(gameTime))
            {
                HasSpawned = true;
                Respawn();
            }

            if (killed)
            {
                RespawnCountdown -= secondsPerTick;
                if (RespawnCountdown <= 0)
                {
                    killed = false;
                    Respawn();
                }
            }

            if (!InCombat && CurrentHealth < MaximumHealth && !killed)
            {
                CurrentHealth += Balance.OutOfCombatHealthRecovery;
                if (CurrentHealth > MaximumHealth)
                    CurrentHealth = MaximumHealth;
            }

            if (InCombat)
            {
                var targets = playersOnTile();
                if (targets.Count == 0)
                    InCombat = false;
                foreach (var player in targets)
                    player.ReceiveDamage(this, GetAttack());
            }
        }

        public override float ReceiveDamage(LegacyMobaCombatActor attacker, float damage)
        {
            if (IsDead)
                return 0;

            base.ReceiveDamage(attacker, damage);
            InCombat = true;

            if (IsDead)
            {
                killed = true;
                RespawnCountdown = Balance.Timing.RespawnTime;
                Killed?.Invoke(attacker);
            }

            return damage;
        }

        private void Respawn()
        {
            MaximumHealth = Balance.Health.Base + Balance.Health.PerLevel * Level;
            // MobaCoreMonster.Respawn overwrites the scaled attack with zero.
            Attack = 0;
            ResetHealth();
        }
    }
}
