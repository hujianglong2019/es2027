using System;
using System.Collections.Generic;

namespace ESportsClub.Simulation
{
    public sealed class LegacyMobaHeroProfile
    {
        private readonly (int Level, float Health, float Attack)[] levelEffects;
        private readonly (int MinGold, float Attack)[] economicEffects;
        private readonly (int StartMinute, int EndMinute, float Attack)[] strongPeriods;
        private readonly Dictionary<int, float> partners;
        private readonly Dictionary<int, float> counters;

        internal LegacyMobaHeroProfile(int id, int initialHealth, int healthPerLevel, int initialAttack,
            int attackPerLevel, int defenseAbility, int offenseAbility,
            (int Level, float Health, float Attack)[] levelEffects,
            (int MinGold, float Attack)[] economicEffects,
            (int StartMinute, int EndMinute, float Attack)[] strongPeriods,
            Dictionary<int, float> partners, Dictionary<int, float> counters)
        {
            Id = id;
            InitialHealth = initialHealth;
            HealthPerLevel = healthPerLevel;
            InitialAttack = initialAttack;
            AttackPerLevel = attackPerLevel;
            DefenseAbility = defenseAbility;
            OffenseAbility = offenseAbility;
            this.levelEffects = levelEffects;
            this.economicEffects = economicEffects;
            this.strongPeriods = strongPeriods;
            this.partners = partners;
            this.counters = counters;
        }

        public int Id { get; }
        public int InitialHealth { get; }
        public int HealthPerLevel { get; }
        public int InitialAttack { get; }
        public int AttackPerLevel { get; }
        public int DefenseAbility { get; }
        public int OffenseAbility { get; }
        public float DamageBonusFromOffense => Math.Clamp((OffenseAbility - 5) * 0.06f, -0.3f, 0.3f);
        public float DamageReductionFromDefense => Math.Clamp((DefenseAbility - 5) * 0.06f, -0.3f, 0.3f);

        public float DamageBonusAtLevel(int attackerLevel)
        {
            float bonus = 0;
            foreach (var effect in levelEffects)
                if (attackerLevel >= effect.Level)
                    bonus += effect.Attack;
            return bonus;
        }

        // The original compares the defending champion's milestones against the attacker's level.
        public float DamageReductionAtLevel(int attackerLevel)
        {
            float bonus = 0;
            foreach (var effect in levelEffects)
                if (attackerLevel >= effect.Level)
                    bonus += effect.Health;
            return bonus;
        }

        public float EconomicDamageBonus(float currentGold)
        {
            int gold = (int)currentGold;
            float bonus = 0;
            foreach (var band in economicEffects)
            {
                if (gold <= band.MinGold)
                    break;
                bonus = band.Attack;
            }
            return bonus;
        }

        public float StrongPeriodDamageBonus(int gameMinute)
        {
            foreach (var period in strongPeriods)
                if (gameMinute >= period.StartMinute && gameMinute < period.EndMinute)
                    return period.Attack;
            return 0;
        }

        public float PartnerDamageBonus(int allyHeroId) => partners.TryGetValue(allyHeroId, out float bonus) ? bonus : 0;
        public float CounterDamageBonus(int enemyHeroId) => counters.TryGetValue(enemyHeroId, out float bonus) ? bonus : 0;
    }

    public sealed class LegacyMobaHeroStats
    {
        private static readonly float[] LevelExperience =
        {
            0, 280, 620, 1080, 1720, 2600, 3750, 4930, 6200, 7550, 8975, 10470, 12035, 13720, 15425, 17200, 19070, 20985
        };

        // The active buffs retain the original insertion order by monster type, then by acquisition.
        private readonly Dictionary<LegacyMobaMonsterType, List<(LegacyMobaMonsterBuff Buff, int RemainingTicks)>> buffs = new();
        private readonly Func<int, float, (float Health, float Attack)> careerValues;

        public LegacyMobaHeroProfile Hero { get; }
        public int Level { get; private set; } = 1;
        public float Experience { get; private set; }
        public float Gold { get; private set; }
        public float MaximumHealth { get; private set; }
        public float BaseHealth => careerValues?.Invoke(Level, Gold).Health ?? Hero.InitialHealth + (Level - 1) * Hero.HealthPerLevel;
        public float BaseAttack => careerValues?.Invoke(Level, Gold).Attack ?? Hero.InitialAttack + (Level - 1) * Hero.AttackPerLevel;
        public int GoldHealth => careerValues == null ? (int)(Math.Clamp(Gold, 0, 20000) / 100 * 1.5f * Hero.DefenseAbility) : 0;
        public int GoldAttack => careerValues == null ? (int)(Math.Clamp(Gold, 0, 20000) / 100 * 0.2f * Hero.OffenseAbility) : 0;

        internal float MonsterHealth => (BaseHealth + GoldHealth) * SumMonsterBonus(health: true);
        internal float MonsterAttack => (BaseAttack + GoldAttack) * SumMonsterBonus(health: false);

        public float Attack
        {
            get
            {
                float attack = BaseAttack + GoldAttack;
                return attack + attack * SumMonsterBonus(health: false);
            }
        }

        public LegacyMobaHeroStats(LegacyMobaHeroProfile hero) : this(hero, null) { }

        internal LegacyMobaHeroStats(LegacyMobaHeroProfile hero, Func<int, float, (float Health, float Attack)> careerValues)
        {
            Hero = hero ?? throw new ArgumentNullException(nameof(hero));
            this.careerValues = careerValues;
            ResetHealth();
        }

        public static float ExperienceThreshold(int level)
        {
            if (level < 1 || level > LevelExperience.Length)
                throw new ArgumentOutOfRangeException(nameof(level));
            return LevelExperience[level - 1];
        }

        public static float FarmBonus(float farm, float teammateBoost) => -1 * (100 - (farm + teammateBoost)) / 135;

        public static float CreepExperience(float sharedExperience, float experiencePerMinion, float minionsLost,
            LegacyMobaEventPhase phase)
        {
            float multiplier = phase switch
            {
                LegacyMobaEventPhase.Early => 1,
                LegacyMobaEventPhase.Middle => 1.3f,
                _ => 1.6f
            };
            return (sharedExperience - experiencePerMinion * minionsLost) * multiplier;
        }

        public void AddGold(float value) => Gold += value;

        public float AddExperience(float value, float currentHealth)
        {
            Experience += value;
            if (currentHealth < 0 || Level >= LevelExperience.Length)
                return currentHealth;

            // Exact equality does not level up. Each intervening level rescales current HP.
            for (int i = Level; i < LevelExperience.Length; i++)
            {
                if (Experience > LevelExperience[i])
                {
                    Level = i + 1;
                    float health = CalculateHealth();
                    currentHealth *= health / MaximumHealth;
                    MaximumHealth = health;
                }
            }
            return currentHealth;
        }

        internal void RestoreCareerMaximum(float maximum) => MaximumHealth = maximum;

        public float ResetHealth()
        {
            MaximumHealth = CalculateHealth();
            return MaximumHealth;
        }

        public float Recover(float currentHealth, float amount)
        {
            currentHealth += amount;
            return currentHealth > MaximumHealth ? MaximumHealth : currentHealth;
        }

        public void AddMonsterBuff(LegacyMobaMonsterType type, LegacyMobaMonsterBuff? buff)
        {
            if (!buff.HasValue)
                return;
            if (!buffs.TryGetValue(type, out var active))
                buffs.Add(type, active = new List<(LegacyMobaMonsterBuff, int)>());
            active.Add((buff.Value, buff.Value.InitialCooldown));
        }

        public void Tick(int secondsPerTick)
        {
            foreach (var active in buffs.Values)
            {
                for (int i = active.Count - 1; i >= 0; i--)
                {
                    var (buff, remainingTicks) = active[i];
                    if (remainingTicks <= 1)
                        active.RemoveAt(i);
                    else
                        active[i] = (buff, remainingTicks - 1);
                }
            }
            AddGold(2 * secondsPerTick);
        }

        private float CalculateHealth()
        {
            float health = BaseHealth + GoldHealth;
            return health + health * SumMonsterBonus(health: true);
        }

        private float SumMonsterBonus(bool health)
        {
            float bonus = 0;
            foreach (var list in buffs.Values)
                foreach (var entry in list)
                    if (entry.Buff.Duration > 0)
                        bonus += health ? entry.Buff.HealthGrowthBonus : entry.Buff.AttackBonus;
            return bonus;
        }
    }
}
