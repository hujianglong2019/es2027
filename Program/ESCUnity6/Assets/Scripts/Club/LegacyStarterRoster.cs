using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityRandom = UnityEngine.Random;

namespace ESportsClub.Club
{
    // Generates the opening members, not a complete EMTeamMember or save model.
    public sealed class LegacyStarterRoster
    {
        public readonly struct Identity
        {
            public readonly string FirstName, LastName, Nickname, Name, Figure, CustomFigure, Nation, Region;
            public readonly DateTime BirthDate;

            internal Identity(string firstName, string lastName, string nickname, string figure, string nation,
                string region, DateTime birthDate)
                : this(firstName, lastName, nickname, lastName + " " + firstName, figure, "", nation, region, birthDate)
            {
            }

            internal Identity(string firstName, string lastName, string nickname, string name, string figure,
                string customFigure, string nation, string region, DateTime birthDate)
            {
                FirstName = firstName;
                LastName = lastName;
                Nickname = nickname;
                Name = name;
                Figure = figure;
                CustomFigure = customFigure;
                Nation = nation;
                Region = region;
                BirthDate = birthDate;
            }

            internal Identity WithLocation(string nation, string region) =>
                new(FirstName, LastName, Nickname, Name, Figure, CustomFigure, nation, region, BirthDate);

            internal Identity WithName(string name) =>
                new(FirstName, LastName, Nickname, name, Figure, CustomFigure, Nation, Region, BirthDate);

            internal Identity WithEdits(LegacyOpeningLeague.PlayerEdit edit) =>
                new(edit.FirstName, edit.LastName, edit.Nickname, edit.LastName + " " + edit.FirstName,
                    Figure, edit.CustomFigure, edit.Nation, Region, BirthDate);
        }

        public sealed class Starter
        {
            public readonly Identity PlayerIdentity;
            public readonly int TemplateId, Potential, Fans, Endurance;
            public readonly float BodyEndurance, MentalEndurance;
            public readonly IReadOnlyList<string> Positions;
            public readonly IReadOnlyList<float> Abilities;
            public readonly Growth Growth;
            public readonly Specialization Development;

            internal Starter(Identity identity, int templateId, string[] positions, float[] abilities,
                int potential, int fans, float bodyEndurance, float mentalEndurance, Growth growth, Specialization development)
                : this(identity, templateId, Array.AsReadOnly(positions), Array.AsReadOnly(abilities),
                    potential, fans, bodyEndurance, mentalEndurance, growth, development, growth.Endurance)
            {
            }

            private Starter(Identity identity, int templateId, IReadOnlyList<string> positions, IReadOnlyList<float> abilities,
                int potential, int fans, float bodyEndurance, float mentalEndurance, Growth growth, Specialization development,
                int endurance)
            {
                PlayerIdentity = identity;
                TemplateId = templateId;
                Positions = positions;
                Abilities = abilities;
                Potential = potential;
                Fans = fans;
                Endurance = endurance;
                BodyEndurance = bodyEndurance;
                MentalEndurance = mentalEndurance;
                Growth = growth;
                Development = development;
            }

            internal Starter AssignClubNation(string nation, string region) =>
                WithIdentity(PlayerIdentity.WithLocation(nation, region));

            internal Starter WithIdentity(Identity identity) =>
                new(identity, TemplateId, Positions, Abilities,
                    Potential, Fans, BodyEndurance, MentalEndurance, Growth, Development, Endurance);

            internal Starter WithPotential(int potential) =>
            new(PlayerIdentity, TemplateId, Positions, Abilities,
                potential, Fans, BodyEndurance, MentalEndurance, Growth, Development, Endurance);

        internal Starter WithTraining(IReadOnlyList<float> abilities, int endurance) =>
                new(PlayerIdentity, TemplateId, Positions, abilities,
                    Potential, Fans, BodyEndurance, MentalEndurance, Growth, Development, endurance);

            internal Starter WithSpecialization(Specialization development) =>
                new(PlayerIdentity, TemplateId, Positions, Abilities,
                    Potential, Fans, BodyEndurance, MentalEndurance, Growth, development, Endurance);

            internal float GetOverallRating(float magnification) => GetOverallAbility() / Abilities.Count * magnification;

            internal float GetOverallAbility()
            {
                float sum = 0;
                foreach (float ability in Abilities)
                    sum += ability;
                return sum;
            }

            internal float GetPotentialRating(float magnification) => (float)Potential / Abilities.Count * magnification;
        }

        public readonly struct HeroSkill
        {
            public readonly string Type, Character;
            public readonly int Stars, EffectId, HeroId, HiddenUses;

            internal HeroSkill(string type, int stars, int effectId, int heroId, string character, int hiddenUses = 0)
            {
                Type = type;
                Stars = stars;
                EffectId = effectId;
                HeroId = heroId;
                Character = character;
                HiddenUses = hiddenUses;
            }

            // EMTeamMember.MemberSkill.HideProbability, before the current game is settled.
            internal int HidePercent => HiddenUses >= 5 ? 100 : HiddenUses >= 3 ? 80 : HiddenUses > 0 ? 50 : 0;

            internal HeroSkill WithHiddenUses(int hiddenUses) => new(Type, Stars, EffectId, HeroId, Character, hiddenUses);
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

        internal static readonly string[] MobaSlots = { "Top", "Jungle", "Mid", "Adc", "Support" };
        internal static readonly string[] FpsSlots = { "EntryFragger", "Support", "Lurker", "IGL", "Sniper" };
        private IReadOnlyList<string> RoleSlots => config.GameType == LegacyOpeningConfig.Game.FPS ? FpsSlots : MobaSlots;
        private readonly LegacyOpeningConfig config;
        private readonly LegacyStarterRules rules;
        private readonly Random gameRandom;
        private UnityRandom.State abilityRandom;

        public LegacyStarterRoster(LegacyOpeningConfig config, int gameSeed, int unitySeed)
        {
            this.config = config ?? throw new ArgumentNullException(nameof(config));
            rules = config.StarterRules ?? throw new NotSupportedException(
                "Starter generation requires a migrated league configuration.");
            gameRandom = new Random(gameSeed);
            UnityRandom.State previous = UnityRandom.state;
            UnityRandom.InitState(unitySeed);
            abilityRandom = UnityRandom.state;
            UnityRandom.state = previous;
        }

        public IReadOnlyList<Starter> CreateInitial() => WithUnityRandom(() =>
            Array.AsReadOnly(rules.Initial.Select(t => Draw(t, null)
                .AssignClubNation(config.Nation, DrawRegion(rules.PlayerRegions))).ToArray()));

        public IReadOnlyList<Starter> CreateTeamInitDraft() => Reroll(CreateInitial());

        public IReadOnlyList<Starter> Reroll(IReadOnlyList<Starter> current)
        {
            if (current == null)
                throw new ArgumentNullException(nameof(current));
            if (current.Count != RoleSlots.Count || current.Any(starter => starter == null))
                throw new ArgumentException("The original opening reroll requires five existing starters.", nameof(current));
            return WithUnityRandom(() =>
            {
                var next = new Starter[RoleSlots.Count];
                var scheme = Pick(gameRandom, rules.Schemes);
                foreach (var pool in scheme)
                {
                    var available = pool.Where(t => next[RoleSlot(t)] == null).ToArray();
                    if (available.Length == 0)
                        throw new InvalidDataException("A starter reroll pool has no template for an unfilled role.");
                    LegacyStarterRules.Template template = Pick(gameRandom, available);
                    int slot = RoleSlot(template);
                    next[slot] = Draw(template, current[slot].PlayerIdentity);
                }
                return Array.AsReadOnly(next);
            });
        }

        internal (Starter Member, LegacyOpeningContracts.Terms Contract)[][] CreateAiRosters() => WithUnityRandom(() =>
        {
            var sizes = config.ClubSlots.Select(slot => UnityRandom.Range(slot.MinRosterSize, slot.MaxRosterSizeExclusive)).ToArray();
            var teams = new (Starter, LegacyOpeningContracts.Terms)[sizes.Length][];
            for (int i = 0; i < sizes.Length; i++)
            {
                var templates = rules.LeagueTeams[i];
                Starter[] members = Enumerable.Range(0, sizes[i])
                    .Select(index => Draw(templates[Math.Min(index, templates.Length - 1)], null)).ToArray();
                teams[i] = members.Select(member =>
                    (member, config.Contracts.CreateAi(member, LegacyOpeningConfig.StartDate))).ToArray();
            }

            // EMGame.InitGameData assigns each existing member its club's nation after generating teams.
            for (int i = 0; i < teams.Length; i++)
                for (int j = 0; j < teams[i].Length; j++)
                    teams[i][j].Item1 = teams[i][j].Item1.AssignClubNation(config.ClubSlots[i].Nation,
                        DrawRegion(rules.LeagueClubRegions[i]));
            return teams;
        });

        internal (Starter Player, LegacyOpeningContracts.Terms Contract) CreateTransferReplacement(
            Starter outgoing, string nation, DateTime day) => WithUnityRandom(() =>
        {
            var template = rules.GetTemplate(outgoing.TemplateId);
            var regions = rules.DivisionNations.First(row => row.Nation == nation).Regions;
            var player = Draw(template, null).AssignClubNation(nation, DrawRegion(regions));
            return (player, config.Contracts.CreateAi(player, day));
        });

        internal (Starter Player, LegacyOpeningContracts.Terms Contract) CreateAuctionReplacement(int originalSlotId, string nation, DateTime day) =>
            WithUnityRandom(() =>
            {
                int club = config.ClubSlots.Select((slot, index) => (slot, index)).Single(item => item.slot.ClubId == originalSlotId).index;
                var templates = rules.LeagueTeams[club];
                var player = Draw(templates[UnityRandom.Range(0, templates.Length)], null, null, out _, day.Year)
                    .AssignClubNation(nation, DrawRegion(rules.LeagueClubRegions[club]));
                return (player, config.Contracts.CreateAi(player, day));
            });

        internal (Starter Player, LegacyOpeningContracts.Terms Contract) CreateClosingReplacement(int originalSlotId, DateTime day) =>
            WithUnityRandom(() =>
            {
                int club = config.ClubSlots.Select((slot, index) => (slot, index)).Single(item => item.slot.ClubId == originalSlotId).index;
                var templates = rules.LeagueTeams[club];
                var player = Draw(Pick(gameRandom, templates), null, null, out _, day.Year);
                return (player, config.Contracts.CreateAi(player, day));
            });

        internal (Starter Player, LegacyOpeningContracts.Terms Contract) CreateRetirementReplacement(
            Starter outgoing, DateTime day) => WithUnityRandom(() =>
        {
            var template = rules.GetTemplate(outgoing.TemplateId);
            var player = Draw(template, null, null, out _, day.Year);
            return (player, config.Contracts.CreateAi(player, day));
        });

        internal (Starter Player, int Lifetime) CreateRetirementYouth(int templateId, DateTime day) => WithUnityRandom(() =>
        {
            var player = Draw(rules.GetTemplate(templateId), null, null, out int lifetime, day.Year);
            return (player, lifetime);
        });

        private static string DrawRegion(string[] regions) => regions[UnityRandom.Range(0, regions.Length)];

        internal float DrawTeammatePersonality(float captain)
        {
            float value = captain + (-18f + (float)gameRandom.NextDouble() * 36f);
            if (value > 150f)
                value -= 150f;
            if (value < 0f)
                value += 150f;
            return value;
        }

        internal (LegacyOpeningStaff[] Coaches, LegacyOpeningStaff[] Observers) CreateStaffPools() =>
            config.Staff.Generate(gameRandom);

        internal LegacyOpeningStaff DrawStaff(IReadOnlyList<LegacyOpeningStaff> candidates) => Pick(gameRandom, candidates);

        internal (int First, int Second) DrawFriendlyOpponents(IReadOnlyList<int> candidates)
        {
            // The original passes Count - 1 to Unity's exclusive integer upper bound.
            int limit = candidates.Count - 1;
            if (limit < 2)
                throw new InvalidOperationException("The original friendly draw requires at least two eligible opponents before the last entry.");
            return WithUnityRandom(() =>
            {
                int first = UnityRandom.Range(0, limit);
                int second;
                do
                    second = UnityRandom.Range(0, limit);
                while (second == first);
                return (candidates[first], candidates[second]);
            });
        }

        internal (string Badge, string Region)[] CreateLeagueClubIdentity() => WithUnityRandom(() =>
            config.ClubSlots.Select((slot, index) =>
            {
                string badge = string.IsNullOrEmpty(slot.BadgeFigure) ? DrawClubBadge() : slot.BadgeFigure;
                string region = string.IsNullOrEmpty(slot.Region) ? DrawRegion(rules.LeagueClubRegions[index]) : slot.Region;
                return (badge, region);
            }).ToArray());

        private string DrawClubBadge()
        {
            int primary = UnityRandom.Range(0, rules.BadgeColors);
            int secondary = 0, mark = 0;
            switch (primary % 17)
            {
                case 0:
                    secondary = UnityRandom.Range(0, 17);
                    mark = UnityRandom.Range(34, 51);
                    break;
                case 1:
                    secondary = UnityRandom.Range(0, 34);
                    mark = UnityRandom.Range(34, 51);
                    break;
                case 3:
                    secondary = UnityRandom.Range(34, 51);
                    mark = UnityRandom.Range(0, 34);
                    break;
                case 4:
                    secondary = UnityRandom.Range(34, 51);
                    mark = UnityRandom.Range(0, 17);
                    break;
            }
            int shape = UnityRandom.Range(1, rules.BadgeShapes + 1);
            int pattern = UnityRandom.Range(1, rules.BadgePatterns + 1);
            int logo = UnityRandom.Range(1, rules.BadgeLogos + 1);
            return FormattableString.Invariant($"{shape}_{pattern}_{primary}_{secondary}_{logo}_{mark}");
        }

        internal (Starter Player, int Lifetime) CreateFreeAgent() => WithUnityRandom(() =>
        {
            var nations = Pick(gameRandom, rules.FreeAgentDivisions);
            _ = gameRandom.NextDouble(); // Original template-weight roll, even with the one special template.
            var member = Draw(rules.FreeAgent, null, nations, out int lifetime);
            return (member, lifetime);
        });

        private Starter Draw(LegacyStarterRules.Template template, Identity? existing) =>
            Draw(template, existing, null, out _);

        private Starter Draw(LegacyStarterRules.Template template, Identity? existing,
            LegacyStarterRules.FreeAgentNation[] freeNations, out int lifetime, int? generationYear = null)
        {
            int year = generationYear ?? LegacyOpeningConfig.StartDate.Year;
            // The original uses Unity for ability rolls, a per-member System.Random for age and fans,
            // and the game System.Random for names and portraits.
            lifetime = UnityRandom.Range(30, 90);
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

            Identity identity = existing ?? DrawIdentity(memberRandom, template.Age, freeNations, year);
            int fans = Next(memberRandom, template.Fans[0], template.Fans[1]);
            Growth growth = template.Growth.Roll(memberRandom, position.Roles, potential, abilities.Length);
            Specialization development = template.Development.Roll(memberRandom, positionIndex,
                year - identity.BirthDate.Year, abilities.Length);
            return new Starter(identity, template.Id, position.Roles, abilities, potential, fans, body, mental, growth, development);
        }

        private Identity DrawIdentity(Random random, int[] age, LegacyStarterRules.FreeAgentNation[] freeNations, int generationYear)
        {
            int year = generationYear - Next(random, age[0], age[1] + 1);
            int month = Next(random, 1, 13);
            int day = Next(random, 1, DateTime.DaysInMonth(year, month) + 1);
            string nation;
            string region;
            string first;
            string last;
            if (freeNations == null)
            {
                var home = Pick(random, rules.DivisionNations);
                nation = home.Nation;
                region = Pick(random, home.Regions);
                first = Pick(gameRandom, home.FirstNames);
                last = Pick(gameRandom, home.LastNames);
            }
            else
            {
                var free = Pick(random, freeNations);
                nation = free.Nation;
                region = Pick(random, free.Regions);
                first = Pick(gameRandom, free.FirstNames);
                last = Pick(gameRandom, free.LastNames);
            }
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

        private int RoleSlot(LegacyStarterRules.Template template)
        {
            string[] positions = config.GameType == LegacyOpeningConfig.Game.FPS ? FpsSlots : MobaSlots;
            int slot = Array.IndexOf(positions, template.Positions[0].Roles[0]);
            return slot >= 0 ? slot : throw new InvalidDataException($"Template {template.Id} has no starting role for {config.GameType}.");
        }

        internal static int Next(Random random, int min, int max) => min == max ? min : min + random.Next() % (max - min);

        internal static T Pick<T>(Random random, IReadOnlyList<T> values) => values[Next(random, 0, values.Count)];
    }
}
