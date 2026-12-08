using System;
using System.Collections.Generic;

namespace ESportsClub.Simulation
{
    public enum LegacyMobaTowerType
    {
        OuterTowerTop,
        OuterTowerMid,
        OuterTowerBot,
        InnerTowerTop,
        InnerTowerMid,
        InnerTowerBot,
        InhibTowerTop,
        InhibTowerMid,
        InhibTowerBot,
        Nexus,
        Any
    }

    public enum LegacyMobaLane
    {
        TopLane,
        MidLane,
        BotLane,
        Base,
        None
    }

    public enum LegacyMobaMonsterType
    {
        BaronNashor,
        RiftHerald,
        Dragon,
        BlueSentinel,
        RedBrambleback,
        Krugs,
        Gromp,
        CrimsonRaptor,
        Wolf
    }

    public readonly struct LegacyMobaKillReward
    {
        public float Gold { get; }
        public float TeamGold { get; }
        public float Experience { get; }
        public float TeamExperience { get; }

        internal LegacyMobaKillReward(float gold, float teamGold, float experience, float teamExperience)
        {
            Gold = gold;
            TeamGold = teamGold;
            Experience = experience;
            TeamExperience = teamExperience;
        }
    }

    public readonly struct LegacyMobaTowerBalance
    {
        public LegacyMobaTowerType Type { get; }
        public LegacyMobaLane Lane { get; }
        public (int X, int Y) Side0Position { get; }
        public (int X, int Y) Side1Position { get; }
        public float BaseHealth { get; }
        public float Attack { get; }
        public LegacyMobaKillReward Reward { get; }

        internal LegacyMobaTowerBalance(LegacyMobaTowerType type, LegacyMobaLane lane,
            (int X, int Y) side0Position, (int X, int Y) side1Position,
            float baseHealth, float attack, LegacyMobaKillReward reward)
        {
            Type = type;
            Lane = lane;
            Side0Position = side0Position;
            Side1Position = side1Position;
            BaseHealth = baseHealth;
            Attack = attack;
            Reward = reward;
        }

        public (int X, int Y) PositionForSide(int side) => side == 0 ? Side0Position : Side1Position;
    }

    public readonly struct LegacyMobaMonsterStat
    {
        public float Base { get; }
        public float PerLevel { get; }
        public float Maximum { get; }

        internal LegacyMobaMonsterStat(float baseValue, float perLevel, float maximum)
        {
            Base = baseValue;
            PerLevel = perLevel;
            Maximum = maximum;
        }
    }

    public readonly struct LegacyMobaMonsterBuff
    {
        public float HealthGrowthBonus { get; }
        public float AttackBonus { get; }
        public int Duration { get; }
        public int InitialCooldown => Duration;

        internal LegacyMobaMonsterBuff(float healthGrowthBonus, float attackBonus, int duration)
        {
            HealthGrowthBonus = healthGrowthBonus;
            AttackBonus = attackBonus;
            Duration = duration;
        }
    }

    public readonly struct LegacyMobaMonsterTiming
    {
        public int InitialTime { get; }
        public int RespawnTime { get; }
        public int DisappearTime { get; }
        public int ForcedDisappearTime { get; }

        internal LegacyMobaMonsterTiming(int initialTime, int respawnTime, int disappearTime = 0,
            int forcedDisappearTime = 0)
        {
            InitialTime = initialTime;
            RespawnTime = respawnTime;
            DisappearTime = disappearTime;
            ForcedDisappearTime = forcedDisappearTime;
        }
    }

    public readonly struct LegacyMobaMonsterBalance
    {
        public LegacyMobaMonsterType Type { get; }
        public (int X, int Y) Side0Position { get; }
        public (int X, int Y) Side1Position { get; }
        public LegacyMobaMonsterStat Health { get; }
        public int OutOfCombatHealthRecovery { get; }
        public LegacyMobaMonsterStat Attack { get; }
        public LegacyMobaKillReward Reward { get; }
        public LegacyMobaMonsterTiming Timing { get; }
        public LegacyMobaMonsterBuff? Buff { get; }

        internal LegacyMobaMonsterBalance(LegacyMobaMonsterType type, (int X, int Y) side0Position,
            (int X, int Y) side1Position, LegacyMobaMonsterStat health, int outOfCombatHealthRecovery,
            LegacyMobaMonsterStat attack, LegacyMobaKillReward reward, LegacyMobaMonsterTiming timing,
            LegacyMobaMonsterBuff? buff = null)
        {
            Type = type;
            Side0Position = side0Position;
            Side1Position = side1Position;
            Health = health;
            OutOfCombatHealthRecovery = outOfCombatHealthRecovery;
            Attack = attack;
            Reward = reward;
            Timing = timing;
            Buff = buff;
        }

        public (int X, int Y) PositionForSide(int side) => side == 0 ? Side0Position : Side1Position;

        public bool HasReachedInitialSpawnTime(int gameTime) => gameTime >= Timing.InitialTime;

        public bool ShouldDisappear(int gameTime, bool inCombat) => Type == LegacyMobaMonsterType.RiftHerald
            && (gameTime >= Timing.ForcedDisappearTime || (!inCombat && gameTime >= Timing.DisappearTime));
    }

    public static class LegacyMobaBalance
    {
        // Original EMGame_A4 values from CfgMobaCoreTower and CfgMobaCoreMonster.
        private static readonly LegacyMobaKillReward OuterReward = new(250, 100, 0, 0);
        private static readonly LegacyMobaKillReward InnerReward = new(175, 125, 0, 0);
        private static readonly LegacyMobaKillReward InhibReward = new(50, 150, 0, 100);

        // The original configuration includes a selector with a default-valued row.
        private static readonly LegacyMobaTowerBalance AnyTower =
            new(LegacyMobaTowerType.Any, LegacyMobaLane.TopLane, default, default, 0, 0, default);

        public static IReadOnlyList<LegacyMobaTowerBalance> Towers { get; } = Array.AsReadOnly(
            new LegacyMobaTowerBalance[]
            {
                new(LegacyMobaTowerType.OuterTowerTop, LegacyMobaLane.TopLane, (1, 12), (5, 16), 3500, 185, OuterReward),
                new(LegacyMobaTowerType.OuterTowerMid, LegacyMobaLane.MidLane, (7, 7), (10, 10), 3500, 185, OuterReward),
                new(LegacyMobaTowerType.OuterTowerBot, LegacyMobaLane.BotLane, (12, 1), (16, 5), 3500, 185, OuterReward),
                new(LegacyMobaTowerType.InnerTowerTop, LegacyMobaLane.TopLane, (1, 8), (9, 16), 3300, 205, InnerReward),
                new(LegacyMobaTowerType.InnerTowerMid, LegacyMobaLane.MidLane, (5, 5), (12, 12), 3300, 205, InnerReward),
                new(LegacyMobaTowerType.InnerTowerBot, LegacyMobaLane.BotLane, (8, 1), (16, 9), 3300, 205, InnerReward),
                new(LegacyMobaTowerType.InhibTowerTop, LegacyMobaLane.TopLane, (1, 4), (13, 16), 3300, 205, InhibReward),
                new(LegacyMobaTowerType.InhibTowerMid, LegacyMobaLane.MidLane, (3, 3), (14, 14), 3300, 205, InhibReward),
                new(LegacyMobaTowerType.InhibTowerBot, LegacyMobaLane.BotLane, (4, 1), (16, 13), 3300, 205, InhibReward),
                new(LegacyMobaTowerType.Nexus, LegacyMobaLane.Base, (1, 1), (16, 16), 5500, 0, new(0, 50, 0, 0))
            });

        public static IReadOnlyList<LegacyMobaMonsterBalance> Monsters { get; } = Array.AsReadOnly(
            new LegacyMobaMonsterBalance[]
            {
                // The original uses large initial times for the three neutral objectives.
                new(LegacyMobaMonsterType.BaronNashor, (6, 12), (6, 12),
                    health: new(6400, 180, 10000), outOfCombatHealthRecovery: 1000, attack: new(240, 10, 310),
                    reward: new(25, 300, 300, 800), timing: new(9991200, 420),
                    buff: new LegacyMobaMonsterBuff(0.15f, 0.15f, 240)),
                new(LegacyMobaMonsterType.RiftHerald, (6, 12), (6, 12),
                    health: new(10000, 500, 16000), outOfCombatHealthRecovery: 1000, attack: new(100, 20, 250),
                    reward: new(100, 0, 200, 0), timing: new(9999600, 300, 1185, 1195),
                    buff: new LegacyMobaMonsterBuff(0, 0.15f, 1200)),
                new(LegacyMobaMonsterType.Dragon, (11, 5), (11, 5),
                    health: new(3500, 240, 16000), outOfCombatHealthRecovery: 1000, attack: new(50, 0, 50),
                    reward: new(25, 0, 200, 0), timing: new(9999150, 360),
                    buff: new LegacyMobaMonsterBuff(0.15f, 0, 180)),
                new(LegacyMobaMonsterType.BlueSentinel, (5, 9), (12, 8),
                    health: new(2100, 150, 3675), outOfCombatHealthRecovery: 1000, attack: new(80, 30, 300),
                    reward: new(100, 0, 200, 0), timing: new(100, 300)),
                new(LegacyMobaMonsterType.RedBrambleback, (8, 4), (9, 13),
                    health: new(2100, 150, 3675), outOfCombatHealthRecovery: 1000, attack: new(80, 30, 300),
                    reward: new(100, 0, 200, 0), timing: new(100, 300)),
                new(LegacyMobaMonsterType.Krugs, (10, 3), (7, 14),
                    health: new(1200, 80, 2400), outOfCombatHealthRecovery: 200, attack: new(60, 20, 200),
                    reward: new(100, 0, 150, 0), timing: new(110, 100)),
                new(LegacyMobaMonsterType.Gromp, (3, 10), (14, 7),
                    health: new(1200, 80, 2400), outOfCombatHealthRecovery: 200, attack: new(60, 20, 200),
                    reward: new(100, 0, 150, 0), timing: new(110, 100)),
                new(LegacyMobaMonsterType.CrimsonRaptor, (8, 6), (9, 11),
                    health: new(1000, 80, 2000), outOfCombatHealthRecovery: 200, attack: new(40, 15, 150),
                    reward: new(100, 0, 100, 0), timing: new(100, 100)),
                new(LegacyMobaMonsterType.Wolf, (4, 7), (13, 10),
                    health: new(1000, 80, 2000), outOfCombatHealthRecovery: 200, attack: new(40, 15, 150),
                    reward: new(100, 0, 100, 0), timing: new(100, 100))
            });

        public static LegacyMobaTowerBalance GetTower(LegacyMobaTowerType type)
        {
            if (type == LegacyMobaTowerType.Any)
                return AnyTower;
            if ((uint)type >= Towers.Count)
                throw new ArgumentOutOfRangeException(nameof(type));

            return Towers[(int)type];
        }

        public static LegacyMobaMonsterBalance GetMonster(LegacyMobaMonsterType type)
        {
            if ((uint)type >= Monsters.Count)
                throw new ArgumentOutOfRangeException(nameof(type));

            return Monsters[(int)type];
        }
    }
}
