using System;
using System.Collections.Generic;

namespace ESportsClub.Simulation
{
    public enum LegacyMobaCreepType
    {
        MeleeMinion,
        CasterMinion,
        SiegeMinion,
        SuperMinion
    }

    public sealed class LegacyMobaCreepSchedule
    {
        public const int FirstSpawnTime = 75;
        public const int SpawnInterval = 30;

        public int WaveNumber { get; private set; }

        public bool Tick(int gameTime)
        {
            if (gameTime < FirstSpawnTime || (gameTime - FirstSpawnTime) % SpawnInterval != 0)
                return false;

            WaveNumber++;
            return true;
        }

        public void Reset() => WaveNumber = 0;
    }

    public static class LegacyMobaCreepRules
    {
        // CfgMobaCoreCreep supplies the growth increments and divisors independently.
        private static readonly CreepBalance[] Balances =
        {
            new(health: (455, 20, 90), attack: (12, 0, 90), gold: (20.5f, 0.125f, 90), experience: 59),
            new(health: (290, 15, 90), attack: (22.5f, 1.5f, 90), gold: (17.5f, 0.125f, 90), experience: 29),
            new(health: (805, 27, 90), attack: (39.5f, 1.5f, 90), gold: (45.5f, 0.35f, 90), experience: 92),
            new(health: (1500, 200, 180), attack: (190, 10, 180), gold: (40, 1, 180), experience: 97)
        };

        // MobaCoreCreepWave.Init only adds the six active melee and caster entries.
        public static IReadOnlyList<LegacyMobaCreepType> WaveMembers { get; } =
            Array.AsReadOnly(new[]
            {
                LegacyMobaCreepType.MeleeMinion,
                LegacyMobaCreepType.MeleeMinion,
                LegacyMobaCreepType.MeleeMinion,
                LegacyMobaCreepType.CasterMinion,
                LegacyMobaCreepType.CasterMinion,
                LegacyMobaCreepType.CasterMinion
            });

        public static IReadOnlyList<(int Side, LegacyMobaLane Lane, int OpposingWaveIndex)> SpawnOrder { get; } =
            Array.AsReadOnly(new[]
            {
                (0, LegacyMobaLane.TopLane, 3),
                (0, LegacyMobaLane.MidLane, 4),
                (0, LegacyMobaLane.BotLane, 5),
                (1, LegacyMobaLane.TopLane, 0),
                (1, LegacyMobaLane.MidLane, 1),
                (1, LegacyMobaLane.BotLane, 2)
            });

        public static (int X, int Y) SpawnPosition(int side) =>
            LegacyMobaBalance.GetTower(LegacyMobaTowerType.Nexus).PositionForSide(side);

        public static (float Health, float Attack, float Gold, float Experience) GetMinionStats(
            LegacyMobaCreepType type, int gameTime)
        {
            if ((uint)type >= Balances.Length)
                throw new ArgumentOutOfRangeException(nameof(type));

            var balance = Balances[(int)type];
            return (Grow(balance.Health, gameTime), Grow(balance.Attack, gameTime),
                Grow(balance.Gold, gameTime), balance.Experience);
        }

        public static (float Health, float Attack, float Experience) GetInitialWaveStats(int gameTime,
            int secondsPerTick)
        {
            float health = 0;
            float attack = 0;
            float experience = 0;
            foreach (var type in WaveMembers)
            {
                var minion = GetMinionStats(type, gameTime);
                health += minion.Health;
                attack += minion.Attack;
                experience += minion.Experience;
            }

            attack *= (float)secondsPerTick / 2;
            return (health, attack, experience);
        }

        private static float Grow((float Base, float Increase, int Step) value, int gameTime) =>
            value.Base + value.Increase * gameTime / value.Step;

        private readonly struct CreepBalance
        {
            public (float Base, float Increase, int Step) Health { get; }
            public (float Base, float Increase, int Step) Attack { get; }
            public (float Base, float Increase, int Step) Gold { get; }
            public float Experience { get; }

            public CreepBalance((float Base, float Increase, int Step) health, (float Base, float Increase, int Step) attack,
                (float Base, float Increase, int Step) gold, float experience)
            {
                Health = health;
                Attack = attack;
                Gold = gold;
                Experience = experience;
            }
        }
    }
}
