using System;
using System.Collections.Generic;
using UnityEngine;

namespace ESportsClub.Simulation
{
    public sealed class LegacyCareerChessCombatStats
    {
        private static readonly Lazy<OriginalCatalog> Original = new Lazy<OriginalCatalog>(LoadCatalog);
        // MobaDataConfig._levelUpExperience. Level increases when experience is strictly over the next threshold.
        internal static readonly int[] ExperienceThresholds =
            { 0, 280, 620, 1080, 1720, 2600, 3750, 4930, 6200, 7550, 8975, 10470, 12035, 13720, 15425, 17200, 19070, 20985 };

        private readonly HeroData hero;
        internal readonly AttackData Attack;
        internal readonly LegacyCareerChessTechnique Technique;
        internal readonly bool ReleasedEffects;
        public int HeroId => hero.id;
        public int HeroLevel { get; }
        public float HeroExperience { get; }
        public float EntryGold { get; private set; }

        [Serializable]
        internal struct Link
        {
            [SerializeField] private int hero, ability;
            [SerializeField] private float value;

            internal int Hero => hero;
            internal int Ability => ability;
            internal float Value => value;
        }

        [Serializable]
        internal struct GoldStep
        {
            [SerializeField] private int gold, ability;
            [SerializeField] private float value;

            internal int Gold => gold;
            internal int Ability => ability;
            internal float Value => value;
        }

        // Use the same champion profile for the sheet, the preview and the actual fight.
        internal Link Ally => hero.ally;
        internal Link Enemy => hero.enemy;
        internal IReadOnlyList<GoldStep> GoldSteps => hero.gold;
        internal IEnumerable<(int Level, int Ability, float Value)> LevelBonuses
        {
            get
            {
                foreach (var bonus in hero.levels)
                    yield return (bonus.level, bonus.ability, bonus.value);
            }
        }

        internal static Link AllyLink(int heroId) => GetHero(heroId, true).ally;

        // Gold only increases during a match. Reconstruct the crossed steps from the
        // balance so reopening the panel or joining a later encounter cannot stack them.
        private static float GoldBonus(HeroData profile, int ability, float gold)
        {
            float total = 0;
            foreach (var step in profile.gold)
            {
                if (gold < step.Gold)
                    break;
                if (ability == step.Ability)
                    total += step.Value;
            }
            return total;
        }

        internal float EarnedBonus(int ability, float earned) => GoldBonus(hero, ability, EntryGold + earned);

        public uint AttackSkillId => Attack.id;
        public float Solo { get; }
        public float Teamfight { get; }
        public int? RoleLevel { get; }
        private float? entryMaximumHealth;
        public float MaximumHealth => entryMaximumHealth ?? (Ability(0, HeroLevel) + EarnedBonus(0, 0));
        public int MoveRange => hero.move;
        internal (float Initial, float Increase) BaseGrowth(int ability) =>
            (hero.stats[ability].initial, hero.stats[ability].increase);
        public float AttackRange => Attack.range == 0 ? hero.range : Attack.range;
        internal int AttackKind => (Attack.kind / 100) switch { 1 => 2, 2 => 3, 3 => 1, 4 => 4, _ => 5 };

        private LegacyCareerChessCombatStats(HeroData hero, AttackData attack, int level, float experience,
            float solo, float teamfight, int? roleLevel, uint effectId, bool releasedEffects)
        {
            this.hero = hero;
            Attack = attack;
            ReleasedEffects = releasedEffects;
            Technique = LegacyCareerChessTechnique.Find(effectId, releasedEffects);
            HeroLevel = level;
            HeroExperience = experience;
            Solo = solo;
            Teamfight = teamfight;
            RoleLevel = roleLevel;
        }

        public static LegacyCareerChessCombatStats LoadOriginal(int heroId, int heroLevel, uint attackSkillId,
            float solo, float teamfight, int? roleLevel = null, float? heroExperience = null, uint effectId = 0, float entryGold = 0,
            float? maximumHealth = null, bool releasedBalance = true, bool releasedEffects = true)
        {
            ValidateLevel(heroLevel);
            if ((maximumHealth.HasValue && (!Finite(maximumHealth.Value) || maximumHealth.Value <= 0))
                || !Finite(entryGold) || entryGold < 0 || !Finite(solo) || !Finite(teamfight) || solo < 0 || teamfight < 0 || roleLevel < 0
                || (heroExperience.HasValue && (!Finite(heroExperience.Value) || heroExperience.Value < 0)))
                throw new ArgumentException("Invalid original career combat attributes.");
            AttackData attack = Array.Find(Original.Value.attacks, entry => entry.id == attackSkillId);
            if (attack == null)
                throw new ArgumentOutOfRangeException(nameof(attackSkillId), attackSkillId, "Unknown original attack skill.");
            return new LegacyCareerChessCombatStats(GetHero(heroId, releasedBalance), attack, heroLevel,
                heroExperience ?? ExperienceThresholds[heroLevel - 1], solo, teamfight, roleLevel, effectId, releasedEffects)
                { EntryGold = entryGold, entryMaximumHealth = maximumHealth };
        }

        public static (float Hp, float Attack, int MoveRange) BaseStats(int heroId, int level, uint effectId = 0,
            float gold = 0, bool releasedBalance = true, bool releasedEffects = true)
        {
            ValidateLevel(level);
            HeroData hero = GetHero(heroId, releasedBalance);
            var technique = LegacyCareerChessTechnique.Find(effectId, releasedEffects);
            float Value(int index) => Ability(hero, technique, index, level, releasedEffects) + GoldBonus(hero, index, gold);
            return (Value(0), Mathf.Max(Value(1), Value(2)), hero.move);
        }

        internal float Ability(int index, int level) => Ability(hero, Technique, index, level, ReleasedEffects);

        internal static bool PassiveActive(LegacyCareerChessTechnique effect, int level) =>
            effect?.timing == LegacyCareerChessTechnique.Phase.Simulation &&
            (effect.condition == LegacyCareerChessTechnique.Check.None ||
             (effect.condition == LegacyCareerChessTechnique.Check.Level &&
              LegacyCareerChessTechnique.Compare(effect.conditionCompare, level, effect.conditionValue)));

        private static float Ability(HeroData hero, LegacyCareerChessTechnique effect, int index, int level, bool releasedEffects)
        {
            if (!PassiveActive(effect, level))
                return hero.Ability(index, level);
            float multiplier = 1f;
            float delta = 0f;
            foreach (var change in effect.changes)
            {
                if (change.championAbility != index)
                    continue;
                if (change.type == LegacyCareerChessTechnique.ChangeKind.PassiveAttribute)
                    delta += LegacyCareerChessTechnique.Amount(change.values);
                else if (change.type == LegacyCareerChessTechnique.ChangeKind.PassiveScale)
                    multiplier += LegacyCareerChessTechnique.Amount(change.values);
            }
            // MobaCorePlayerChampionNew.GetBaseAbility scales growth before adding level rewards.
            return (releasedEffects ? hero.Ability(index, level, multiplier) :
                hero.Ability(index, level) * multiplier) + delta;
        }
        internal bool IsMagic => hero.magic;

        private static void ValidateLevel(int level)
        {
            if (level < 1 || level > ExperienceThresholds.Length)
                throw new ArgumentOutOfRangeException(nameof(level), level, "Invalid original hero level.");
        }

        private static HeroData GetHero(int heroId, bool releasedBalance)
        {
            var catalog = Original.Value;
            if (!releasedBalance && Array.Find(catalog.previous, entry => entry.id == heroId) is { } saved)
                return saved;
            return Array.Find(catalog.heroes, entry => entry.id == heroId)
                ?? throw new ArgumentOutOfRangeException(nameof(heroId), heroId, "Unknown original career hero.");
        }

        private static OriginalCatalog LoadCatalog()
        {
            const string path = "Configuration/LegacyCareerChessCombat";
            TextAsset asset = Resources.Load<TextAsset>(path);
            if (asset == null)
                throw new InvalidOperationException($"Missing original career chess combat configuration at {path}.");
            var catalog = JsonUtility.FromJson<OriginalCatalog>(asset.text);
            // Only fields changed since the first Unity 6 builds are stored twice. Existing
            // command journals need their original ranges and bonuses for deterministic replay.
            foreach (var saved in catalog.previous)
            {
                var current = Array.Find(catalog.heroes, entry => entry.id == saved.id);
                saved.magic = current.magic;
                saved.stats = current.stats;
                if (saved.move == 0) saved.move = current.move;
                if (saved.range == 0) saved.range = current.range;
                if (saved.levels == null || saved.levels.Length == 0) saved.levels = current.levels;
                if (saved.gold == null || saved.gold.Length == 0) saved.gold = current.gold;
                if (saved.ally.Hero == 0) saved.ally = current.ally;
                saved.enemy = current.enemy;
            }
            return catalog;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        [Serializable]
        private sealed class OriginalCatalog
        {
            public HeroData[] heroes = Array.Empty<HeroData>();
            public HeroData[] previous = Array.Empty<HeroData>();
            public AttackData[] attacks = Array.Empty<AttackData>();
        }

        [Serializable]
        internal sealed class AttackData
        {
            public uint id = 0;
            public int tag = 0;
            public int kind = 0;
            public int target = 0;
            public float range = 0;
            public float success = 0;
        }

        [Serializable]
        private sealed class HeroData
        {
            public int id = 0;
            public bool magic = false;
            public int move = 0;
            public float range = 0;
            public Growth[] stats = Array.Empty<Growth>();
            public LevelBonus[] levels = Array.Empty<LevelBonus>();
            public GoldStep[] gold = Array.Empty<GoldStep>();
            public Link ally, enemy;

            internal float Ability(int index, int level, float multiplier = 1f)
            {
                Growth growth = stats[index];
                float value = (growth.initial + (level - 1) * growth.increase) * multiplier;
                foreach (LevelBonus bonus in levels)
                    if (bonus.level <= level && bonus.ability == index)
                        value += bonus.value;
                return value;
            }
        }

        [Serializable]
        private sealed class Growth
        {
            public float initial = 0;
            public float increase = 0;
        }

        [Serializable]
        private sealed class LevelBonus
        {
            public int level = 0;
            public int ability = 0;
            public float value = 0;
        }
    }
}
