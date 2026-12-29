using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;

namespace ESportsClub.Club
{
    internal sealed class LegacyStarterRules
    {
        // Merge the original LuaManager.GetNations lists without changing the order
        // within any of the 5 MOBA or 4 FPS divisions. Iterating XLua string keys
        // directly gives a different country for the same saved seed on every launch.
        private static readonly string[] NationDrawOrder =
            ("CAN CRO MGL USA SVK RSA ESP JPN ROU HKG UK IDN UKR URU FIN KAZ CZE VIE ITA UAE " +
             "GER AUS BEL CHN TUN GRE TPE AFG NED BRA NOR THA FRA KOR IRE SIN SWE CHI SUI COL " +
             "RUS PRK AUT JOR ISR IND BIH NZL DEN ARG HUN PER TUR MEX BLR KSA POL PHI POR EGY").Split(' ');

        internal sealed class Position
        {
            public string[] Roles;
            public float[] Weights;
        }

        internal sealed class Template
        {
            public int Id;
            public int[] Age, Fans;
            public Position[] Positions;
            public (float Min, float Max) Ability, Potential, BodyEndurance, MentalEndurance;
            public LegacyStarterGrowthRules Growth;
            public LegacyStarterDevelopmentRules Development;
        }

        internal readonly struct FreeAgentNation
        {
            internal readonly string Nation;
            internal readonly string[] Regions, FirstNames, LastNames;

            internal FreeAgentNation(string nation, string[] regions, string[] firstNames, string[] lastNames)
            {
                Nation = nation;
                Regions = regions;
                FirstNames = firstNames;
                LastNames = lastNames;
            }
        }

        private readonly Dictionary<int, Template> templates = new();

        internal readonly Template FreeAgent;

        internal bool HasTemplate(int id) => templates.ContainsKey(id);
        internal Template GetTemplate(int id) => templates[id];
        internal readonly FreeAgentNation[][] FreeAgentDivisions;
        public readonly Template[] Initial;
        public readonly Template[][] LeagueTeams;
        public readonly Template[][][] Schemes;
        public readonly FreeAgentNation[] DivisionNations;
        public readonly string[][] LeagueClubRegions;
        public readonly string[] PlayerRegions;
        public readonly LegacyStarterGrowthRules.Catalog Growth;
        public readonly LegacyStarterDevelopmentRules.Catalog Development;
        public readonly int BadgeShapes, BadgePatterns, BadgeLogos, BadgeColors;

        public LegacyStarterRules(LegacyOpeningConfig config, LuaTable nations, LuaTable badge, LuaTable rerolls, LuaTable members,
            LuaTable positions, LuaTable abilities, Dictionary<int, string> abilityKeys,
            LegacyStarterGrowthRules.Catalog growth, LegacyStarterDevelopmentRules.Catalog development, LuaTable memberScope,
            LuaTable names, bool requirePlayerRerollSchemes)
        {
            Growth = growth;
            Development = development;
            BadgeShapes = Integer(badge, "shapeCount", "CfgClubIcon");
            BadgePatterns = Integer(badge, "textureCount", "CfgClubIcon");
            BadgeLogos = Integer(badge, "logoCount", "CfgClubIcon");
            using var colors = Table(badge, "color", "CfgClubIcon");
            BadgeColors = colors.Length;
            if (BadgeShapes <= 0 || BadgePatterns <= 0 || BadgeLogos <= 0 || BadgeColors < 3 * 17)
                throw new InvalidDataException("CfgClubIcon has incomplete original icon distributions.");
            Template LoadTemplate(int id)
            {
                if (!templates.TryGetValue(id, out Template template))
                {
                    template = ReadTemplate(id, members, positions, abilities, abilityKeys, growth, development, config.GameType);
                    templates.Add(id, template);
                }
                return template;
            }

            if (config.ClubSlots.Any(slot => slot.FixedMemberIds.Count != 0 ||
                slot.MinRosterSize < 5 || slot.RandomMembers.Count == 0))
                throw new NotSupportedException("Opening team generation requires at least five random slots and no fixed members.");
            LeagueTeams = config.ClubSlots.Select(slot => slot.RandomMembers.Select(t => LoadTemplate(t.Id)).ToArray()).ToArray();
            Template[] original = LeagueTeams[config.PlayerSlotIndex];
            Initial = Enumerable.Range(0, 5).Select(index => original[Math.Min(index, original.Length - 1)]).ToArray();

            var schemes = new List<Template[][]>();
            rerolls.ForEach<int, LuaTable>((id, row) =>
            {
                using (row)
                {
                    string context = $"CfgPlayerMemberRandom[{id}]";
                    if (row.Get<string>("game") != config.GameType.ToString() ||
                        row.Get<string>("division") != config.Division || Integer(row, "leagueLevel", context) != config.Level)
                        return;
                    var pools = new Template[5][];
                    for (int i = 0; i < pools.Length; i++)
                    {
                        pools[i] = Integers(row, $"member{i + 1}", context).Select(LoadTemplate).ToArray();
                        if (pools[i].Length == 0 || pools[i].Any(t => t.Positions.Any(p =>
                            p.Roles.Length != 1 || p.Roles[0] != t.Positions[0].Roles[0])))
                            throw new InvalidDataException($"{context} requires nonempty starter pools with a consistent role per template.");
                    }
                    schemes.Add(pools);
                }
            });
            // The original creates AI rosters from CfgTeamRandom even where no player reroll is configured.
            if (requirePlayerRerollSchemes && schemes.Count == 0)
                throw new InvalidDataException($"No CfgPlayerMemberRandom schemes for league {config.LeagueId}.");
            Schemes = schemes.ToArray();

            using var freeRows = Table(memberScope, "CfgFreeMemberRandom", "CfgTeamMember.lua");
            var specialTemplates = new List<int>();
            freeRows.ForEach<int, LuaTable>((_, row) =>
            {
                using (row)
                    if (row.Get<string>("game") == config.GameType.ToString() && row.Get<int>("leagueLevel") == 0 && row.Get<float>("weight") > 0f)
                        specialTemplates.Add(row.Get<int>("dataRandomId"));
            });
            if (specialTemplates.Count != 1)
                throw new InvalidDataException($"Expected one original {config.GameType} special free-agent template.");
            FreeAgent = LoadTemplate(specialTemplates[0]);
            if (config.Scouting != null)
                foreach (int id in config.Scouting.SeekTemplateIds)
                    LoadTemplate(id);

            var freeDivisions = config.GameType == Game.FPS ? new[] { "AFME", "NASA", "AS", "EU" } : new[] { "WC", "EU", "NA" };
            var freeNations = freeDivisions.Select(_ => new List<FreeAgentNation>()).ToArray();
            var divisionNations = new List<FreeAgentNation>();
            var regionsByNation = new Dictionary<string, string[]>(StringComparer.Ordinal);
            string[] playerRegions = null;
            foreach (string key in NationDrawOrder)
            {
                using var row = nations.Get<LuaTable>(key) ?? throw new InvalidDataException($"Missing CfgNation[{key}].");
                string division = row.Get<string>(config.GameType == Game.FPS ? "divisionFps" : "divisionMoba");
                string[] entries = row.Get<string>("region")?.Split(',');
                int free = Array.IndexOf(freeDivisions, division);
                if (entries == null || entries.Length == 0 || entries.Any(string.IsNullOrWhiteSpace))
                    continue;
                regionsByNation.Add(key, entries);
                if (free < 0 && division != config.Division)
                    continue;
                var (first, last) = ReadNationalNames(names, key);
                var pool = new FreeAgentNation(key, entries, first, last);
                if (free >= 0)
                    freeNations[free].Add(pool);
                if (division != config.Division)
                    continue;
                divisionNations.Add(pool);
                if (key == config.Nation)
                    playerRegions = entries;
            }
            if (freeNations.Any(div => div.Count == 0))
                throw new InvalidDataException($"An original {config.GameType} free-agent division has no countries.");
            FreeAgentDivisions = freeNations.Select(div => div.ToArray()).ToArray();
            PlayerRegions = playerRegions ?? throw new InvalidDataException($"No regions for '{config.Nation}'.");
            DivisionNations = divisionNations.ToArray();
            LeagueClubRegions = config.ClubSlots.Select(slot => regionsByNation.TryGetValue(slot.Nation, out string[] regions)
                ? regions : throw new InvalidDataException($"No opening regions for club {slot.ClubId} ({slot.Nation}).")).ToArray();
        }

        private static Template ReadTemplate(int id, LuaTable members, LuaTable positions, LuaTable abilities,
            Dictionary<int, string> abilityKeys, LegacyStarterGrowthRules.Catalog growth,
            LegacyStarterDevelopmentRules.Catalog development, Game game)
        {
            string context = $"CfgTeamMemberRandom[{id}]";
            using var member = Table(members, id, "CfgTeamMemberRandom");
            using var nation = Table(member, "nation", context);
            using var region = Table(member, "region", context);
            if (nation.Length != 0 || region.Length != 0)
                throw new NotSupportedException($"{context} overrides the division nationality or regions.");
            int abilityId = Integer(member, "abilityLevel", context);
            if (Integer(member, "id", context) != id || !abilityKeys.TryGetValue(abilityId, out string abilityKey))
                throw new InvalidDataException($"{context} has an invalid ID or ability level.");
            using var band = Table(abilities, abilityKey, "CfgTeamMemberCommon");
            string bandContext = $"CfgTeamMemberCommon[{abilityId}]";
            using var positionIds = Table(member, "position", context);
            if (positionIds.Length == 0)
                throw new InvalidDataException($"{context} has no position pools.");
            var choices = new Position[positionIds.Length];
            for (int i = 0; i < choices.Length; i++)
            {
                string key = positionIds.Get<int, string>(i + 1);
                if (string.IsNullOrEmpty(key))
                    throw new InvalidDataException($"{context} has an invalid position at slot {i + 1}.");
                using var position = Table(positions, key, "CfgGamePositionRandom");
                string positionContext = $"CfgGamePositionRandom[{key}]";
                using var roles = Table(position, "position", positionContext);
                var roleNames = Enumerable.Range(1, roles.Length).Select(roles.Get<int, string>).ToArray();
                if (roleNames.Length == 0 || roleNames.Any(string.IsNullOrEmpty))
                    throw new InvalidDataException($"{positionContext} has no roles.");
                choices[i] = new Position
                {
                    Roles = roleNames,
                    Weights = Enumerable.Range(1, 5).Select(stat => Nonnegative(position, "a" + stat, positionContext)).ToArray()
                };
            }
            return new Template
            {
                Id = id,
                Age = Range(member, "age", context),
                Fans = Range(member, "fans", context),
                Positions = choices,
                Ability = Band(band, "ability", bandContext),
                Potential = Band(band, "potential", bandContext),
                BodyEndurance = Band(band, "bodyEndurance", bandContext),
                MentalEndurance = Band(band, "mentalEndurance", bandContext),
                Growth = growth.Read(member, context),
                Development = development.Read(member, context, choices.Length, game == Game.FPS)
            };
        }

        private static (float Min, float Max) Band(LuaTable row, string field, string context)
        {
            float min = Nonnegative(row, field + "Min", context);
            float max = Nonnegative(row, field + "Max", context);
            if (min > max)
                throw new InvalidDataException($"{context}.{field} has an inverted range.");
            return (min, max);
        }

        private static float Nonnegative(LuaTable row, string key, string context)
        {
            double number = Number(row, key, context);
            return number >= 0 && number <= float.MaxValue ? (float)number
                : throw new InvalidDataException($"{context}.{key} must be a nonnegative float.");
        }
    }
}
