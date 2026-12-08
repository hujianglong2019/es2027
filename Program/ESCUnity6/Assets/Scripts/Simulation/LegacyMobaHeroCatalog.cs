using System;
using System.Collections.Generic;
using System.IO;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;

namespace ESportsClub.Simulation
{
    public sealed class LegacyMobaHeroCatalog
    {
        private const string ResourcePath = "Configuration/LegacyOpening/CfgMOBASimChampions.lua";
        private readonly Dictionary<int, LegacyMobaHeroProfile> heroes = new();

        public int Count => heroes.Count;

        public static LegacyMobaHeroCatalog LoadOriginal()
        {
            var source = Resources.Load<TextAsset>(ResourcePath)
                ?? throw new FileNotFoundException($"Missing original MOBA hero settings '{ResourcePath}'.");
            using var lua = new LuaEnv();
            using var scope = LuaConfigLoader.LoadScope(lua, source);
            return new LegacyMobaHeroCatalog(scope);
        }

        public LegacyMobaHeroProfile Get(int heroId) => heroes.TryGetValue(heroId, out var hero) ? hero
            : throw new ArgumentOutOfRangeException(nameof(heroId), heroId, "Unknown original MOBA hero.");

        private LegacyMobaHeroCatalog(LuaTable scope)
        {
            using var buffRows = Table(scope, "CfgChampionBuffs", ResourcePath);
            var effects = new Dictionary<int, (float Health, float Attack)>();
            buffRows.ForEach<int, LuaTable>((id, row) =>
            {
                using (row)
                {
                    string context = $"CfgChampionBuffs[{id}]";
                    effects.Add(id, ((float)Number(row, "hpBuff", context), (float)Number(row, "atkBuff", context)));
                }
            });

            const string periodTable = "CfgStrongPeriodData";
            using var periodRows = Table(scope, periodTable, ResourcePath);
            var periods = new Dictionary<string, (int StartMinute, int EndMinute, float Attack)>(StringComparer.Ordinal);
            periodRows.ForEach<string, LuaTable>((id, row) =>
            {
                using (row)
                {
                    string context = $"{periodTable}[{id}]";
                    periods.Add(id, (Integer(row, "startT", context), Integer(row, "endT", context),
                        ReadEffect(effects, Integer(row, "buffID", context), context).Attack));
                }
            });

            const string equipmentTable = "CfgEquipmentResData";
            using var equipmentRows = Table(scope, equipmentTable, ResourcePath);
            var goldBands = new Dictionary<string, (int MinGold, float Attack)[]>(StringComparer.Ordinal);
            equipmentRows.ForEach<string, LuaTable>((name, rows) =>
            {
                using (rows)
                {
                    var bands = new List<(int MinGold, float Attack)>();
                    rows.ForEach<int, LuaTable>((id, row) =>
                    {
                        using (row)
                        {
                            string context = $"{equipmentTable}[{name}][{id}]";
                            bands.Add((Integer(row, "goldHave", context),
                                ReadEffect(effects, Integer(row, "buffID", context), context).Attack));
                        }
                    });
                    bands.Sort((a, b) => a.MinGold.CompareTo(b.MinGold));
                    goldBands.Add(name, bands.ToArray());
                }
            });

            using var heroRows = Table(scope, "CfgChampions", ResourcePath);
            heroRows.ForEach<int, LuaTable>((id, row) =>
            {
                using (row)
                {
                    string context = $"CfgChampions[{id}]";
                    if (id <= 0 || Integer(row, "id", context) != id)
                        throw new InvalidDataException($"{context} has an invalid champion ID.");
                    int[] levels = Integers(row, "keyLevels", context);
                    int[] levelBuffs = Integers(row, "keyLevelsBufferID", context);
                    if (levels.Length != levelBuffs.Length)
                        throw new InvalidDataException($"{context} has mismatched hero level and buff counts.");
                    var levelEffects = new (int Level, float Health, float Attack)[levels.Length];
                    for (int i = 0; i < levels.Length; i++)
                    {
                        var effect = ReadEffect(effects, levelBuffs[i], context);
                        levelEffects[i] = (levels[i], effect.Health, effect.Attack);
                    }

                    string[] terms = Strings(row, "strongTerm", context);
                    var strongPeriods = new (int StartMinute, int EndMinute, float Attack)[terms.Length];
                    for (int i = 0; i < terms.Length; i++)
                        if (!periods.TryGetValue(terms[i], out strongPeriods[i]))
                            throw new InvalidDataException($"{context} has unknown strong period '{terms[i]}'.");

                    string goldNeed = row.Get<string>("goldNeed");
                    if (goldNeed == null || !goldBands.TryGetValue(goldNeed, out var equipment))
                        throw new InvalidDataException($"{context} has unknown gold requirement '{goldNeed}'.");

                    heroes.Add(id, new LegacyMobaHeroProfile(id, Integer(row, "initHP", context),
                        Integer(row, "addHPLevel", context), Integer(row, "initATK", context),
                        Integer(row, "addATKLevel", context), Integer(row, "defenseAbility", context),
                        Integer(row, "offenseAbility", context), levelEffects, equipment, strongPeriods,
                        ReadRelations(row, "partnerChampions", "partnerChampionsBufferID", effects, context),
                        ReadRelations(row, "restraintChampions", "restraintChampionsBufferID", effects, context)));
                }
            });
            if (heroes.Count == 0)
                throw new InvalidDataException("CfgChampions has no hero combat settings.");
        }

        private static (float Health, float Attack) ReadEffect(Dictionary<int, (float Health, float Attack)> effects,
            int id, string context) => effects.TryGetValue(id, out var effect) ? effect
            : throw new InvalidDataException($"{context} references missing hero buff {id}.");

        private static Dictionary<int, float> ReadRelations(LuaTable row, string heroKey, string effectKey,
            Dictionary<int, (float Health, float Attack)> effects, string context)
        {
            int[] ids = Integers(row, heroKey, context);
            int[] buffs = Integers(row, effectKey, context);
            if (ids.Length != buffs.Length)
                throw new InvalidDataException($"{context} has mismatched hero and effect counts for '{heroKey}'.");

            var result = new Dictionary<int, float>();
            for (int i = 0; i < ids.Length; i++)
                result.TryAdd(ids[i], ReadEffect(effects, buffs[i], context).Attack);
            return result;
        }
    }
}
