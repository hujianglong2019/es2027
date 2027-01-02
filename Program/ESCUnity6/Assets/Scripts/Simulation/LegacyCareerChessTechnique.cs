using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Simulation
{
    [Serializable]
    internal sealed class LegacyCareerChessTechnique
    {
        internal enum Phase { Simulation, Round, AfterAttack, BeforeAttack }
        internal enum Check { None = 0, Level = 1, OwnHealthPercent = 12, NearbyPlayers = 13, TargetAction = 15,
            TargetDefeated = 17, TargetSkillKind = 18, Range = 19, TargetHealthPercent = 20 }
        internal enum Target { Any, Enemy, Ally, Self }
        internal enum ChangeKind { PassiveAttribute = 10, FlatAttribute = 12, TargetAction = 14, ResetAction = 21,
            PassiveScale = 30, SelfScale = 31, TargetScale = 32, BurstState = 56, TransferPlayerAbility = 57 }

        private static readonly Lazy<Dictionary<uint, LegacyCareerChessTechnique>> Catalog = new(() =>
            JsonUtility.FromJson<Source>(Resources.Load<TextAsset>("PlayerCareer/Research/catalog").text).effects
                .ToDictionary(effect => effect.id));

        public uint id;
        public Phase timing;
        public Check condition;
        public Target target, playerType;
        public int conditionCompare, targetSkillType;
        public float conditionValue, playerCountRange;
        public Value[] success;
        public Change[] changes;

        // Already seeded battles must replay the old recipient and additive penetration.
        // Keep those three records separate from the catalog used by new battles.
        private static readonly Lazy<Dictionary<uint, LegacyCareerChessTechnique>> Previous = new(() =>
        {
            var saved = JsonUtility.FromJson<Source>(Resources.Load<TextAsset>("PlayerCareer/Research/catalog").text)
                .effects.Where(effect => effect.id is 40401014 or 40409015 or 40409505)
                .ToDictionary(effect => effect.id);
            foreach (var effect in saved.Values)
                foreach (var change in effect.changes)
                    change.type = effect.id == 40401014 ? ChangeKind.TargetScale : ChangeKind.PassiveAttribute;
            return saved;
        });

        internal static LegacyCareerChessTechnique Find(uint effect, bool releasedEffects = true)
        {
            if (effect == 0) return null;
            if (!releasedEffects && effect is 40401014 or 40409015 or 40409505)
                return Previous.Value[effect];
            return Catalog.Value[effect];
        }

        internal static bool Compare(int operation, float value, float required) => operation switch
        {
            0 => value == required, 1 => value != required, 2 => value > required,
            3 => value < required, 4 => value >= required, 5 => value <= required,
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };

        internal static float Amount(Value[] expression)
        {
            if (expression.Length == 0)
                return 0;
            var value = expression.Single();
            float amount = value.type switch
            {
                0 => value.value,
                1 => value.percent / 100f,
                _ => throw new NotSupportedException($"Unknown technique formula {value.type}.")
            };
            return value.opposite == 0 ? amount : -amount;
        }

        [Serializable]
        internal sealed class Value
        {
            public int type, opposite;
            public float value, percent;
        }

        [Serializable]
        internal sealed class Change
        {
            public ChangeKind type;
            public int championAbility, championAbilityTemp, selfChampionAbilityPercentTemp, targetChampionAbilityPercentTemp;
            public int entry, duration, transferAbility;
            public Value[] values;
        }

        [Serializable]
        private sealed class Source
        {
            public LegacyCareerChessTechnique[] effects;
        }
    }
}
