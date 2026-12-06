using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;
using static ESportsClub.Club.LegacyStarterRoster;

namespace ESportsClub.Club
{
    internal sealed class LegacyStarterGrowthRules
    {
        internal enum Difficulty { NONE, Low, Medium, LittleHigh, High, VeryHigh, ExtremelyHigh, Limited, Undefined }

        internal sealed class TraitPool
        {
            public int Budget;
            public int[] Groups;
            public float[] Probabilities;
        }

        private readonly Catalog catalog;
        private readonly int[] experience, endurance, patience, attitudes, conversations;
        private readonly (float Min, float Max) personality;
        private readonly int[][] teamClaims;
        private readonly TraitPool[] traitPools;
        private readonly (int Id, Difficulty Difficulty, int Potential)[][] potentialPools;

        private LegacyStarterGrowthRules(Catalog catalog, LuaTable row, string context)
        {
            this.catalog = catalog;
            experience = Range(row, "expMax", context);
            endurance = Range(row, "endurance", context);
            patience = Range(row, "patience", context);
            attitudes = RequiredIds(row, "contractAttitude", context);
            conversations = RequiredIds(row, "conversationPool", context);
            using var personalityRow = Table(row, "personality", context);
            if (personalityRow.Length != 2)
                throw new InvalidDataException($"{context}.personality must have two bounds.");
            personality = ((float)Number(personalityRow, 1, context), (float)Number(personalityRow, 2, context));
            if (float.IsInfinity(personality.Min) || float.IsInfinity(personality.Max) || personality.Min > personality.Max)
                throw new InvalidDataException($"{context}.personality has invalid bounds.");

            teamClaims = RequiredIds(row, "teamClaim", context).Select(id => catalog.TeamPreset(id, context)).ToArray();
            traitPools = Strings(row, "characteristic", context).Select(key => catalog.TraitPreset(key, context)).ToArray();
            if (traitPools.Length == 0)
                throw new InvalidDataException($"{context} has no trait presets.");
            potentialPools = RequiredIds(row, "upgradeClaim", context).Select(id => catalog.PotentialPreset(id, context)).ToArray();
            catalog.ValidateIds(attitudes, conversations, context);
        }

        public Growth Roll(Random random, string[] positions, int initialPotential, int abilityCount)
        {
            int experienceMax = Next(random, experience[0], experience[1] + 1);
            int enduranceMax = Next(random, endurance[0], endurance[1] + 1);
            float affinity = personality.Min + (float)random.NextDouble() * (personality.Max + 1f - personality.Min);
            int negotiationPatience = Next(random, patience[0], patience[1] + 1);
            int[] requirements = Pick(random, teamClaims);
            int attitude = Pick(random, attitudes);
            TraitPool pool = Pick(random, traitPools);
            int total = 0;
            var traits = new List<int>();
            for (int i = 0; i < pool.Groups.Length; i++)
                if (i >= pool.Probabilities.Length || (float)random.NextDouble() <= pool.Probabilities[i])
                    TryTrait(pool.Groups[i]);
            foreach (int group in catalog.TraitGroups)
                if (!pool.Groups.Contains(group))
                    TryTrait(group);

            var goals = new List<PotentialGoal>();
            foreach (var target in Pick(random, potentialPools))
            {
                int? claimId = target.Difficulty == Difficulty.Limited
                    ? target.Id : catalog.PickClaim(random, target.Difficulty, positions);
                goals.Add(new PotentialGoal(claimId, Math.Max(target.Potential * abilityCount, initialPotential)));
            }
            int conversation = Pick(random, conversations);
            return new Growth(experienceMax, enduranceMax, affinity, negotiationPatience, attitude, conversation,
                requirements, traits.Count == 0 ? new[] { 2 } : traits.Take(5).ToArray(), goals.ToArray());

            void TryTrait(int group)
            {
                var trait = catalog.PickTrait(random, group);
                if (!trait.HasValue || total + trait.Value.Weight > pool.Budget)
                    return;
                total += trait.Value.Weight;
                traits.Add(trait.Value.Id);
            }
        }

        internal sealed class Catalog
        {
            private readonly Dictionary<int, int[]> teamPresets = new();
            private readonly Dictionary<string, TraitPool> traitPresets = new(StringComparer.Ordinal);
            private readonly Dictionary<int, (int, Difficulty, int)[]> potentialPresets = new();
            private readonly Dictionary<int, List<(int Id, int Weight)>> traitsByGroup = new();
            private readonly List<int> traitGroups = new();
            private readonly List<(int Id, Difficulty Difficulty, string[] Positions)> claims = new();
            private readonly Dictionary<int, (string Category, int Difficulty)> claimDisplay = new();
            private readonly HashSet<int> teammateClaimIds = new();
            private readonly HashSet<int> attitudeIds, conversationIds;

            public IReadOnlyList<int> TraitGroups => traitGroups;

            public Catalog(LuaTable scope, LuaTable claimsTable)
            {
                claimsTable.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                    {
                        string context = $"CfgTeamMemberClaim[{id}]";
                        string category = row.Get<string>("type");
                        if (Integer(row, "id", context) != id ||
                            !claimDisplay.TryAdd(id, (category, Integer(row, "difficulty", context))))
                            throw new InvalidDataException($"{context} has an inconsistent ID.");
                        if (category == "TeamMember")
                            teammateClaimIds.Add(id);
                        claims.Add((id, ReadDifficulty(row, "difficultyType", context), Strings(row, "mobaPosition", context)));
                    }
                });
                using var team = Table(scope, "CfgTeamMemberTeamClaim", "CfgTeamMember.lua");
                team.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                        teamPresets.Add(id, Integers(row, "claim", $"CfgTeamMemberTeamClaim[{id}]"));
                });
                using var traits = Table(scope, "CfgTeamMemberCharacteristic", "CfgTeamMember.lua");
                traits.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                    {
                        string context = $"CfgTeamMemberCharacteristic[{id}]";
                        int group = Integer(row, "group", context);
                        if (!traitsByGroup.TryGetValue(group, out var options))
                        {
                            options = new List<(int, int)>();
                            traitsByGroup.Add(group, options);
                            traitGroups.Add(group);
                        }
                        options.Add((id, Integer(row, "value", context)));
                    }
                });
                using var pools = Table(scope, "CfgTeamMemberCharacterPool", "CfgTeamMember.lua");
                pools.ForEach<string, LuaTable>((key, row) =>
                {
                    using (row)
                    {
                        string context = $"CfgTeamMemberCharacterPool[{key}]";
                        using var probability = Table(row, "groupProbability", context);
                        float[] chances = Enumerable.Range(1, probability.Length)
                            .Select(i => (float)Number(probability, i, context)).ToArray();
                        if (chances.Any(value => value < 0 || value > 1))
                            throw new InvalidDataException($"{context} has a group probability outside [0, 1].");
                        traitPresets.Add(key, new TraitPool
                        {
                            Budget = Integer(row, "criticalValue", context),
                            Groups = Integers(row, "groupOrder", context),
                            Probabilities = chances
                        });
                    }
                });
                using var potentials = Table(scope, "CfgTeamMemberPotentialClaim", "CfgTeamMember.lua");
                potentials.ForEach<int, LuaTable>((id, row) =>
                {
                    using (row)
                    {
                        string context = $"CfgTeamMemberPotentialClaim[{id}]";
                        var targets = new List<(int, Difficulty, int)>();
                        for (int i = 1; i <= 3; i++)
                        {
                            var difficulty = ReadDifficulty(row, "difficulty" + i, context);
                            if (difficulty == Difficulty.Undefined)
                                continue;
                            int claim = Integer(row, "ID" + i, context);
                            if (difficulty == Difficulty.Limited && !claimDisplay.ContainsKey(claim))
                                throw new InvalidDataException($"{context} references unknown fixed claim {claim}.");
                            // Unity 5 loads these Lua numbers into C# int fields before scaling by ability count.
                            int potential = Convert.ToInt32(Number(row, "potential" + i, context));
                            targets.Add((claim, difficulty, potential));
                        }
                        potentialPresets.Add(id, targets.ToArray());
                    }
                });
                attitudeIds = IdSet(scope, "CfgTeamMemberContractAttitude");
                conversationIds = IdSet(scope, "CfgTeamMemberConversation");
            }

            public LegacyStarterGrowthRules Read(LuaTable row, string context) => new(this, row, context);
            public bool IsTeammateClaim(int id) => teammateClaimIds.Contains(id);
            internal (string Category, int Difficulty) GetClaimDisplay(int id) =>
                Lookup(claimDisplay, id, "Opening potential goal", "CfgTeamMemberClaim");

            public int[] TeamPreset(int id, string context)
            {
                var preset = Lookup(teamPresets, id, context, "CfgTeamMemberTeamClaim");
                foreach (int claimId in preset)
                    if (!claimDisplay.ContainsKey(claimId))
                        throw new InvalidDataException($"CfgTeamMemberTeamClaim[{id}] references unknown claim {claimId}.");
                return preset;
            }

            internal TraitPool TraitPreset(string key, string context) =>
                Lookup(traitPresets, key, context, "CfgTeamMemberCharacterPool");

            internal (int, Difficulty, int)[] PotentialPreset(int id, string context) =>
                Lookup(potentialPresets, id, context, "CfgTeamMemberPotentialClaim");

            public void ValidateIds(int[] attitudes, int[] conversations, string context)
            {
                if (attitudes.Any(id => !attitudeIds.Contains(id)) || conversations.Any(id => !conversationIds.Contains(id)))
                    throw new InvalidDataException($"{context} references an unknown attitude or conversation ID.");
            }

            public (int Id, int Weight)? PickTrait(Random random, int group) =>
                traitsByGroup.TryGetValue(group, out var options) ? Pick(random, options) : null;

            internal int? PickClaim(Random random, Difficulty difficulty, string[] positions)
            {
                var candidates = claims.Where(c => c.Difficulty == difficulty &&
                    (c.Positions.Length == 0 || c.Positions.Intersect(positions).Any())).Select(c => c.Id).ToArray();
                return candidates.Length == 0 ? null : Pick(random, candidates);
            }

            private static HashSet<int> IdSet(LuaTable scope, string name)
            {
                using var rows = Table(scope, name, "CfgTeamMember.lua");
                var ids = new HashSet<int>();
                rows.ForEach<int, LuaTable>((key, row) =>
                {
                    using (row)
                        ids.Add(Integer(row, "id", $"{name}[{key}]"));
                });
                return ids;
            }
        }

        private static int[] RequiredIds(LuaTable row, string name, string context)
        {
            int[] ids = Integers(row, name, context);
            return ids.Length > 0 ? ids : throw new InvalidDataException($"{context}.{name} has no entries.");
        }

        private static Difficulty ReadDifficulty(LuaTable row, string field, string context)
        {
            string value = row.Get<string>(field);
            if (Enum.TryParse(value, out Difficulty difficulty) && Enum.IsDefined(typeof(Difficulty), difficulty))
                return difficulty;
            throw new InvalidDataException($"{context}.{field} has unknown difficulty '{value}'.");
        }

        private static TValue Lookup<TKey, TValue>(Dictionary<TKey, TValue> records, TKey key, string context, string table) =>
            records.TryGetValue(key, out TValue value) ? value :
                throw new InvalidDataException($"{context} references missing {table}[{key}].");
    }
}
