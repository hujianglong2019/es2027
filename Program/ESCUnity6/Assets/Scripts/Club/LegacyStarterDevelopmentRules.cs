using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;
using static ESportsClub.Club.LegacyStarterRoster;

namespace ESportsClub.Club
{
    internal sealed class LegacyStarterDevelopmentRules
    {
        private readonly Catalog catalog;
        private readonly string[][] stylePools;
        private readonly SkillPool[][] skillPools;
        private readonly int[] styleMin, styleMax, skillLimit;

        private LegacyStarterDevelopmentRules(Catalog catalog, LuaTable row, string context, int positionCount, bool useFpsDevelopment)
        {
            this.catalog = catalog;
            stylePools = Integers(row, "style", context).Select(catalog.Styles).ToArray();
            styleMin = Integers(row, "styleMin", context);
            styleMax = Integers(row, "styleMax", context);
            if (stylePools.Length > 0 && (styleMin.Length == 0 || styleMin.Length != styleMax.Length ||
                styleMin.Min() < 0 || styleMin.Max() > styleMax.Min() ||
                styleMax.Max() > stylePools.Min(pool => pool.Length)))
                throw new InvalidDataException($"{context} has invalid style counts.");

            // The original FPS starter templates leave the MOBA hero-skill capacity empty.
            int[] limits = Integers(row, "skillLimit", context);
            skillLimit = useFpsDevelopment && limits.Length == 0 ? new int[2] : Range(row, "skillLimit", context);
            skillPools = Strings(row, "initialSkillPool", context).Select(catalog.SkillPools).ToArray();
            if (skillPools.Length != 0 && skillPools.Length != positionCount)
                throw new InvalidDataException($"{context} has a different number of skill and position pools.");
        }

        public Specialization Roll(Random random, int positionIndex, int age, int abilityCount)
        {
            var skills = new List<HeroSkill>();
            float cost = 0;
            if (skillPools.Length != 0)
            {
                foreach (SkillPool pool in skillPools[positionIndex])
                {
                    int count = Next(random, pool.Count[0], pool.Count[1] + 1);
                    for (int i = 0; i < count; i++)
                    {
                        Choice option = Pick(random, pool.Choices);
                        int stars = Math.Min(Next(random, pool.Stars[0], pool.Stars[1] + 1), option.Specified ? 5 : 3);
                        int hero = option.Specified ? Pick(random, option.Heroes) : 0;
                        var skill = Pick(random, option.Skills);
                        int effect = Pick(random, skill.Effects);
                        skills.Add(new HeroSkill(skill.Type, stars, effect, hero, option.Character));
                        cost += catalog.Cost(stars, hero != 0);
                    }
                }
            }
            int capacity = Math.Max(Next(random, skillLimit[0], skillLimit[1] + 1), (int)cost);

            var styles = new List<string>();
            if (stylePools.Length > 0)
            {
                var choices = new List<string>(Pick(random, stylePools));
                int min = Pick(random, styleMin);
                int max = Pick(random, styleMax);
                int count = Next(random, min, max + 1);
                for (int i = 0; i < count; i++)
                {
                    int index = Next(random, 0, choices.Count);
                    styles.Add(choices[index]);
                    choices.RemoveAt(index);
                }
            }

            float[] aging = Array.Empty<float>();
            if (catalog.TryGetAging(age, out var band))
            {
                aging = new float[abilityCount];
                for (int i = 0; i < aging.Length; i++)
                    aging[i] = band.Min == band.Max ? band.Min : band.Min + (float)random.NextDouble() * (band.Max - band.Min);
            }
            return new Specialization(skills.ToArray(), capacity, cost, styles.ToArray(), aging);
        }

        internal sealed class SkillPool
        {
            public int[] Count, Stars;
            public Choice[] Choices;
        }

        internal sealed class Choice
        {
            public string Character;
            public bool Specified;
            public int[] Heroes;
            public (string Type, int[] Effects)[] Skills;
        }

        internal sealed class Catalog
        {
            internal sealed class Champion
            {
                public readonly int Id;
                public readonly string NameKey, Image;
                public readonly int Defense, Offense, Difficulty;
                public readonly string[] Roles, StrongTerms;
                public readonly int[] RoleRatings, Partners, Counters;
                public readonly string GoldNeed;

                public Champion(int id, LuaTable row)
                {
                    string context = $"CfgChampions[{id}]";
                    Id = id;
                    NameKey = Text(row, "name", context);
                    Image = Text(row, "image", context);
                    Defense = Integer(row, "defenseAbility", context);
                    Offense = Integer(row, "offenseAbility", context);
                    Difficulty = Integer(row, "playDiffculty", context);
                    Roles = Strings(row, "role", context);
                    RoleRatings = Integers(row, "roleAbility", context);
                    StrongTerms = Strings(row, "strongTerm", context);
                    GoldNeed = Text(row, "goldNeed", context);
                    Partners = Integers(row, "partnerChampions", context);
                    Counters = Integers(row, "restraintChampions", context);
                    if (Integer(row, "id", context) != Id || Roles.Length == 0 || Roles.Length != RoleRatings.Length ||
                        Defense is < 0 or > 10 || Offense is < 0 or > 10 || Difficulty is < 0 or > 10)
                        throw new InvalidDataException($"{context} has an inconsistent ID, role ratings or ability bar values.");
                }
            }

            private readonly Dictionary<int, string[]> styles = new();
            private readonly Dictionary<string, SkillPool[]> skills = new(StringComparer.Ordinal);
            private readonly Dictionary<int, (float Common, float Specified)> costs = new();
            private readonly Dictionary<int, (float Min, float Max)> aging = new();
            private readonly List<Champion> heroCatalog = new();
            private readonly Dictionary<int, Champion> heroById = new();
            private readonly Dictionary<string, (string NameKey, string DetailKey)> heroCopy = new(StringComparer.Ordinal);
            private readonly Dictionary<int, List<int>> counteredBy = new();
            private readonly Dictionary<int, string> skillNames = new();
            private readonly Dictionary<int, LegacyMobaLaneSkills.Skill> laneSkills = new();
            private readonly Dictionary<(string Attack, string Target), float> skillCounters;
            private readonly int lastAge;

            internal IReadOnlyList<Champion> Champions { get; }

            public Catalog(LuaTable members, LuaTable champions)
            {
                var heroIds = new Dictionary<string, List<int>>(StringComparer.Ordinal);
                var effects = new Dictionary<string, List<int>>(StringComparer.Ordinal);
                using var heroRows = Table(champions, "CfgChampions", "CfgMOBASimChampions.lua");
                heroRows.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                    {
                        var hero = new Champion(id, row);
                        heroCatalog.Add(hero);
                        heroById.Add(id, hero);
                        foreach (string role in hero.Roles.Distinct())
                            Add(heroIds, role, id);
                    }
                });
                // The unmodded champion table is an array; the old dictionary retains its insertion order.
                heroCatalog.Sort((left, right) => left.Id.CompareTo(right.Id));
                Champions = heroCatalog.AsReadOnly();
                using var contentRows = Table(champions, "CfgContentText", "CfgMOBASimChampions.lua");
                contentRows.ForEach<string, LuaTable>((id, row) =>
                {
                    using (row)
                    {
                        string context = $"CfgContentText[{id}]";
                        if (Text(row, "id", context) != id)
                            throw new InvalidDataException($"{context} has an inconsistent ID.");
                        heroCopy.Add(id, (Text(row, "name", context), Text(row, "detail", context)));
                    }
                });
                foreach (var hero in heroCatalog)
                {
                    foreach (string key in hero.Roles.Concat(hero.StrongTerms).Append(hero.GoldNeed))
                        if (!heroCopy.ContainsKey(key))
                            throw new InvalidDataException($"Champion {hero.Id} references unknown hero copy '{key}'.");
                    foreach (int id in hero.Partners.Concat(hero.Counters))
                        if (!heroById.ContainsKey(id))
                            throw new InvalidDataException($"Champion {hero.Id} references unknown champion {id}.");
                    foreach (int opponent in hero.Counters)
                    {
                        if (!counteredBy.TryGetValue(opponent, out var counters))
                            counteredBy.Add(opponent, counters = new List<int>());
                        counters.Add(hero.Id);
                    }
                }
                skillCounters = LegacyMobaLaneSkills.ReadCounters(champions);
                using var effectRows = Table(champions, "CfgMobaSkill", "CfgMOBASimChampions.lua");
                effectRows.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                    {
                        string context = $"CfgMobaSkill[{id}]";
                        Add(effects, Text(row, "skillType", context), id);
                        skillNames.Add(id, Text(row, "name", context));
                        laneSkills.Add(id, new LegacyMobaLaneSkills.Skill(row));
                    }
                });
                using var costRows = Table(champions, "CfgMobaSkillCost", "CfgMOBASimChampions.lua");
                costRows.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                    {
                        string context = $"CfgMobaSkillCost[{id}]";
                        costs.Add(Integer(row, "level", context),
                            ((float)Number(row, "common", context), (float)Number(row, "specified", context)));
                    }
                });

                var skillPresets = new Dictionary<string, SkillPool>(StringComparer.Ordinal);
                using var skillRows = Table(members, "CfgMobaInitialHeroSkillPool", "CfgTeamMember.lua");
                skillRows.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                    {
                        string context = $"CfgMobaInitialHeroSkillPool[{id}]";
                        var choices = Strings(row, "skill", context)
                            .Select(key => ReadChoice(key, heroIds, effects, context)).ToArray();
                        int[] stars = Range(row, "level", context);
                        int[] count = Range(row, "num", context);
                        if (stars[0] < 1 || (count[1] > 0 && choices.Length == 0))
                            throw new InvalidDataException($"{context} has an invalid skill count or level.");
                        skillPresets.Add(Text(row, "stringID", context), new SkillPool { Choices = choices, Count = count, Stars = stars });
                    }
                });
                using var heroPools = Table(members, "CfgMobaInitialHeroPool", "CfgTeamMember.lua");
                heroPools.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                    {
                        string context = $"CfgMobaInitialHeroPool[{id}]";
                        skills.Add(Text(row, "stringID", context), Strings(row, "skillPool", context)
                            .Select(key => Required(skillPresets, key, "CfgMobaInitialHeroSkillPool")).ToArray());
                    }
                });

                using var styleRows = Table(members, "CfgGameStyleRandom", "CfgTeamMember.lua");
                styleRows.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                        styles.Add(id, Strings(row, "style", $"CfgGameStyleRandom[{id}]"));
                });
                using var agingRows = Table(members, "CfgAbilityAging", "CfgTeamMember.lua");
                for (int i = 1; i <= agingRows.Length; i++)
                {
                    using var row = Table(agingRows, i, "CfgAbilityAging");
                    string context = $"CfgAbilityAging[{i}]";
                    int age = Integer(row, "age", context);
                    float min = (float)Number(row, "min", context);
                    float max = (float)Number(row, "max", context);
                    if (age <= lastAge || min > max)
                        throw new InvalidDataException($"{context} has an unordered age or range.");
                    aging.Add(age, (min, max));
                    lastAge = age;
                }
                if (lastAge == 0)
                    throw new InvalidDataException("CfgAbilityAging is empty.");
            }

            internal bool ContainsChampion(int id) => heroById.ContainsKey(id);

            internal Champion GetChampion(int id) => heroById.TryGetValue(id, out var champion) ? champion :
                throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown MOBA champion.");

            internal (string NameKey, string DetailKey) GetHeroCopy(string key) =>
                Required(heroCopy, key, "CfgContentText");

            internal string GetSkillNameKey(int effectId) => Required(skillNames, effectId, "CfgMobaSkill");
            internal LegacyMobaLaneSkills.Skill LaneSkill(int effectId) => Required(laneSkills, effectId, "CfgMobaSkill");
            internal bool Counters(string source, string target) => skillCounters.ContainsKey((source, target));

            internal IReadOnlyList<int> GetCounteredBy(int id)
            {
                GetChampion(id);
                return counteredBy.TryGetValue(id, out var counters) ? counters.AsReadOnly() : Array.Empty<int>();
            }

            public LegacyStarterDevelopmentRules Read(LuaTable row, string context, int positionCount, bool useFpsDevelopment) =>
                new(this, row, context, positionCount, useFpsDevelopment);

            internal static bool AppliesTo(HeroSkill skill, Champion hero) =>
                skill.HeroId == 0 ? Array.IndexOf(hero.Roles, skill.Character) >= 0 : skill.HeroId == hero.Id;

            internal IEnumerable<HeroSkill> GetHeroSkills(Specialization development, Champion hero) =>
                development.Skills.Where(skill => AppliesTo(skill, hero));

            internal List<(Champion Hero, int Level)> GetHeroPool(Specialization development, bool includeHidden = true)
            {
                var result = new List<(Champion Hero, int Level)>(heroCatalog.Count);
                foreach (var hero in heroCatalog)
                {
                    int level = 0;
                    foreach (var skill in development.Skills)
                        if ((includeHidden || skill.HiddenUses <= 0) && AppliesTo(skill, hero))
                            level = Math.Max(level, skill.Stars);
                    result.Add((hero, level));
                }
                return result;
            }

            internal List<(Champion Hero, int Level)> RankHeroes(Specialization development, bool includeHidden = true)
            {
                var result = GetHeroPool(development, includeHidden);
                SortOriginal(result, (left, right) => right.Level.CompareTo(left.Level));
                return result;
            }

            // The original Mono comparator sort used a midpoint partition and swapped equal entries.
            internal static void SortOriginal<T>(List<T> entries, Comparison<T> compare) =>
                SortOriginal(entries, compare, 0, entries.Count - 1);

            private static void SortOriginal<T>(List<T> entries, Comparison<T> compare, int first, int last)
            {
                if (first >= last)
                    return;

                int left = first;
                int right = last;
                T pivot = entries[first + (last - first) / 2];
                while (true)
                {
                    while (left < last && compare(entries[left], pivot) < 0)
                        left++;
                    while (right > first && compare(entries[right], pivot) > 0)
                        right--;
                    if (left > right)
                        break;

                    (entries[left], entries[right]) = (entries[right], entries[left]);
                    left++;
                    right--;
                }
                SortOriginal(entries, compare, first, right);
                SortOriginal(entries, compare, left, last);
            }

            public string[] Styles(int id) => Required(styles, id, "CfgGameStyleRandom");
            public SkillPool[] SkillPools(string key) => Required(skills, key, "CfgMobaInitialHeroPool");
            public bool TryGetAging(int age, out (float Min, float Max) band) =>
                aging.TryGetValue(Math.Min(age, lastAge), out band);
            public float Cost(int stars, bool specified)
            {
                var cost = Required(costs, stars, "CfgMobaSkillCost");
                return specified ? cost.Specified : cost.Common;
            }

            private static Choice ReadChoice(string key, Dictionary<string, List<int>> heroes,
                Dictionary<string, List<int>> effects, string context)
            {
                string[] parts = key.Split('_');
                if (parts.Length != 2 || (parts[0] != "HeroSpecified" && parts[0] != "HeroCharacter"))
                    throw new InvalidDataException($"{context} has unsupported hero specialization '{key}'.");
                string character = parts[1];
                bool specified = parts[0] == "HeroSpecified";
                string[] types = character switch
                {
                    "Assassin" => new[] { "Dart" },
                    "Master" => new[] { "Dart", "RemotePoke" },
                    "Fighters" or "Tank" => new[] { "MeleeAttack" },
                    "Shooter" => new[] { "RemotePoke" },
                    "Support" => new[] { "Protect" },
                    _ => throw new InvalidDataException($"{context} has unsupported hero character '{character}'.")
                };
                return new Choice
                {
                    Character = character,
                    Specified = specified,
                    Heroes = specified ? Required(heroes, character, "CfgChampions.role").ToArray() : Array.Empty<int>(),
                    Skills = types.Select(type => (type, Required(effects, type, "CfgMobaSkill.skillType").ToArray())).ToArray()
                };
            }

            private static void Add(Dictionary<string, List<int>> index, string key, int id)
            {
                if (!index.TryGetValue(key, out var entries))
                    index.Add(key, entries = new List<int>());
                entries.Add(id);
            }

            private static string Text(LuaTable row, string field, string context) => row.Get<string>(field) ??
                throw new InvalidDataException($"{context}.{field} is missing.");

            private static TValue Required<TKey, TValue>(Dictionary<TKey, TValue> rows, TKey key, string table) =>
                rows.TryGetValue(key, out TValue value) ? value : throw new InvalidDataException($"Missing {table}[{key}].");
        }
    }
}
