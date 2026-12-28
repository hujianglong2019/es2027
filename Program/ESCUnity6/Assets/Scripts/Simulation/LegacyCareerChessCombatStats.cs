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
        public int HeroId => hero.id;
        public int HeroLevel { get; }
        public float HeroExperience { get; }
        public float EntryGold { get; private set; }

        internal readonly struct Link
        {
            internal readonly int Hero, Ability;
            internal readonly float Value;

            internal Link(int hero, int ability, float value) => (Hero, Ability, Value) = (hero, ability, value);
        }

        // Career/Champion/ChampionData, not the manager's Lua champions. All relation
        // effects are flat type 10. Penetration terms are stored as fractions.
        internal readonly Link Ally, Enemy;
        internal IReadOnlyList<GoldStep> GoldSteps => Economy[HeroId - 1];
        internal IEnumerable<(int Level, int Ability, float Value)> LevelBonuses
        {
            get
            {
                foreach (var bonus in hero.levels)
                    yield return (bonus.level, bonus.ability, bonus.value);
            }
        }

        internal static Link AllyLink(int heroId) => HeroLinks(heroId).Item1;

        private static (Link, Link) HeroLinks(int id) => id switch
        {
            1 => (new Link(25, 2, 33f), new Link(10, 2, -16f)),
            2 => (new Link(16, 2, 33f), new Link(13, 3, -25f)),
            3 => (new Link(1, 1, 16f), new Link(19, 3, -15f)),
            4 => (new Link(26, 1, 16f), new Link(15, 1, -10f)),
            5 => (new Link(30, 1, 33f), new Link(3, 3, -25f)),
            6 => (new Link(2, 0, 400f), default),
            7 => (new Link(12, 1, 25f), new Link(29, 3, -37f)),
            8 => (new Link(27, 1, 33f), default),
            9 => (new Link(5, 0, 200f), default),
            10 => (new Link(24, 0, 200f), default),
            11 => (new Link(4, 2, 26f), new Link(21, 2, -16f)),
            12 => (new Link(8, 2, 16f), default),
            13 => (new Link(7, 4, 40f), new Link(11, 3, -25f)),
            14 => (new Link(29, 3, 40f), default),
            15 => (new Link(6, 2, 33f), default),
            16 => (new Link(5, 5, 0.08f), default),
            17 => (new Link(8, 2, 26f), new Link(27, 3, -40f)),
            18 => (new Link(8, 2, 16f), default),
            19 => (new Link(26, 1, 26f), new Link(2, 0, -320f)),
            20 => (new Link(10, 1, 33f), new Link(9, 0, -260f)),
            21 => (new Link(24, 2, 16f), new Link(23, 3, -25f)),
            22 => (new Link(13, 1, 16f), new Link(20, 4, -25f)),
            23 => (new Link(9, 0, 200f), new Link(3, 1, -16f)),
            24 => (new Link(28, 5, 0.05f), new Link(23, 0, -300f)),
            25 => (new Link(21, 5, 0.05f), default),
            26 => (new Link(13, 6, 0.05f), default),
            27 => (new Link(24, 0, 200f), new Link(5, 3, -25f)),
            28 => (new Link(4, 1, 16f), new Link(9, 3, -25f)),
            29 => (new Link(20, 0, 200f), new Link(7, 1, -16f)),
            30 => (new Link(1, 1, 16f), new Link(8, 2, -16f)),
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };

        // ChampionData._keyECO. Type 10 adds the evaluated term, even for percentage
        // literals. Hero 1's last term is a raw 13, capped only by GetChampionAbility.
        internal readonly struct GoldStep
        {
            internal readonly int Gold, Ability;
            internal readonly float Value;

            internal GoldStep(int gold, int ability, float value) => (Gold, Ability, Value) = (gold, ability, value);
        }

        private static readonly GoldStep[][] Economy =
        {
            new GoldStep[] { new(1000, 2, 12f), new(2000, 0, 300f), new(4000, 2, 46f), new(8000, 6, 13f) }, // 1
            new GoldStep[] { new(2000, 2, 22f), new(4000, 0, 537f), new(8000, 2, 67f), new(12000, 6, 0.24f), new(15000, 6, 0.21f) }, // 2
            new GoldStep[] { new(1000, 1, 12f), new(2000, 0, 300f), new(4000, 1, 46f), new(8000, 5, 0.13f) }, // 3
            new GoldStep[] { new(500, 1, 12f), new(1000, 1, 9f), new(2000, 0, 288f), new(4000, 0, 48f) }, // 4
            new GoldStep[] { new(2000, 0, 268f), new(4000, 1, 44f), new(8000, 0, 806f), new(12000, 5, 0.24f), new(15000, 5, 0.21f) }, // 5
            new GoldStep[] { new(2000, 0, 268f), new(4000, 1, 44f), new(8000, 0, 806f), new(12000, 5, 0.24f), new(15000, 5, 0.21f) }, // 6
            new GoldStep[] { new(1000, 1, 12f), new(2000, 0, 300f), new(4000, 1, 46f), new(8000, 0, 495f) }, // 7
            new GoldStep[] { new(2000, 5, 0.07f), new(4000, 1, 44f), new(8000, 0, 806f), new(12000, 1, 78f), new(15000, 5, 0.21f) }, // 8
            new GoldStep[] { new(500, 0, 144f), new(1000, 4, 14f), new(2000, 0, 288f), new(4000, 0, 48f) }, // 9
            new GoldStep[] { new(500, 0, 144f), new(1000, 3, 14f), new(2000, 0, 288f), new(4000, 3, 6f) }, // 10
            new GoldStep[] { new(1000, 2, 12f), new(2000, 2, 25f), new(4000, 1, 46f), new(8000, 5, 0.13f) }, // 11
            new GoldStep[] { new(500, 2, 12f), new(1000, 2, 9f), new(2000, 2, 24f), new(4000, 6, 0.01f) }, // 12
            new GoldStep[] { new(1000, 0, 150f), new(2000, 3, 37f), new(4000, 3, 69f), new(8000, 0, 495f) }, // 13
            new GoldStep[] { new(1000, 2, 12f), new(2000, 0, 300f), new(4000, 4, 69f), new(8000, 0, 495f) }, // 14
            new GoldStep[] { new(2000, 6, 0.07f), new(4000, 2, 44f), new(8000, 6, 0.21f), new(12000, 2, 78f), new(15000, 6, 0.21f) }, // 15
            new GoldStep[] { new(1000, 2, 12f), new(2000, 1, 25f), new(4000, 1, 46f), new(8000, 5, 0.13f) }, // 16
            new GoldStep[] { new(1000, 0, 150f), new(2000, 3, 37f), new(4000, 0, 555f), new(8000, 3, 61f) }, // 17
            new GoldStep[] { new(500, 2, 12f), new(1000, 0, 114f), new(2000, 0, 288f), new(4000, 0, 48f) }, // 18
            new GoldStep[] { new(1000, 5, 0.03f), new(2000, 1, 25f), new(4000, 5, 0.14f), new(8000, 1, 41f) }, // 19
            new GoldStep[] { new(2000, 1, 22f), new(4000, 1, 44f), new(8000, 5, 0.21f), new(12000, 1, 78f), new(15000, 5, 0.21f) }, // 20
            new GoldStep[] { new(1000, 2, 12f), new(2000, 3, 37f), new(4000, 0, 555f), new(8000, 0, 495f) }, // 21
            new GoldStep[] { new(1000, 2, 12f), new(2000, 4, 37f), new(4000, 0, 555f), new(8000, 0, 495f) }, // 22
            new GoldStep[] { new(2000, 1, 0.07f), new(4000, 1, 44f), new(8000, 5, 0.21f), new(12000, 1, 78f), new(15000, 1, 67f) }, // 23
            new GoldStep[] { new(2000, 5, 0.07f), new(4000, 5, 0.14f), new(8000, 5, 0.21f), new(12000, 1, 78f), new(15000, 1, 67f) }, // 24
            new GoldStep[] { new(1000, 4, 18f), new(2000, 1, 25f), new(4000, 1, 46f), new(8000, 1, 41f) }, // 25
            new GoldStep[] { new(1000, 4, 18f), new(2000, 2, 25f), new(4000, 2, 46f), new(8000, 2, 41f) }, // 26
            new GoldStep[] { new(1000, 0, 150f), new(2000, 1, 25f), new(4000, 3, 69f), new(8000, 4, 61f) }, // 27
            new GoldStep[] { new(500, 3, 18f), new(1000, 4, 14f), new(2000, 0, 288f), new(4000, 1, 4f) }, // 28
            new GoldStep[] { new(2000, 1, 0.07f), new(4000, 1, 44f), new(8000, 4, 100f), new(12000, 1, 78f), new(15000, 1, 67f) }, // 29
            new GoldStep[] { new(1000, 4, 18f), new(2000, 1, 25f), new(4000, 1, 46f), new(8000, 1, 41f) }, // 30
        };

        // Gold only increases during a match. Reconstruct the crossed steps from the
        // balance so reopening the panel or joining a later encounter cannot stack them.
        private static float GoldBonus(int heroId, int ability, float gold)
        {
            float total = 0;
            foreach (var step in Economy[heroId - 1])
            {
                if (gold < step.Gold)
                    break;
                if (ability == step.Ability)
                    total += step.Value;
            }
            return total;
        }

        internal float EarnedBonus(int ability, float earned) => GoldBonus(HeroId, ability, EntryGold + earned);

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
            float solo, float teamfight, int? roleLevel, uint effectId)
        {
            this.hero = hero;
            (Ally, Enemy) = HeroLinks(hero.id);
            Attack = attack;
            Technique = LegacyCareerChessTechnique.Find(effectId);
            HeroLevel = level;
            HeroExperience = experience;
            Solo = solo;
            Teamfight = teamfight;
            RoleLevel = roleLevel;
        }

        public static LegacyCareerChessCombatStats LoadOriginal(int heroId, int heroLevel, uint attackSkillId,
            float solo, float teamfight, int? roleLevel = null, float? heroExperience = null, uint effectId = 0, float entryGold = 0,
            float? maximumHealth = null)
        {
            ValidateLevel(heroLevel);
            if ((maximumHealth.HasValue && (!Finite(maximumHealth.Value) || maximumHealth.Value <= 0))
                || !Finite(entryGold) || entryGold < 0 || !Finite(solo) || !Finite(teamfight) || solo < 0 || teamfight < 0 || roleLevel < 0
                || (heroExperience.HasValue && (!Finite(heroExperience.Value) || heroExperience.Value < 0)))
                throw new ArgumentException("Invalid original career combat attributes.");
            AttackData attack = Array.Find(Original.Value.attacks, entry => entry.id == attackSkillId);
            if (attack == null)
                throw new ArgumentOutOfRangeException(nameof(attackSkillId), attackSkillId, "Unknown original attack skill.");
            return new LegacyCareerChessCombatStats(GetHero(heroId), attack, heroLevel,
                heroExperience ?? ExperienceThresholds[heroLevel - 1], solo, teamfight, roleLevel, effectId) { EntryGold = entryGold, entryMaximumHealth = maximumHealth };
        }

        public static (float Hp, float Attack, int MoveRange) BaseStats(int heroId, int level, uint effectId = 0, float gold = 0)
        {
            ValidateLevel(level);
            HeroData hero = GetHero(heroId);
            var technique = LegacyCareerChessTechnique.Find(effectId);
            float Value(int index) => Ability(hero, technique, index, level) + GoldBonus(heroId, index, gold);
            return (Value(0), Mathf.Max(Value(1), Value(2)), hero.move);
        }

        internal float Ability(int index, int level) => Ability(hero, Technique, index, level);

        internal static bool PassiveActive(LegacyCareerChessTechnique effect, int level) =>
            effect?.timing == LegacyCareerChessTechnique.Phase.Simulation &&
            (effect.condition == LegacyCareerChessTechnique.Check.None ||
             (effect.condition == LegacyCareerChessTechnique.Check.Level &&
              LegacyCareerChessTechnique.Compare(effect.conditionCompare, level, effect.conditionValue)));

        private static float Ability(HeroData hero, LegacyCareerChessTechnique effect, int index, int level)
        {
            float original = hero.Ability(index, level);
            if (!PassiveActive(effect, level))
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
