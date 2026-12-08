using System;
using ESportsClub.Configuration;
using ESportsClub.Simulation;
using UnityEditor;
using UnityEngine;
using XLua;

namespace ESportsClub.Editor
{
    public static class LegacyMobaHeroStatsValidation
    {
        [MenuItem("Tools/ESports Club/Validate Original MOBA Hero Stats")]
        public static void Run()
        {
            var catalog = LegacyMobaHeroCatalog.LoadOriginal();
            var source = Resources.Load<TextAsset>("Configuration/LegacyOpening/CfgMOBASimChampions.lua");
            using var lua = new LuaEnv();
            using var sourceRows = LuaConfigLoader.LoadTable(lua, source, "CfgChampions");
            int count = 0;
            sourceRows.ForEach<int, LuaTable>((id, row) =>
            {
                using (row)
                {
                    var profile = catalog.Get(id);
                    Equal(profile.InitialHealth, row.Get<int>("initHP"), "base health");
                    Equal(profile.HealthPerLevel, row.Get<int>("addHPLevel"), "health growth");
                    Equal(profile.InitialAttack, row.Get<int>("initATK"), "base attack");
                    Equal(profile.AttackPerLevel, row.Get<int>("addATKLevel"), "attack growth");
                    Equal(profile.DefenseAbility, row.Get<int>("defenseAbility"), "defense");
                    Equal(profile.OffenseAbility, row.Get<int>("offenseAbility"), "offense");
                    count++;
                }
            });
            Equal(catalog.Count, count, "Lua hero count");
            Equal(count, 30, "opening hero count");

            var hero = catalog.Get(1);
            var stats = new LegacyMobaHeroStats(hero);
            Equal(stats.MaximumHealth, 450, "starting HP");
            Equal(stats.Attack, 55, "starting attack");
            float health = stats.AddExperience(LegacyMobaHeroStats.ExperienceThreshold(2), 225);
            Equal(stats.Level, 1, "exact experience threshold");
            health = stats.AddExperience(0.5f, health);
            Equal(stats.Level, 2, "level above experience threshold");
            Equal(health, 225 * (530f / 450), "level up preserves health fraction");
            stats.AddGold(30000);
            Equal(stats.Gold, 30000, "uncapped balance");
            Equal(stats.GoldHealth, 1800, "capped health from gold");
            Equal(stats.GoldAttack, 320, "capped attack from gold");
            Equal(stats.MaximumHealth, 530, "current maximum sampled at reset or level up");
            Equal(stats.ResetHealth(), 2330, "recomputed maximum health");
            Equal(stats.Attack, 378, "attack updates immediately");

            stats.AddMonsterBuff(LegacyMobaMonsterType.BaronNashor,
                LegacyMobaBalance.GetMonster(LegacyMobaMonsterType.BaronNashor).Buff);
            Equal(stats.ResetHealth(), 2330 + 2330 * 0.15f, "monster HP buff");
            Equal(stats.Attack, 378 + 378 * 0.15f, "monster attack buff");
            for (int tick = 0; tick < 239; tick++)
                stats.Tick(3);
            Equal(stats.Attack, 378 + 378 * 0.15f, "buff retained on penultimate tick");
            stats.Tick(3);
            Equal(stats.Attack, 378, "buff removed on final tick");
            Equal(stats.Gold, 31440, "passive income each tick");
            Equal(hero.EconomicDamageBonus(4999), -0.2f, "strict gold threshold");
            Equal(hero.EconomicDamageBonus(5000), -0.1f, "higher gold tier");
            Equal(hero.StrongPeriodDamageBonus(14), 0, "before strong period");
            Equal(hero.StrongPeriodDamageBonus(15), 0.3f, "starts strong period");
            Equal(hero.StrongPeriodDamageBonus(25), 0, "ends strong period");
            Equal(hero.DamageBonusAtLevel(5), 0, "before key level");
            Equal(hero.DamageBonusAtLevel(6), 0.1f, "reached key level");
            Equal(hero.PartnerDamageBonus(25), 0.1f, "partner pairing");
            Debug.Log($"Original MOBA hero stats validated for {count} heroes.");
        }

        private static void Equal(float actual, float expected, string label)
        {
            if (Math.Abs(actual - expected) > 0.0001f)
                throw new InvalidOperationException($"{label}: expected {expected}, got {actual}.");
        }
    }
}
