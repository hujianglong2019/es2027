using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Simulation
{
    internal static class LegacyCareerRelationTalents
    {
        [Serializable]
        internal sealed class Definition
        {
            public int id, cost, target, count;
            public string name, icon;
            public int[] characters;
            public float range, area;
            public Term[] chance;
            public Effect[] effects, onDeath;
        }

        [Serializable]
        internal sealed class Effect
        {
            public int kind, damageType, ability;
            public bool timed;
            public Term[] value, duration;
        }

        [Serializable]
        internal struct Term
        {
            public int kind, argument;
            public float number;
            public bool opposite;
        }

        [Serializable]
        private sealed class Catalog
        {
            public Definition[] talents;
        }

        private static readonly Lazy<Dictionary<uint, Definition>> Definitions = new(() =>
            JsonUtility.FromJson<Catalog>(Resources.Load<TextAsset>("PlayerCareer/FreeTime/relation-talents").text)
                .talents.ToDictionary(talent => (uint)talent.id));

        internal static bool TryGet(uint id, out Definition talent) => Definitions.Value.TryGetValue(id, out talent);
    }
}
