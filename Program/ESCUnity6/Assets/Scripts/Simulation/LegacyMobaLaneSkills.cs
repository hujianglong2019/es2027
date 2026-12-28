using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ESportsClub.Configuration;
using UnityEngine;
using Random = System.Random;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;

namespace ESportsClub.Simulation
{
    internal sealed class LegacyMobaLaneSkills
    {
        private const string ResourcePath = "Configuration/LegacyOpening/CfgMOBASimChampions.lua";
        private const string NoSkill = "NONE";
        private readonly Random random;
        private readonly Dictionary<int, Skill> definitions = new();
        private readonly Dictionary<(string Attack, string Target), float> counters;
        private readonly Dictionary<LegacyMobaHeroActor, SkillEffect[]> active = new();

        internal enum Effect
        {
            AttckCD, EveryAttckChance, AttckTimesCD, LostCreepMoneyChance, LostCreepExpChance,
            LostCreepExpMoneyChance, RangeAlliesTimesAddAttck, RangeEnemyTimesReduceAttck
        }

        internal readonly struct Definition
        {
            public readonly Effect Kind;
            public readonly float First;
            public readonly int Second, Third, Fourth;

            public Definition(string value)
            {
                var parts = value.Split('_');
                Kind = Enum.Parse<Effect>(parts[0]);
                First = float.Parse(parts[1], CultureInfo.InvariantCulture);
                Second = int.Parse(parts[2], CultureInfo.InvariantCulture);
                Third = parts.Length > 3 ? int.Parse(parts[3], CultureInfo.InvariantCulture) : 0;
                Fourth = parts.Length > 4 ? int.Parse(parts[4], CultureInfo.InvariantCulture) : 0;
            }
        }

        internal sealed class Skill
        {
            public readonly string Type;
            public readonly Definition[][] Mastery = new Definition[5][];
            internal Skill(LuaTable row)
            {
                Type = row.Get<string>("skillType");
                for (int index = 0; index < Mastery.Length; index++)
                    Mastery[index] = Array.ConvertAll(Strings(row, "effect" + (index + 1), ResourcePath),
                        value => new Definition(value));
            }
        }

        private sealed class SkillEffect
        {
            public readonly Definition Definition;
            public readonly Dictionary<LegacyMobaHeroActor, int> AuraCounts;
            public int Cooldown, Charges;

            public SkillEffect(Definition definition)
            {
                Definition = definition;
                switch (definition.Kind)
                {
                    case Effect.AttckCD:
                        Cooldown = definition.Second;
                        break;
                    case Effect.AttckTimesCD:
                        Charges = definition.Second;
                        Cooldown = definition.Third;
                        break;
                    case Effect.RangeAlliesTimesAddAttck:
                    case Effect.RangeEnemyTimesReduceAttck:
                        AuraCounts = new Dictionary<LegacyMobaHeroActor, int>();
                        break;
                }
            }

            // Cooldowns use one decrement per hero decision, including dead ticks.
            public void Tick()
            {
                if (Definition.Kind is Effect.AttckCD or Effect.AttckTimesCD)
                    Cooldown--;
            }
        }

        public static LegacyMobaLaneSkills LoadOriginal(Random random)
        {
            var source = Resources.Load<TextAsset>(ResourcePath)
                ?? throw new FileNotFoundException("The original MOBA skill table is missing.", ResourcePath);
            using var lua = new LuaEnv();
            using var scope = LuaConfigLoader.LoadScope(lua, source);
            return new LegacyMobaLaneSkills(random, scope);
        }

        private LegacyMobaLaneSkills(Random random, LuaTable scope)
        {
            this.random = random;
            using var rows = Table(scope, "CfgMobaSkill", ResourcePath);
            rows.ForEach<int, LuaTable>((id, row) =>
            {
                using (row)
                {
                    definitions.Add(id, new Skill(row));
                }
            });

            counters = ReadCounters(scope);
        }

        internal static Dictionary<(string Attack, string Target), float> ReadCounters(LuaTable scope)
        {
            var counters = new Dictionary<(string, string), float>();
            using var oppositions = Table(scope, "CfgMobaSkillRestrain", ResourcePath);
            oppositions.ForEach<string, LuaTable>((attacker, targets) =>
            {
                using (targets)
                    targets.ForEach<string, LuaTable>((target, row) =>
                    {
                        using (row)
                        {
                            var effects = Strings(row, "effect", ResourcePath);
                            if (effects.Length == 0)
                                return;

                            const string heroAttribute = "HeroAttributeAdd_";
                            float modifier = 0;
                            foreach (var effect in effects)
                                if (effect.StartsWith(heroAttribute, StringComparison.Ordinal))
                                    modifier += float.Parse(effect.Substring(heroAttribute.Length), CultureInfo.InvariantCulture);
                            counters.Add((attacker, target), modifier);
                        }
                    });
            });
            return counters;
        }

        public void Tick(LegacyMobaHeroActor hero)
        {
            foreach (var effect in Effects(hero))
                effect.Tick();
        }

        public bool IsRestrained(LegacyMobaBattlefieldPlayer target, LegacyMobaBattlefieldPlayer attacker) =>
            target.Starter.HeroSkillLevel < attacker.Starter.HeroSkillLevel || TryCounter(target, attacker, out _);

        public float ConsumeHeroModifier(LegacyMobaHeroActor attacker, LegacyMobaBattlefieldPlayer target) =>
            attacker.Starter.HeroSkillLevel <= target.Starter.HeroSkillLevel && TryCounter(attacker, target, out float modifier)
                ? modifier : 0;

        public float ConsumeBonusHits(LegacyMobaHeroActor attacker, LegacyMobaBattlefieldPlayer target,
            LegacyMobaBattlefield world)
        {
            int mastery = attacker.Starter.HeroSkillLevel;
            int targetMastery = target.Starter.HeroSkillLevel;
            if (mastery < targetMastery)
                return 0;

            float hits = 0;
            foreach (var effect in Effects(attacker))
                hits += BonusHits(effect);

            // The original scans the attacker's side for both aura categories.
            foreach (var player in world.GetPlayers(attacker.Side))
                if (player is LegacyMobaHeroActor ally)
                    foreach (var effect in Effects(ally))
                        if (effect.Definition.Kind == Effect.RangeAlliesTimesAddAttck)
                            hits += AuraHits(ally, attacker, effect, world);

            return mastery == targetMastery && TryCounter(attacker, target, out _) ? 0 : hits;
        }

        public float LostCreeps(LegacyMobaHeroActor hero, IReadOnlyList<LegacyMobaBattlefieldPlayer> enemies, bool forGold)
        {
            Effect match = forGold ? Effect.LostCreepMoneyChance : Effect.LostCreepExpChance;
            int total = 0;
            foreach (var enemy in enemies)
            {
                if (enemy is not LegacyMobaHeroActor rival || hero.Starter.HeroSkillLevel > rival.Starter.HeroSkillLevel ||
                    !TryCounter(hero, rival, out _))
                    continue;

                foreach (var effect in Effects(rival))
                {
                    var data = effect.Definition;
                    if ((data.Kind == Effect.LostCreepExpMoneyChance || data.Kind == match) &&
                        (float)random.NextDouble() <= data.First)
                    {
                        total += data.Second == data.Third ? data.Second :
                            data.Second + random.Next() % (data.Third - data.Second);
                    }
                }
            }
            return total;
        }

        private float BonusHits(SkillEffect effect)
        {
            var data = effect.Definition;
            switch (data.Kind)
            {
                case Effect.AttckCD:
                    if (effect.Cooldown > 0)
                        return 0;
                    effect.Cooldown = data.Second;
                    return data.First;
                case Effect.EveryAttckChance:
                    return (float)random.NextDouble() <= data.First ? data.Second : 0;
                case Effect.AttckTimesCD:
                    if (effect.Cooldown > 0)
                        return 0;
                    if (effect.Charges > 0)
                    {
                        effect.Charges--;
                        return data.First;
                    }
                    effect.Cooldown = data.Third;
                    effect.Charges = data.Second;
                    break;
            }
            return 0;
        }

        private static int AuraHits(LegacyMobaHeroActor owner, LegacyMobaHeroActor attacker, SkillEffect effect,
            LegacyMobaBattlefield world)
        {
            var data = effect.Definition;
            var targets = world.PlayersWithin(owner.Side, owner.Position, (int)data.First);
            targets.Remove(owner);
            if (!targets.Contains(attacker))
                return 0;

            LegacyMobaOrdering.Sort(targets, (first, second) => first.GetAttack().CompareTo(second.GetAttack()));
            int index = targets.IndexOf(attacker);
            // The original sorts ascending, then removes the highest attack entries.
            if (index >= data.Second)
                return 0;

            if (!effect.AuraCounts.TryGetValue(attacker, out int remaining))
                remaining = data.Third;
            effect.AuraCounts[attacker] = remaining > 0 ? remaining - 1 : data.Third;
            return remaining > 0 ? 0 : data.Fourth;
        }

        private bool TryCounter(LegacyMobaBattlefieldPlayer target, LegacyMobaBattlefieldPlayer attacker, out float modifier)
        {
            string targetSkill = target.Starter.HeroSkillLevel == attacker.Starter.HeroSkillLevel
                ? SkillType(target.Starter.ActiveSkillEffectId) : NoSkill;
            string attackingSkill = SkillType(attacker.Starter.ActiveSkillEffectId);
            return counters.TryGetValue((attackingSkill, targetSkill), out modifier);
        }

        private string SkillType(int id) => definitions.TryGetValue(id, out var skill) ? skill.Type : NoSkill;

        private SkillEffect[] Effects(LegacyMobaHeroActor hero)
        {
            if (active.TryGetValue(hero, out var result))
                return result;
            result = definitions.TryGetValue(hero.Starter.ActiveSkillEffectId, out var skill)
                ? Array.ConvertAll(skill.Mastery[Math.Clamp(hero.Starter.HeroSkillLevel, 1, 5) - 1], data => new SkillEffect(data))
                : Array.Empty<SkillEffect>();
            active.Add(hero, result);
            return result;
        }
    }
}
