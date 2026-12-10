using System;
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
        public int HeroId => hero.id;
        public int HeroLevel { get; }
        public float HeroExperience { get; }
        public uint AttackSkillId => Attack.id;
        public float Solo { get; }
        public float Teamfight { get; }
        public int? RoleLevel { get; }
        public float MaximumHealth => Ability(0, HeroLevel);
        public int MoveRange => hero.move;
        public float AttackRange => Attack.range == 0 ? hero.range : Attack.range;
        internal int AttackKind => (Attack.kind / 100) switch { 1 => 2, 2 => 3, 3 => 1, 4 => 4, _ => 5 };

        private LegacyCareerChessCombatStats(HeroData hero, AttackData attack, int level, float experience,
            float solo, float teamfight, int? roleLevel, uint effectId)
        {
            this.hero = hero;
            Attack = attack;
            Technique = LegacyCareerChessTechnique.Find(effectId);
            HeroLevel = level;
            HeroExperience = experience;
            Solo = solo;
            Teamfight = teamfight;
            RoleLevel = roleLevel;
        }

        public static LegacyCareerChessCombatStats LoadOriginal(int heroId, int heroLevel, uint attackSkillId,
            float solo, float teamfight, int? roleLevel = null, float? heroExperience = null, uint effectId = 0)
        {
            ValidateLevel(heroLevel);
            if (!Finite(solo) || !Finite(teamfight) || solo < 0 || teamfight < 0 || roleLevel < 0
                || (heroExperience.HasValue && (!Finite(heroExperience.Value) || heroExperience.Value < 0)))
                throw new ArgumentException("Invalid original career combat attributes.");
            AttackData attack = Array.Find(Original.Value.attacks, entry => entry.id == attackSkillId);
            if (attack == null)
                throw new ArgumentOutOfRangeException(nameof(attackSkillId), attackSkillId, "Unknown original attack skill.");
            return new LegacyCareerChessCombatStats(GetHero(heroId), attack, heroLevel,
                heroExperience ?? ExperienceThresholds[heroLevel - 1], solo, teamfight, roleLevel, effectId);
        }

        public static (float Hp, float Attack, int MoveRange) BaseStats(int heroId, int level, uint effectId = 0)
        {
            ValidateLevel(level);
            HeroData hero = GetHero(heroId);
            var technique = LegacyCareerChessTechnique.Find(effectId);
            return (Ability(hero, technique, 0, level), Mathf.Max(Ability(hero, technique, 1, level),
                Ability(hero, technique, 2, level)), hero.move);
        }

        internal float Ability(int index, int level) => Ability(hero, Technique, index, level);

        private static float Ability(HeroData hero, LegacyCareerChessTechnique effect, int index, int level)
        {
            float original = hero.Ability(index, level);
            if (effect?.timing != LegacyCareerChessTechnique.Phase.Simulation ||
                (effect.condition != LegacyCareerChessTechnique.Check.None &&
                 (effect.condition != LegacyCareerChessTechnique.Check.Level ||
                  !LegacyCareerChessTechnique.Compare(effect.conditionCompare, level, effect.conditionValue))))
                return original;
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
            return original * multiplier + delta;
        }
        internal bool IsMagic => hero.magic;

        private static void ValidateLevel(int level)
        {
            if (level < 1 || level > ExperienceThresholds.Length)
                throw new ArgumentOutOfRangeException(nameof(level), level, "Invalid original hero level.");
        }

        private static HeroData GetHero(int heroId) => Array.Find(Original.Value.heroes, entry => entry.id == heroId)
            ?? throw new ArgumentOutOfRangeException(nameof(heroId), heroId, "Unknown original career hero.");

        private static OriginalCatalog LoadCatalog()
        {
            const string path = "Configuration/LegacyCareerChessCombat";
            TextAsset asset = Resources.Load<TextAsset>(path);
            if (asset == null)
                throw new InvalidOperationException($"Missing original career chess combat configuration at {path}.");
            return JsonUtility.FromJson<OriginalCatalog>(asset.text);
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        [Serializable]
        private sealed class OriginalCatalog
        {
            public HeroData[] heroes = Array.Empty<HeroData>();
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

            internal float Ability(int index, int level)
            {
                Growth growth = stats[index];
                float value = growth.initial + (level - 1) * growth.increase;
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
