using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;
using Ability = ESportsClub.Simulation.LegacyMobaHeroActor.Ability;
using Role = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;
using static ESportsClub.Club.LegacyOpeningConfig;

namespace ESportsClub.Simulation
{
    public enum LegacyMobaBattleOptionKind { Fight, GiveUp, Escape, FightAndEscape, FullOutput, CounterAttack }

    public sealed class LegacyMobaBattleOption
    {
        public LegacyMobaBattleOptionKind Kind { get; }
        public string LabelKey { get; }
        internal float FirstValue { get; }
        internal int FirstRounds { get; }
        internal float SecondValue { get; }
        internal int SecondRounds { get; }

        internal LegacyMobaBattleOption(LegacyMobaBattleOptionKind kind, string labelKey, float firstValue = 0,
            int firstRounds = 0, float secondValue = 0, int secondRounds = 0)
        {
            Kind = kind;
            LabelKey = labelKey;
            FirstValue = firstValue;
            FirstRounds = firstRounds;
            SecondValue = secondValue;
            SecondRounds = secondRounds;
        }
    }

    public sealed class LegacyMobaOriginalBattleRules : ILegacyMobaQuickBattleRules
    {
        private const string ResourcePath = "Configuration/LegacyOpening/CfgMOBASimChampions.lua";
        private static readonly Role[] Carries = { Role.Mid, Role.Adc };
        private readonly Dictionary<int, Buff[]> championBuffs = new();
        private readonly Dictionary<int, Trait[]> championTraits = new();
        private readonly Dictionary<int, string> skillTypes = new();
        private readonly Dictionary<(string Source, string Target), Restraint> restraints = new();
        private readonly Dictionary<(int Period, LegacyMobaEventType Type, bool IsAttacking), IReadOnlyList<LegacyMobaBattleOption>> options = new();
        private readonly Dictionary<LegacyMobaFighter, List<(Buff Buff, int Rounds)>> activeOptions = new();
        private readonly Func<int> gameMinute;
        private readonly bool enableSkillEffects;

        internal enum BuffKind
        {
            AttractDamage, IgnoreAttractToPosition, OddEvenDamage, Protect, ProtectPosition, AddDamage, AddDamageByTick,
            AddDamageToPosition
        }

        internal readonly struct Buff
        {
            internal readonly BuffKind Kind;
            internal readonly float Value, AlternateValue;
            internal readonly Role[] Positions;

            internal Buff(BuffKind kind, float value, float alternateValue = 0, Role[] positions = null)
            {
                Kind = kind;
                Value = value;
                AlternateValue = alternateValue;
                Positions = positions ?? Array.Empty<Role>();
            }

            internal bool AppliesTo(Role target) => Positions.Length == 0 || Array.IndexOf(Positions, target) >= 0;
        }

        internal readonly struct Trait
        {
            internal readonly string Name;
            internal readonly int Rank;
            internal readonly ArraySegment<Buff> Buffs;

            internal Trait(string name, int rank, ArraySegment<Buff> buffs) =>
                (Name, Rank, Buffs) = (name, rank, buffs);
        }

        private readonly struct Restraint
        {
            internal readonly bool Applies;
            internal readonly float HeroPenalty;

            internal Restraint(bool applies, float heroPenalty) => (Applies, HeroPenalty) = (applies, heroPenalty);
        }

        private LegacyMobaOriginalBattleRules(LuaTable scope, Func<int> gameMinute, bool enableSkillEffects)
        {
            this.gameMinute = gameMinute ?? throw new ArgumentNullException(nameof(gameMinute));
            this.enableSkillEffects = enableSkillEffects;
            LoadCharacterBuffs(scope);
            LoadRestraints(scope);
            LoadOptions(scope);
        }

        public static LegacyMobaOriginalBattleRules LoadOriginal(Func<int> gameMinute, bool enableSkillEffects = true)
        {
            var source = Resources.Load<TextAsset>(ResourcePath)
                ?? throw new FileNotFoundException($"Missing original MOBA battle settings '{ResourcePath}'.");
            using var lua = new LuaEnv();
            using var scope = LuaConfigLoader.LoadScope(lua, source);
            return new LegacyMobaOriginalBattleRules(scope, gameMinute, enableSkillEffects);
        }

        public IReadOnlyList<LegacyMobaBattleOption> GetOptions(int periodIndex, LegacyMobaEventType type,
            bool isAttacking) => options.TryGetValue((periodIndex, type, isAttacking), out var available)
            ? available
            : Array.Empty<LegacyMobaBattleOption>();

        public void ResetOptions() => activeOptions.Clear();

        // Original ShowBegin clears the effects only for the newly participating fighters.
        public void ResetOptions(IReadOnlyList<LegacyMobaFighter> participants)
        {
            foreach (var fighter in participants)
                activeOptions.Remove(fighter);
        }

        public void ApplyOption(LegacyMobaBattleOption option, IReadOnlyList<LegacyMobaFighter> players)
        {
            if (option == null)
                throw new ArgumentNullException(nameof(option));
            if (players == null)
                throw new ArgumentNullException(nameof(players));

            foreach (var fighter in players)
            {
                switch (option.Kind)
                {
                    case LegacyMobaBattleOptionKind.FightAndEscape:
                        AddOptionBuff(fighter, new Buff(BuffKind.AddDamage, -option.FirstValue), -1);
                        break;
                    case LegacyMobaBattleOptionKind.FullOutput:
                        if (fighter.Role is Role.Mid or Role.Adc)
                            AddOptionBuff(fighter, new Buff(BuffKind.IgnoreAttractToPosition, option.FirstValue,
                                positions: Carries), option.FirstRounds);
                        AddOptionBuff(fighter, new Buff(BuffKind.Protect, -option.SecondValue), -1);
                        break;
                    case LegacyMobaBattleOptionKind.CounterAttack:
                        // The original uses top and mid despite the comment describing top and jungle.
                        if (fighter.Role is Role.Top or Role.Mid)
                            AddOptionBuff(fighter, new Buff(BuffKind.AttractDamage, option.FirstValue), option.FirstRounds);
                        AddOptionBuff(fighter, new Buff(BuffKind.AddDamage, -option.SecondValue), option.SecondRounds);
                        break;
                }
            }
        }

        public void AdvanceOptionRound(LegacyMobaFighter fighter)
        {
            if (!activeOptions.TryGetValue(fighter, out var buffs))
                return;
            for (int i = buffs.Count - 1; i >= 0; i--)
            {
                var (buff, rounds) = buffs[i];
                if (rounds == 1)
                    buffs.RemoveAt(i);
                else if (rounds > 1)
                    buffs[i] = (buff, rounds - 1);
            }
        }

        public float IgnoreAttractionChance(LegacyMobaFighter attacker, Role target)
        {
            float chance = 0;
            foreach (var buff in RoleBuffs(attacker))
                chance += IgnoreChance(buff, target);

            chance = Math.Min(chance, 0.75f);
            if (activeOptions.TryGetValue(attacker, out var buffs))
                foreach (var (buff, _) in buffs)
                    chance += IgnoreChance(buff, target);
            return chance;
        }

        public float AttractionChance(LegacyMobaFighter target)
        {
            float chance = 0;
            foreach (var buff in RoleBuffs(target))
                if (buff.Kind == BuffKind.AttractDamage)
                    chance += buff.Value;

            chance = Math.Min(chance, 0.75f);
            if (activeOptions.TryGetValue(target, out var buffs))
                foreach (var (buff, _) in buffs)
                    if (buff.Kind == BuffKind.AttractDamage)
                        chance += buff.Value;
            return chance;
        }

        public LegacyMobaAttackModifiers AttackModifiers(LegacyMobaFighter attacker, LegacyMobaFighter target,
            IReadOnlyList<LegacyMobaFighter> allies, IReadOnlyList<LegacyMobaFighter> enemies,
            LegacyMobaEventType? attackType)
        {
            var hero = RequireHero(attacker);
            Ability? ability = attackType switch
            {
                LegacyMobaEventType.Gank => Ability.Consciousness,
                LegacyMobaEventType.Kill => Ability.Solo,
                LegacyMobaEventType.Combat => Ability.Teamfight,
                _ => null
            };
            float playerAttributes = 0, teammate = 0;
            if (ability.HasValue)
            {
                float personal = hero.GetAbility(ability.Value);
                teammate = hero.GetTeammateBoost(ability.Value, allies);
                playerAttributes = (personal + teammate) / 0.4f / 100;
            }

            float roleBonus = 0;
            int consecutiveAttacks = attacker.ConsecutiveAttacks;
            foreach (var buff in RoleBuffs(attacker))
                roleBonus = AddDamageBonus(roleBonus, buff, target.Role, consecutiveAttacks);

            if (activeOptions.TryGetValue(attacker, out var buffs))
                foreach (var (buff, _) in buffs)
                    roleBonus = AddDamageBonus(roleBonus, buff, target.Role, consecutiveAttacks);

            float partnerBonus = 0;
            foreach (var ally in allies)
                partnerBonus += hero.Profile.PartnerDamageBonus(ally.Starter.HeroId);
            float counterBonus = 0;
            foreach (var enemy in enemies)
                counterBonus += hero.Profile.CounterDamageBonus(enemy.Starter.HeroId);

            var penalty = AttackPenalties(attacker, target);
            return new LegacyMobaAttackModifiers(playerAttributes, roleBonus, hero.Profile.EconomicDamageBonus(hero.Gold),
                hero.Profile.StrongPeriodDamageBonus(gameMinute()), partnerBonus - counterBonus,
                penalty.Mastery, penalty.Skill, teammate / 0.4f / 100);
        }

        private (float Mastery, float Skill) AttackPenalties(LegacyMobaFighter attacker, LegacyMobaFighter target)
        {
            var restraint = FindRestraint(attacker, target);
            int mastery = attacker.Starter.HeroSkillLevel, opposing = target.Starter.HeroSkillLevel;
            return (mastery < opposing ? restraint.HeroPenalty : 0, mastery == opposing ? restraint.HeroPenalty : 0);
        }

        // UIMobaSimBattleItem.ShowBuff lists the opening lineup. Never use post-kill gold
        // or a later live party to explain the decision the manager was offered.
        internal sealed class EntryEffects
        {
            internal readonly int Gold, GoldAttack, GoldHealth;
            internal readonly Trait[] Traits;
            internal readonly float Equipment, StrongPeriod, Partners, Counters;
            internal readonly int PartnerSlots, CounterSlots;
            internal readonly (int Slot, float Mastery, float Skill, bool IgnoresProtection)[] Matchups;

            internal EntryEffects(LegacyMobaOriginalBattleRules rules, LegacyMobaHeroActor hero,
                LegacyMobaHeroActor[] allies, LegacyMobaHeroActor[] enemies)
            {
                Gold = (int)hero.Gold;
                Traits = rules.championTraits[hero.Starter.HeroId];
                GoldAttack = hero.SpectatorStats.GoldAttack;
                GoldHealth = hero.SpectatorStats.GoldHealth;
                Equipment = hero.Profile.EconomicDamageBonus(hero.Gold);
                StrongPeriod = hero.Profile.StrongPeriodDamageBonus(rules.gameMinute());
                foreach (var ally in allies)
                {
                    float bonus = hero.Profile.PartnerDamageBonus(ally.Starter.HeroId);
                    Partners += bonus;
                    if (bonus != 0)
                        PartnerSlots |= 1 << (ally.Side * 5 + (int)ally.Role);
                }
                Matchups = new (int, float, float, bool)[enemies.Length];
                for (int i = 0; i < enemies.Length; i++)
                {
                    var enemy = enemies[i];
                    float counter = hero.Profile.CounterDamageBonus(enemy.Starter.HeroId);
                    Counters += counter;
                    if (counter != 0)
                        CounterSlots |= 1 << (enemy.Side * 5 + (int)enemy.Role);
                    var penalty = rules.AttackPenalties(hero, enemy);
                    Matchups[i] = (enemy.Side * 5 + (int)enemy.Role, penalty.Mastery, penalty.Skill,
                        rules.IgnoresProtection(enemy, hero));
                }
            }
        }

        public LegacyMobaDefenseModifiers DefenseModifiers(LegacyMobaFighter target, LegacyMobaFighter attacker,
            IReadOnlyList<LegacyMobaFighter> attackingAllies)
        {
            float protection = 0;
            foreach (var buff in RoleBuffs(target))
                if (buff.Kind == BuffKind.Protect)
                    protection += buff.Value;

            // MobaCorePlayer passes the attacker's live party to the target's protection query.
            foreach (var ally in attackingAllies)
                if (!ally.IsDead)
                    foreach (var buff in RoleBuffs(ally))
                        if (buff.Kind == BuffKind.ProtectPosition && buff.AppliesTo(target.Role))
                            protection += buff.Value;

            if (activeOptions.TryGetValue(target, out var buffs))
                foreach (var (buff, _) in buffs)
                    if (buff.Kind == BuffKind.Protect)
                        protection += buff.Value;

            return new LegacyMobaDefenseModifiers(Math.Min(0.6f, protection), IgnoresProtection(target, attacker));
        }

        private bool IgnoresProtection(LegacyMobaFighter target, LegacyMobaFighter attacker) =>
            enableSkillEffects && (target.Starter.HeroSkillLevel < attacker.Starter.HeroSkillLevel || IsSkillRestrained(target, attacker));

        public bool IsSkillRestrained(LegacyMobaFighter target, LegacyMobaFighter attacker) =>
            FindRestraint(target, attacker).Applies;

        private Restraint FindRestraint(LegacyMobaFighter target, LegacyMobaFighter attacker)
        {
            if (!enableSkillEffects)
                return default;

            int targetMastery = target.Starter.HeroSkillLevel;
            int attackerMastery = attacker.Starter.HeroSkillLevel;
            var targetSkill = attackerMastery > targetMastery ? "NONE" : GetSkillType(target.Starter.ActiveSkillEffectId);
            var sourceSkill = attackerMastery < targetMastery ? "NONE" : GetSkillType(attacker.Starter.ActiveSkillEffectId);
            return restraints.TryGetValue((sourceSkill, targetSkill), out var restraint) ? restraint : default;
        }

        private string GetSkillType(int effectId) => skillTypes.TryGetValue(effectId, out var skillType) ? skillType : "NONE";

        private Buff[] RoleBuffs(LegacyMobaFighter fighter) => championBuffs[fighter.Starter.HeroId];

        private static LegacyMobaHeroActor RequireHero(LegacyMobaFighter fighter) =>
            fighter as LegacyMobaHeroActor ?? throw new ArgumentException("Original battle rules require a native hero actor.", nameof(fighter));

        private void AddOptionBuff(LegacyMobaFighter fighter, Buff buff, int rounds)
        {
            if (!activeOptions.TryGetValue(fighter, out var list))
                activeOptions.Add(fighter, list = new List<(Buff, int)>());
            list.Add((buff, rounds));
        }

        private static float IgnoreChance(Buff buff, Role role)
        {
            float chance = 0;
            if (buff.Kind == BuffKind.IgnoreAttractToPosition)
                foreach (Role target in buff.Positions)
                    if (target == role)
                        chance += buff.Value;
            return chance;
        }

        private static float AddDamageBonus(float total, Buff buff, Role target, int consecutiveAttacks) => buff.Kind switch
        {
            BuffKind.AddDamage => total + buff.Value,
            BuffKind.AddDamageByTick => Math.Min(0.5f, total + buff.Value * consecutiveAttacks),
            BuffKind.AddDamageToPosition when buff.AppliesTo(target) => total + buff.Value,
            BuffKind.OddEvenDamage => total + (consecutiveAttacks % 2 == 0 ? buff.Value : buff.AlternateValue),
            _ => total
        };

        private void LoadCharacterBuffs(LuaTable scope)
        {
            const string buffsName = "CfgCharacterCombatBuff";
            var roles = new Dictionary<string, string[]>(StringComparer.Ordinal);
            using var rows = Table(scope, buffsName, ResourcePath);
            rows.ForEach<string, LuaTable>((role, row) =>
            {
                using (row)
                    roles.Add(role, Strings(row, "growth", $"{buffsName}[{role}]"));
            });

            using var champions = Table(scope, "CfgChampions", ResourcePath);
            champions.ForEach<int, LuaTable>((hero, row) =>
            {
                using (row)
                {
                    string context = $"CfgChampions[{hero}]";
                    var roleNames = Strings(row, "role", context);
                    int[] strengths = Integers(row, "roleAbility", context);
                    if (roleNames.Length != strengths.Length)
                        throw new InvalidDataException($"{context} has different role and role ability counts.");
                    var buffs = new List<Buff>();
                    for (int i = 0; i < roleNames.Length; i++)
                    {
                        if (!roles.TryGetValue(roleNames[i], out var growth))
                            throw new InvalidDataException($"{context} has unknown role '{roleNames[i]}'.");
                        foreach (string text in growth)
                            buffs.Add(ParseBuff(text, strengths[i]));
                    }
                    var all = buffs.ToArray();
                    championBuffs.Add(hero, all);
                    // Retain the original role boundaries without parsing a second set of effects.
                    var traits = new Trait[roleNames.Length];
                    int offset = 0;
                    for (int i = 0; i < roleNames.Length; i++)
                    {
                        int count = roles[roleNames[i]].Length;
                        traits[i] = new Trait(roleNames[i], strengths[i], new ArraySegment<Buff>(all, offset, count));
                        offset += count;
                    }
                    championTraits.Add(hero, traits);
                }
            });
        }

        private void LoadRestraints(LuaTable scope)
        {
            using var skills = Table(scope, "CfgMobaSkill", ResourcePath);
            skills.ForEach<int, LuaTable>((id, row) =>
            {
                using (row)
                    skillTypes.Add(id, RequiredText(row, "skillType", $"CfgMobaSkill[{id}]"));
            });

            const string name = "CfgMobaSkillRestrain";
            using var sources = Table(scope, name, ResourcePath);
            sources.ForEach<string, LuaTable>((attacker, targets) =>
            {
                using (targets)
                {
                    targets.ForEach<string, LuaTable>((target, row) =>
                    {
                        using (row)
                        {
                            string[] effects = Strings(row, "effect", $"{name}[{attacker}][{target}]");
                            float heroPenalty = 0;
                            foreach (string effect in effects)
                                if (effect.StartsWith("HeroAttributeAdd_", StringComparison.Ordinal))
                                {
                                    heroPenalty = ReadFloat(effect.Substring("HeroAttributeAdd_".Length));
                                    break;
                                }

                            // EMData leaves empty Lua arrays unset. BeRestrain checks for a non-null array.
                            restraints.Add((attacker, target), new Restraint(effects.Length > 0, heroPenalty));
                        }
                    });
                }
            });
        }

        private void LoadOptions(LuaTable scope)
        {
            const string name = "CfgMobaBattleOption";
            using var rows = Table(scope, name, ResourcePath);
            rows.ForEach<int, LuaTable>((id, row) =>
            {
                using (row)
                {
                    string context = $"{name}[{id}]";
                    int period = Integer(row, "period", context);
                    bool isAttacking = Integer(row, "side", context) == 1;
                    var type = Enum.Parse<LegacyMobaEventType>(RequiredText(row, "type", context));
                    var labels = Strings(row, "option", context);
                    var effects = Strings(row, "effect", context);
                    if (labels.Length != effects.Length)
                        throw new InvalidDataException($"{context} has different option and effect counts.");
                    var choices = new LegacyMobaBattleOption[effects.Length];
                    for (int i = 0; i < effects.Length; i++)
                        choices[i] = ParseOption(effects[i], labels[i]);
                    options.Add((period, type, isAttacking), Array.AsReadOnly(choices));
                }
            });
        }

        private static Buff ParseBuff(string text, int level)
        {
            string[] parts = text.Split('_');
            var kind = Enum.Parse<BuffKind>(parts[0]);
            float value = ReadFloat(parts[1]) * level;
            if (kind == BuffKind.OddEvenDamage)
                return new Buff(kind, value, ReadFloat(parts[2]) * level);
            if (kind is not (BuffKind.IgnoreAttractToPosition or BuffKind.AddDamageToPosition or BuffKind.ProtectPosition))
                return new Buff(kind, value);

            var roles = new Role[parts.Length - 2];
            for (int i = 0; i < roles.Length; i++)
                roles[i] = Enum.Parse<Role>(parts[i + 2], ignoreCase: true);
            return new Buff(kind, value, positions: roles);
        }

        private static LegacyMobaBattleOption ParseOption(string text, string label)
        {
            string[] parts = text.Split('_');
            var kind = Enum.Parse<LegacyMobaBattleOptionKind>(parts[0]);
            return kind switch
            {
                LegacyMobaBattleOptionKind.FightAndEscape => new LegacyMobaBattleOption(kind, label, ReadFloat(parts[1])),
                LegacyMobaBattleOptionKind.FullOutput => new LegacyMobaBattleOption(kind, label, ReadFloat(parts[1]),
                    ReadRounds(parts[2]), ReadFloat(parts[3])),
                LegacyMobaBattleOptionKind.CounterAttack => new LegacyMobaBattleOption(kind, label, ReadFloat(parts[1]),
                    ReadRounds(parts[2]), ReadFloat(parts[3]), ReadRounds(parts[4])),
                _ => new LegacyMobaBattleOption(kind, label)
            };
        }

        private static string RequiredText(LuaTable row, string key, string context) =>
            row.Get<string>(key) ?? throw new InvalidDataException($"{context}.{key} is missing.");

        private static float ReadFloat(string text) => float.Parse(text, CultureInfo.InvariantCulture);

        private static int ReadRounds(string text) => int.Parse(text, CultureInfo.InvariantCulture);
    }
}
