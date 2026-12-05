using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityRandom = UnityEngine.Random;

namespace ESportsClub.Club
{
    // The pre-contract starter fields only. This is not a complete EMTeamMember or a save model.
    public sealed class LegacyStarterRoster
    {
        public readonly struct Identity
        {
            public readonly string FirstName, LastName, Nickname, Figure, Nation, Region;
            public readonly DateTime BirthDate;

            internal Identity(string firstName, string lastName, string nickname, string figure, string nation,
                string region, DateTime birthDate)
            {
                FirstName = firstName;
                LastName = lastName;
                Nickname = nickname;
                Figure = figure;
                Nation = nation;
                Region = region;
                BirthDate = birthDate;
            }
        }

        public sealed class Starter
        {
            public readonly Identity PlayerIdentity;
            public readonly int TemplateId, Potential, Fans;
            public readonly float BodyEndurance, MentalEndurance;
            public readonly IReadOnlyList<string> Positions;
            public readonly IReadOnlyList<float> Abilities;
            public readonly Growth Growth;
            public readonly Specialization Development;

            internal Starter(Identity identity, int templateId, string[] positions, float[] abilities,
                int potential, int fans, float bodyEndurance, float mentalEndurance, Growth growth, Specialization development)
            {
                PlayerIdentity = identity;
                TemplateId = templateId;
                Positions = Array.AsReadOnly(positions);
                Abilities = Array.AsReadOnly(abilities);
                Potential = potential;
                Fans = fans;
                BodyEndurance = bodyEndurance;
                MentalEndurance = mentalEndurance;
                Growth = growth;
                Development = development;
            }
        }

        public readonly struct HeroSkill
        {
            public readonly string Type, Character;
            public readonly int Stars, EffectId, HeroId;

            internal HeroSkill(string type, int stars, int effectId, int heroId, string character)
            {
                Type = type;
                Stars = stars;
                EffectId = effectId;
                HeroId = heroId;
                Character = character;
            }
        }

        public sealed class Specialization
        {
            public readonly IReadOnlyList<HeroSkill> Skills;
            public readonly int Capacity;
            public readonly float SkillCost;
            public readonly IReadOnlyList<string> Styles;
            public readonly IReadOnlyList<float> AbilityAging;

            internal Specialization(HeroSkill[] skills, int capacity, float cost, string[] styles, float[] aging)
            {
                Skills = Array.AsReadOnly(skills);
                Capacity = capacity;
                SkillCost = cost;
                Styles = Array.AsReadOnly(styles);
                AbilityAging = Array.AsReadOnly(aging);
            }
        }

        public readonly struct PotentialGoal
        {
            public readonly int? ClaimId;
            public readonly int Target;

            internal PotentialGoal(int? claimId, int target)
            {
                ClaimId = claimId;
                Target = target;
            }
        }

        public sealed class Growth
        {
            public readonly int ExperienceMax, Endurance, Patience, ContractAttitudeId, ConversationPoolId;
            public readonly float Personality;
            public readonly IReadOnlyList<int> TeamClaims, Traits;
            public readonly IReadOnlyList<PotentialGoal> PotentialGoals;

            internal Growth(int experienceMax, int endurance, float personality, int patience, int attitudeId,
                int conversationId, int[] claims, int[] traits, PotentialGoal[] goals)
            {
                ExperienceMax = experienceMax;
                Endurance = endurance;
                Personality = personality;
                Patience = patience;
                ContractAttitudeId = attitudeId;
                ConversationPoolId = conversationId;
                TeamClaims = Array.AsReadOnly(claims);
                Traits = Array.AsReadOnly(traits);
                PotentialGoals = Array.AsReadOnly(goals);
            }
        }

        private static readonly string[] MobaSlots = { "Top", "Jungle", "Mid", "Adc", "Support" };
        private readonly LegacyOpeningConfig config;
        private readonly LegacyStarterRules rules;
        private readonly Random gameRandom;
        private UnityRandom.State abilityRandom;

        public LegacyStarterRoster(LegacyOpeningConfig config, int gameSeed, int unitySeed)
        {
            this.config = config ?? throw new ArgumentNullException(nameof(config));
            rules = config.StarterRules ?? throw new NotSupportedException(
                "Starter generation currently supports the original China MOBA level 2 opening only.");
            gameRandom = new Random(gameSeed);
            UnityRandom.State previous = UnityRandom.state;
            UnityRandom.InitState(unitySeed);
            abilityRandom = UnityRandom.state;
            UnityRandom.state = previous;
        }

        public IReadOnlyList<Starter> CreateInitial() => WithUnityRandom(() =>
            Array.AsReadOnly(rules.Initial.Select(t => Draw(t, null)).ToArray()));

        public IReadOnlyList<Starter> CreateTeamInitDraft() => Reroll(CreateInitial());

        public IReadOnlyList<Starter> Reroll(IReadOnlyList<Starter> current)
        {
            if (current == null)
                throw new ArgumentNullException(nameof(current));
            if (current.Count != MobaSlots.Length || current.Any(starter => starter == null))
                throw new ArgumentException("The original opening reroll requires five existing starters.", nameof(current));
            return WithUnityRandom(() =>
            {
                var next = new Starter[MobaSlots.Length];
                var scheme = Pick(gameRandom, rules.Schemes);
                foreach (var pool in scheme)
                {
                    var available = pool.Where(t => next[RoleSlot(t)] == null).ToArray();
                    if (available.Length == 0)
                        throw new InvalidDataException("A starter reroll pool has no template for an unfilled MOBA role.");
                    LegacyStarterRules.Template template = Pick(gameRandom, available);
                    int slot = RoleSlot(template);
                    next[slot] = Draw(template, current[slot].PlayerIdentity);
                }
                return Array.AsReadOnly(next);
            });
        }

        private Starter Draw(LegacyStarterRules.Template template, Identity? existing)
        {
            // The original uses Unity for ability rolls, a per-member System.Random for age and fans,
            // and the game System.Random for names and portraits.
            UnityRandom.Range(30, 90); // The old method draws the free-agent timer before rolling abilities.
            var memberRandom = new Random(gameRandom.Next());
            int positionIndex = UnityRandom.Range(0, template.Positions.Length);
            LegacyStarterRules.Position position = template.Positions[positionIndex];
            float baseAbility = UnityRandom.Range(template.Ability.Min, template.Ability.Max);
            var abilities = new float[position.Weights.Length];
            float sum = 0;
            for (int i = 0; i < abilities.Length; i++)
            {
                abilities[i] = Math.Min(100f, baseAbility * position.Weights[i] * UnityRandom.Range(0.9f, 1f));
                sum += abilities[i];
            }
            int potential = (int)UnityRandom.Range(Math.Max(sum / abilities.Length, template.Potential.Min),
                template.Potential.Max) * abilities.Length;
            float body = UnityRandom.Range(template.BodyEndurance.Min, template.BodyEndurance.Max);
            float mental = UnityRandom.Range(template.MentalEndurance.Min, template.MentalEndurance.Max);

            Identity identity = existing ?? DrawIdentity(memberRandom, template.Age);
            int fans = Next(memberRandom, template.Fans[0], template.Fans[1]);
            Growth growth = template.Growth.Roll(memberRandom, position.Roles, potential, abilities.Length);
            Specialization development = template.Development.Roll(memberRandom, positionIndex,
                LegacyOpeningConfig.StartDate.Year - identity.BirthDate.Year, abilities.Length);
            if (!existing.HasValue)
            {
                // EMGame.InitPlayerCompetitionData calls InitNation after the original member is generated.
                string region = rules.PlayerRegions[UnityRandom.Range(0, rules.PlayerRegions.Length)];
                identity = new Identity(identity.FirstName, identity.LastName, identity.Nickname, identity.Figure,
                    config.Nation, region, identity.BirthDate);
            }
            return new Starter(identity, template.Id, position.Roles, abilities, potential, fans, body, mental, growth, development);
        }

        private Identity DrawIdentity(Random random, int[] age)
        {
            int year = LegacyOpeningConfig.StartDate.Year - Next(random, age[0], age[1] + 1);
            int month = Next(random, 1, 13);
            int day = Next(random, 1, DateTime.DaysInMonth(year, month) + 1);
            var (nation, regions) = Pick(random, rules.DivisionNations);
            string region = Pick(random, regions);
            string first = Pick(gameRandom, config.FirstNames);
            string last = Pick(gameRandom, config.LastNames);
            string name = Pick(gameRandom, config.Nicknames);
            int head = Next(gameRandom, 1, 7);
            int hair = Next(gameRandom, 1, 7);
            int glass = Next(gameRandom, 0, 4) == 0 ? Next(gameRandom, 1, 4) : 0;
            int beard = Next(gameRandom, 0, 5);
            int eyebrow = Next(gameRandom, 1, 5);
            int eyes = Next(gameRandom, 1, 7);
            string figure = FormattableString.Invariant(
                $"head{head}_hair{hair}_glass{glass}_bread{beard}_eyebrow{eyebrow}_eyes{eyes}");
            return new Identity(first, last, name, figure, nation, region, new DateTime(year, month, day));
        }

        private T WithUnityRandom<T>(Func<T> action)
        {
            UnityRandom.State previous = UnityRandom.state;
            UnityRandom.state = abilityRandom;
            try
            {
                return action();
            }
            finally
            {
                abilityRandom = UnityRandom.state;
                UnityRandom.state = previous;
            }
        }

        private static int RoleSlot(LegacyStarterRules.Template template)
        {
            int slot = Array.IndexOf(MobaSlots, template.Positions[0].Roles[0]);
            return slot >= 0 ? slot : throw new InvalidDataException($"Template {template.Id} has no MOBA starter role.");
        }

        internal static int Next(Random random, int min, int max) => min == max ? min : min + random.Next() % (max - min);

        internal static T Pick<T>(Random random, IReadOnlyList<T> values) => values[Next(random, 0, values.Count)];
    }
}
