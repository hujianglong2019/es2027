using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningConfig
    {
        public enum Game { FPS, MOBA }
        public enum Finance { Poor, Normal, Rich }

        public readonly struct MemberTemplate
        {
            public readonly int Id, AbilityLevel, MinAge, MaxAge;
            public readonly IReadOnlyList<string> Positions;

            internal MemberTemplate(int id, int abilityLevel, int minAge, int maxAge, string[] positions)
            {
                Id = id;
                AbilityLevel = abilityLevel;
                MinAge = minAge;
                MaxAge = maxAge;
                Positions = Array.AsReadOnly(positions);
            }
        }

        public readonly struct ClubSlot
        {
            public readonly int ClubId, TeamTemplateId, MinRosterSize, MaxRosterSizeExclusive;
            public readonly string Name, Nation, Region, BadgeFigure, Founded;
            public readonly IReadOnlyList<int> FixedMemberIds;
            public readonly IReadOnlyList<MemberTemplate> RandomMembers;

            internal ClubSlot(int clubId, string name, string nation, string region, string badgeFigure, string founded,
                int teamTemplateId, int[] count, int[] fixedMembers,
                MemberTemplate[] randomMembers)
            {
                ClubId = clubId;
                Name = name;
                Nation = nation;
                Region = region;
                BadgeFigure = badgeFigure;
                Founded = founded;
                TeamTemplateId = teamTemplateId;
                MinRosterSize = count[0];
                MaxRosterSizeExclusive = count[1];
                FixedMemberIds = Array.AsReadOnly(fixedMembers);
                RandomMembers = Array.AsReadOnly(randomMembers);
            }
        }

        public sealed class LeagueOption
        {
            public readonly int Id, Level, ClubCount;
            public readonly string NameKey, NameChinese, RuleKey, Icon, Abbreviation;
            public string DisplayName => LegacyMobaEnglish.Resolve(NameKey, NameChinese);
            public readonly long TotalPrize, ChampionPrize;
            private readonly long[] rankPrizes;
            public readonly DateTime SeasonStart, SeasonEnd;

            internal LeagueOption(int id, int level, LuaTable row)
            {
                string context = $"CfgCompetition[{id}]";
                Id = id;
                Level = level;
                ClubCount = Integer(row, "teamCount", context);
                NameKey = row.Get<string>("name");
                NameChinese = row.Get<string>("nameCN");
                RuleKey = row.Get<string>("descriptionRule");
                Icon = row.Get<string>("icon");
                Abbreviation = row.Get<string>("abbreviation");
                int prize = Integer(row, "bonus", context);
                using var rates = Table(row, "bonusRate", context);
                var bonusRates = Enumerable.Range(1, rates.Length)
                    .Select(rank => Number(rates, rank, $"{context}.bonusRate")).ToArray();
                using var start = Table(row, "startDay", context);
                using var end = Table(row, "endDay", context);
                int startDay = Integer(start, 1, $"{context}.startDay"), endDay = Integer(end, 1, $"{context}.endDay");
                if (ClubCount < 2 || new[] { NameKey, NameChinese, RuleKey, Icon, Abbreviation }.Any(string.IsNullOrWhiteSpace) ||
                    prize < 0 || bonusRates.Length == 0 || bonusRates.Any(rate => rate < 0 || rate > 1) ||
                    startDay < 1 || endDay < startDay || endDay > 365)
                    throw new InvalidDataException($"{context} has invalid league selection details.");
                TotalPrize = prize;
                ChampionPrize = (long)((float)prize * (float)bonusRates[0]);
                rankPrizes = bonusRates.Select(rate => Convert.ToInt64((float)prize * (float)rate)).ToArray();
                var yearStart = new DateTime(StartDate.Year, 1, 1);
                SeasonStart = yearStart.AddDays(startDay - 1);
                SeasonEnd = yearStart.AddDays(endDay - 1);
            }

            internal long RankPrize(int rank) => rank >= 1 && rank <= rankPrizes.Length ? rankPrizes[rank - 1] : 0;
        }

        private const string ResourcePath = "Configuration/LegacyOpening/";
        private const string LeagueKeyPrefix = "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME";
        private static readonly Lazy<Dictionary<int, (string Key, string Chinese, string Icon)>> SavedLeagues = new(() =>
        {
            var names = new Dictionary<int, (string, string, string)>();
            using var lua = new LuaEnv();
            using var scope = LuaConfigLoader.LoadScope(lua, Asset(ResourcePath + "CfgCompetition.lua"));
            using var leagues = Table(scope, "CfgCompetition", "CfgCompetition.lua");
            leagues.ForEach<int, LuaTable>((id, row) =>
            {
                using (row)
                {
                    var key = row.Get<string>("name");
                    if (key != null && key.StartsWith(LeagueKeyPrefix, StringComparison.Ordinal))
                        names[id] = (key, row.Get<string>("nameCN"), row.Get<string>("icon"));
                }
            });
            return names;
        });

        internal static string SavedCompetitionName(string name)
        {
            const string early = "word.cpname";
            if (string.IsNullOrEmpty(name))
                return "";
            string key = name.StartsWith(early, StringComparison.Ordinal)
                ? LeagueKeyPrefix + name.Substring(early.Length) : name;
            if (!key.StartsWith(LeagueKeyPrefix, StringComparison.Ordinal))
                return name;
            foreach (var league in SavedLeagues.Value.Values)
                if (league.Key == key)
                    return LegacyMobaEnglish.Resolve(key, league.Chinese);
            return LegacyTitleGameSettings.Localize("未识别的联赛", "Unknown league");
        }

        internal static (string Name, string Icon) SavedLeague(int id) =>
            id > 0 && SavedLeagues.Value.TryGetValue(id, out var league)
                ? (LegacyMobaEnglish.Resolve(league.Key, league.Chinese), league.Icon)
                : ("—", null);

        public static readonly DateTime StartDate = new(2017, 1, 19);

        public readonly int LeagueId, Level, PlayerSlotIndex, RegularLoops, MatchType;
        public readonly Game GameType;
        public readonly string Nation, Division, LeagueNameKey;
        public readonly long InitialFunds;
        public readonly int InitialCredit;
        internal Finance FinanceLevel { get; private set; }
        public readonly IReadOnlyList<ClubSlot> ClubSlots;
        public readonly IReadOnlyList<int> SeasonStartDays, RoundGaps;
        public readonly IReadOnlyList<string> Nicknames, FirstNames, LastNames;
        internal readonly IReadOnlyList<int> DirectPromotionRanks, PromotionPlayoffRanks;
        internal readonly int HigherLeagueId, RelegationMatchType;
        internal readonly string LeagueNameChinese, LeagueAbbreviation;
        internal string LeagueDisplayName => LegacyMobaEnglish.Resolve(LeagueNameKey, LeagueNameChinese);
        internal readonly IReadOnlyList<int> DirectRelegationRanks, RelegationPlayoffRanks, RelegationRoundGaps;
        internal IReadOnlyList<LeagueOption> LeagueOptions { get; private set; }
        internal LeagueOption Competition { get; private set; }
        internal IReadOnlyList<int> MarketLeagueIds { get; private set; }

        // The original Lua runtime iterated numeric keys differently. Keep its observed menu order
        // for both languages. Only registered competitions are shown, with new IDs at the end.
        private static readonly int[] FpsMarketOrder = { 13, 31, 11, 41, 23, 32, 24, 33, 14, 12, 21, 44, 43, 22, 34, 42 };
        private static readonly int[] MobaMarketOrder = { 234, 244, 213, 212, 215, 214, 241, 242, 211, 243, 223, 222, 225, 224, 245, 235, 233, 231, 221, 232 };
        internal int[] FinanceBreakUpLimits { get; private set; }
        internal (int Win, int Loss)[] MatchRevenues { get; private set; }
        internal LegacyStarterRules StarterRules { get; private set; }
        internal LegacyOpeningStaff.Catalog Staff { get; private set; }
        internal LegacyOpeningRetirementRules RetirementRules { get; private set; }
        internal LegacyOpeningMatchMedia MatchMedia { get; private set; }
        internal LegacyOpeningScouting.Rules Scouting { get; private set; }
        internal IReadOnlyDictionary<int, LegacyOpeningMobaTactics.Template> MobaTactics { get; private set; }
        internal IReadOnlyList<int> FriendlyOpponentClubIds { get; private set; }
        internal LegacyOpeningContractMarket.Rules ContractMarketRules { get; private set; }
        internal LegacyOpeningCupRewards.Catalog CupRewards { get; private set; }
        internal Dictionary<string, LegacyOpeningCupChampion.Rule> ChampionRules { get; private set; }
        internal IReadOnlyDictionary<int, LegacyOpeningCupDefinition> OpeningCups { get; private set; }
        public LegacyOpeningContracts Contracts { get; private set; }
        internal LegacyOpeningMobaMatchInput.Rules MobaMatchRules { get; private set; }

        private LegacyOpeningConfig(LuaTable league, Game game, string nation, string division, int level, int playerSlotIndex,
            (long Funds, int Credit) finance, ClubSlot[] slots, (string[] Nicknames, string[] First, string[] Last) names)
        {
            string context = $"CfgCompetition ({game}/{division}/{level})";
            LeagueId = Integer(league, "id", context);
            Level = level;
            GameType = game;
            Nation = nation;
            Division = division;
            LeagueNameKey = league.Get<string>("name");
            LeagueNameChinese = league.Get<string>("nameCN");
            LeagueAbbreviation = league.Get<string>("abbreviation");
            PlayerSlotIndex = playerSlotIndex;
            (InitialFunds, InitialCredit) = finance;
            ClubSlots = Array.AsReadOnly(slots);
            SeasonStartDays = Array.AsReadOnly(Integers(league, "startDay", context));
            RoundGaps = Array.AsReadOnly(Integers(league, "regularRoundDay", context));
            RegularLoops = Integer(league, "regularLoops", context);
            MatchType = Integer(league, "regularMatchType", context);
            HigherLeagueId = Integer(league, "nextId", context);
            bool hasRelegation = Integer(league, "relegationGame", context) == 1;
            RelegationMatchType = Integer(league, "relegationMatchType", context);
            DirectRelegationRanks = Array.AsReadOnly(hasRelegation ? Integers(league, "relegationTeam", context) : Array.Empty<int>());
            RelegationPlayoffRanks = Array.AsReadOnly(hasRelegation ? Integers(league, "relegationGameTeam", context) : Array.Empty<int>());
            RelegationRoundGaps = Array.AsReadOnly(hasRelegation ? Integers(league, "relegationGameRoundDay", context) : Array.Empty<int>());
            bool hasPromotion = Integer(league, "promotionGame", context) == 1;
            DirectPromotionRanks = Array.AsReadOnly(hasPromotion ? Integers(league, "promotionTeam", context) : Array.Empty<int>());
            PromotionPlayoffRanks = Array.AsReadOnly(hasPromotion ? Integers(league, "promotionGameTeam", context) : Array.Empty<int>());
            (Nicknames, FirstNames, LastNames) =
                (Array.AsReadOnly(names.Nicknames), Array.AsReadOnly(names.First), Array.AsReadOnly(names.Last));
            if (SeasonStartDays.Count == 0 || SeasonStartDays.Any(day => day < 1 || day > 366) ||
                RoundGaps.Count == 0 || RoundGaps.Any(gap => gap < 0) || RegularLoops < 1 || MatchType < 1 ||
                string.IsNullOrEmpty(LeagueNameKey))
                throw new InvalidDataException($"{context} has incomplete regular-season settings.");
        }

        public ClubSlot PlayerSlot => ClubSlots[PlayerSlotIndex];

        public static LegacyOpeningConfig Load(string nation, Game game, int level, Finance finance) =>
            Load(nation, game, level, finance, prepareAiLeague: false);

        internal static bool SupportsManagerOpening(Game game, string nation, string division) =>
            nation is not ("HKG" or "TPE") && game switch
        {
            Game.MOBA => division is "CN" or "KR" or "EU" or "NA" or "WC",
            Game.FPS => division is "AS" or "EU" or "NASA" or "AFME",
            _ => false
        };

        internal static LegacyOpeningConfig LoadPromotionLeague(LegacyOpeningConfig lower) =>
            Load(lower.Nation, lower.GameType, lower.Level + 1, Finance.Normal, prepareAiLeague: true);

        internal static LegacyOpeningConfig LoadCupOpponentLeague(string nation, int level, Game game = Game.MOBA) =>
            Load(nation, game, level, Finance.Normal, prepareAiLeague: true);

        private static LegacyOpeningConfig Load(string nation, Game game, int level, Finance finance, bool prepareAiLeague)
        {
            if (string.IsNullOrWhiteSpace(nation))
                throw new ArgumentException("A nation code is required.", nameof(nation));
            string divisionField = game switch
            {
                Game.FPS => "divisionFps",
                Game.MOBA => "divisionMoba",
                _ => throw new ArgumentOutOfRangeException(nameof(game))
            };
            string financeSuffix = finance switch
            {
                Finance.Poor => "Poor",
                Finance.Normal => "Normal",
                Finance.Rich => "Rich",
                _ => throw new ArgumentOutOfRangeException(nameof(finance))
            };
            if (level < 1)
                throw new ArgumentOutOfRangeException(nameof(level));

            using var lua = new LuaEnv();
            using var nations = LuaConfigLoader.LoadTable(lua, Asset("Configuration/LegacyCreateClub/nations.lua"), "CfgNation");
            using var nationRow = nations.Get<LuaTable>(nation)
                ?? throw new ArgumentException($"Unknown nation '{nation}' in CfgNation.", nameof(nation));
            string division = nationRow.Get<string>(divisionField);
            if (string.IsNullOrEmpty(division))
                throw new InvalidDataException($"CfgNation[{nation}] does not define '{divisionField}'.");

            using var common = LuaConfigLoader.LoadTable(lua, Asset("Configuration/Lua/global_params.lua"), "CfgCommon");
            using var pool = Table(common, "playerInitClubPool", "CfgCommon");
            int[] clubPool = Integers(pool, "value", "CfgCommon.playerInitClubPool");
            if (level > clubPool.Length)
                throw new ArgumentOutOfRangeException(nameof(level), level, "No opening club pool entry for this league level.");
            int playerSlot = clubPool[level - 1] - 1;
            using var funds = Table(common, "playerInitFinance" + financeSuffix, "CfgCommon");
            using var credit = Table(common, "playerInitFinanceCredit" + financeSuffix, "CfgCommon");
            var openingFinance = (Integer(funds, "value", "Starting funds"), Integer(credit, "value", "Starting credit"));

            using var competitionScope = LuaConfigLoader.LoadScope(lua, Asset(ResourcePath + "CfgCompetition.lua"));
            using var leagues = Table(competitionScope, "CfgCompetition", "CfgCompetition.lua");
            string gameCode = game.ToString();
            string leagueType = gameCode + "LEAGUE";
            var ids = new List<int>();
            var options = new List<LeagueOption>();
            var marketLeagues = new HashSet<int>();
            bool supportedOpening = (level == 2 || (!prepareAiLeague && level is 3 or 4)) &&
                SupportsManagerOpening(game, nation, division);
            leagues.ForEach<int, LuaTable>((id, row) =>
            {
                using (row)
                {
                    if (row.Get<string>("type") != leagueType)
                        return;
                    marketLeagues.Add(id);
                    if (row.Get<string>("division") != division)
                        return;
                    int rowLevel = Integer(row, "level", $"CfgCompetition[{id}]");
                    if (rowLevel == level)
                        ids.Add(id);
                    if (supportedOpening && rowLevel is >= 2 and <= 4)
                        options.Add(new LeagueOption(id, rowLevel, row));
                }
            });
            if (ids.Count == 0)
                throw new ArgumentException($"No {gameCode} level {level} league exists for {nation} ({division}).", nameof(level));
            if (ids.Count > 1)
                throw new InvalidDataException($"Multiple {gameCode} level {level} leagues exist for division '{division}'.");
            int leagueId = ids[0];
            string context = $"CfgCompetition[{leagueId}]";
            using var league = Table(leagues, leagueId, "CfgCompetition");
            if (Integer(league, "id", context) != leagueId || league.Get<string>("game") != gameCode)
                throw new InvalidDataException($"{context} has inconsistent ID or game fields.");

            int teamCount = Integer(league, "teamCount", context);
            int[] fixedClubs = Integers(league, "fixedClubs", context);
            int[] randomTeams = Integers(league, "randomTeams", context);
            if (teamCount < 2 || fixedClubs.Length < teamCount || randomTeams.Length == 0 ||
                playerSlot < 0 || playerSlot >= teamCount || fixedClubs.Take(teamCount).Distinct().Count() != teamCount)
                throw new InvalidDataException($"{context} has invalid starting club slots.");

            using var clubs = LoadTable(lua, "CfgClub");
            using var teams = LoadTable(lua, "CfgTeamRandom");
            using var memberScope = LuaConfigLoader.LoadScope(lua, Asset(ResourcePath + "CfgTeamMember.lua"));
            using var members = Table(memberScope, "CfgTeamMemberRandom", "CfgTeamMember.lua");
            using var positions = Table(memberScope, "CfgGamePositionRandom", "CfgTeamMember.lua");
            using var abilities = Table(memberScope, "CfgTeamMemberCommon", "CfgTeamMember.lua");
            var abilityKeys = new Dictionary<int, string>();
            abilities.ForEach<string, LuaTable>((key, row) =>
            {
                using (row)
                    abilityKeys.Add(Integer(row, "abilityLevel", $"CfgTeamMemberCommon[{key}]"), key);
            });

            var slots = new ClubSlot[teamCount];
            for (int i = 0; i < slots.Length; i++)
            {
                int clubId = fixedClubs[i];
                using var club = Table(clubs, clubId, "CfgClub");
                string name = club.Get<string>("name");
                string clubNation = club.Get<string>("nation");
                if (Integer(club, "id", $"CfgClub[{clubId}]") != clubId || string.IsNullOrEmpty(name) ||
                    string.IsNullOrEmpty(clubNation))
                    throw new InvalidDataException($"CfgClub[{clubId}] has an invalid ID, name or nation.");

                int templateId = randomTeams[Math.Min(i, randomTeams.Length - 1)];
                string teamContext = $"CfgTeamRandom[{templateId}]";
                using var team = Table(teams, templateId, "CfgTeamRandom");
                int[] count = Range(team, "count", teamContext);
                int[] fixedMembers = Integers(team, "fixedMembers", teamContext);
                int[] randomIds = Integers(team, "randomMembers", teamContext);
                if (Integer(team, "id", teamContext) != templateId || count[0] == 0 ||
                    (Math.Max(count[0], count[1] - 1) > fixedMembers.Length && randomIds.Length == 0))
                    throw new InvalidDataException($"{teamContext} has invalid member slots.");

                MemberTemplate[] templates = randomIds.Select(id => ReadMember(id, members, positions, abilityKeys)).ToArray();
                slots[i] = new ClubSlot(clubId, name, clubNation, club.Get<string>("region"), club.Get<string>("figure"), club.Get<string>("founded"),
                    templateId, count, fixedMembers, templates);
            }

            using var names = LuaConfigLoader.LoadScope(lua, Asset(ResourcePath + "CfgName.lua"));
            var config = new LegacyOpeningConfig(league, game, nation, division, level, playerSlot, openingFinance, slots,
                ReadNames(names, nation))
            {
                FinanceLevel = finance,
                MarketLeagueIds = Array.AsReadOnly((game == Game.FPS ? FpsMarketOrder : MobaMarketOrder)
                    .Where(marketLeagues.Contains).Union(marketLeagues.OrderBy(id => id)).ToArray())
            };
            using var revenues = Table(competitionScope, "CfgMatchRevenue", "CfgCompetition.lua");
            config.MatchRevenues = Enumerable.Range(0, 5).Select(level =>
            {
                using var row = Table(revenues, level, "CfgMatchRevenue");
                const string label = "CfgMatchRevenue";
                int win = Integer(row, "revenueWin", label), loss = Integer(row, "revenueLose", label);
                if (Integer(row, "competitionId", label) != level || win < 0 || loss < 0)
                    throw new InvalidDataException("Invalid original match revenue table.");
                return (win, loss);
            }).ToArray();
            if (supportedOpening || prepareAiLeague)
            {
                if (supportedOpening && !options.Select(option => option.Level).OrderBy(value => value).SequenceEqual(new[] { 2, 3, 4 }))
                    throw new InvalidDataException("Expected one league selection entry for each opening level 2 through 4.");
                config.LeagueOptions = Array.AsReadOnly(options.OrderBy(option => option.Level).ToArray());
                // AI-only divisions have no selectable starting leagues. Their own competition still has a detail page.
                config.Competition = options.FirstOrDefault(option => option.Id == leagueId) ??
                    new LeagueOption(leagueId, level, league);
                using (var breakup = Table(common, "breakup", "CfgCommon"))
                    config.FinanceBreakUpLimits = Integers(breakup, "value", "CfgCommon.breakup");
                if (config.FinanceBreakUpLimits.Length != 4 || config.FinanceBreakUpLimits.Any(limit => limit >= 0))
                    throw new InvalidDataException("The original insolvency rules require four negative league thresholds.");
                using var rerolls = Table(memberScope, "CfgPlayerMemberRandom", "CfgTeamMember.lua");
                using var claims = LoadTable(lua, "CfgTeamMemberClaim");
                var growth = new LegacyStarterGrowthRules.Catalog(memberScope, claims);
                using var champions = LuaConfigLoader.LoadScope(lua, Asset(ResourcePath + "CfgMOBASimChampions.lua"));
                var development = new LegacyStarterDevelopmentRules.Catalog(memberScope, champions);
                if (game == Game.MOBA)
                {
                    config.MobaMatchRules = new LegacyOpeningMobaMatchInput.Rules(common, memberScope);
                    config.MobaTactics = slots.Select(slot => slot.TeamTemplateId).Distinct().ToDictionary(id => id, id =>
                    {
                        using var team = Table(teams, id, "CfgTeamRandom");
                        return new LegacyOpeningMobaTactics.Template(team, $"CfgTeamRandom[{id}]", development);
                    });
                }
                using var badge = LuaConfigLoader.LoadTable(lua, Asset("Configuration/LegacyCreateClub/badge.lua"), "CfgClubIcon");
                if (supportedOpening)
                    config.Scouting = new LegacyOpeningScouting.Rules(common, memberScope, leagues, game);
                config.StarterRules = new LegacyStarterRules(config, nations, badge, rerolls, members, positions, abilities,
                    abilityKeys, growth, development, memberScope, names, requirePlayerRerollSchemes: supportedOpening);
                config.RetirementRules = new LegacyOpeningRetirementRules(memberScope);
                config.Contracts = new LegacyOpeningContracts(config.SeasonStartDays, Integers(league, "endDay", context),
                    common, memberScope, game);
                if (!supportedOpening)
                    return config;
                using var transfer = LuaConfigLoader.LoadScope(lua, Asset(ResourcePath + "CfgTransferSetting.lua"));
                config.ContractMarketRules = new LegacyOpeningContractMarket.Rules(transfer, claims);
                config.CupRewards = new LegacyOpeningCupRewards.Catalog(competitionScope, game);
                config.ChampionRules = LegacyOpeningCupChampion.Load(memberScope);
                config.OpeningCups = LegacyOpeningCupDefinition.Load(competitionScope, game);
                using var staff = LuaConfigLoader.LoadScope(lua, Asset(ResourcePath + "CfgStaff.lua"));
                using var training = LoadTable(lua, "CfgTraining");
                config.Staff = new LegacyOpeningStaff.Catalog(config, staff, nations, leagues, training, growth);
                using var media = LuaConfigLoader.LoadScope(lua, Asset(ResourcePath + "CfgMedia.lua"));
                config.MatchMedia = new LegacyOpeningMatchMedia(media);
                using var friendly = Table(common, "friendlyMatchOpponentClubPool", "CfgCommon");
                config.FriendlyOpponentClubIds = Array.AsReadOnly(Integers(friendly, "value", "CfgCommon.friendlyMatchOpponentClubPool"));
            }
            return config;
        }

        private static MemberTemplate ReadMember(int id, LuaTable members, LuaTable positions, Dictionary<int, string> abilityKeys)
        {
            string context = $"CfgTeamMemberRandom[{id}]";
            using var row = Table(members, id, "CfgTeamMemberRandom");
            int abilityId = Integer(row, "abilityLevel", context);
            int[] age = Range(row, "age", context);
            using var choices = Table(row, "position", context);
            if (id != Integer(row, "id", context) || !abilityKeys.ContainsKey(abilityId) || choices.Length == 0)
                throw new InvalidDataException($"{context} has an invalid ID, ability level {abilityId}, or position list.");
            var positionIds = new string[choices.Length];
            for (int i = 0; i < positionIds.Length; i++)
            {
                string positionId = choices.Get<int, string>(i + 1);
                if (string.IsNullOrEmpty(positionId))
                    throw new InvalidDataException($"{context} has an empty position at slot {i + 1}.");
                using var position = Table(positions, positionId, "CfgGamePositionRandom");
                positionIds[i] = positionId;
            }
            return new MemberTemplate(id, abilityId, age[0], age[1], positionIds);
        }

        private static (string[] Nicknames, string[] First, string[] Last) ReadNames(LuaTable scope, string nation)
        {
            using var nicknameRows = Table(scope, "CfgTeamMemberNickname", "CfgName.lua");
            var nicknames = new List<string>();
            nicknameRows.ForEach<int, LuaTable>((id, row) =>
            {
                using (row)
                    nicknames.Add(row.Get<string>("name")
                        ?? throw new InvalidDataException($"CfgTeamMemberNickname[{id}] is missing its name."));
            });
            var (first, last) = ReadNationalNames(scope, nation);
            if (nicknames.Count == 0)
                throw new InvalidDataException("CfgName.lua has an empty nickname pool.");
            return (nicknames.ToArray(), first, last);
        }

        internal static (string[] First, string[] Last) ReadNationalNames(LuaTable scope, string nation)
        {
            string nameNation = nation == "HKG" || nation == "TPE" ? "CHN" : nation;
            using var nationalRows = scope.Get<LuaTable>("Cfg" + nameNation) ?? Table(scope, "CfgNONE", "CfgName.lua");
            string suffix = nameNation == "CHN" ? "cn" : "";
            var first = new List<string>();
            var last = new List<string>();
            nationalRows.ForEach<int, LuaTable>((_, row) =>
            {
                using (row)
                {
                    string firstName = row.Get<string>("firstname" + suffix);
                    string lastName = row.Get<string>("lastname" + suffix);
                    if (!string.IsNullOrEmpty(firstName))
                        first.Add(firstName);
                    if (!string.IsNullOrEmpty(lastName))
                        last.Add(lastName);
                }
            });
            if (first.Count == 0 || last.Count == 0)
                throw new InvalidDataException($"CfgName.lua has an empty member name pool for '{nation}'.");
            return (first.ToArray(), last.ToArray());
        }

        internal static int[] Range(LuaTable row, string key, string context)
        {
            int[] values = Integers(row, key, context);
            if (values.Length != 2 || values[0] < 0 || values[0] > values[1])
                throw new InvalidDataException($"{context}.{key} must have an ordered min/max pair.");
            return values;
        }

        internal static int[] Integers(LuaTable row, string key, string context)
        {
            using var array = Table(row, key, context);
            var values = new int[array.Length];
            for (int i = 0; i < values.Length; i++)
                values[i] = Integer(array, i + 1, $"{context}.{key}");
            return values;
        }

        internal static string[] Strings(LuaTable row, string key, string context)
        {
            using var array = Table(row, key, context);
            return Enumerable.Range(1, array.Length).Select(i => array.Get<int, string>(i) ??
                throw new InvalidDataException($"{context}.{key} has a missing entry at index {i}.")).ToArray();
        }

        internal static int Integer(LuaTable row, object key, string context)
        {
            object value = row.Get<object>(key);
            if (value is int i)
                return i;
            if (value is long l && l >= int.MinValue && l <= int.MaxValue)
                return (int)l;
            if (value is double d && d >= int.MinValue && d <= int.MaxValue && d == Math.Truncate(d))
                return (int)d;
            (value as IDisposable)?.Dispose();
            throw new InvalidDataException($"{context}[{key}] must be an integer.");
        }

        internal static double Number(LuaTable row, object key, string context)
        {
            object value = row.Get<object>(key);
            double number = value switch
            {
                int i => i,
                long l => l,
                double d => d,
                _ => double.NaN
            };
            if (!double.IsNaN(number) && !double.IsInfinity(number))
                return number;
            (value as IDisposable)?.Dispose();
            throw new InvalidDataException($"{context}[{key}] must be a finite number.");
        }

        internal static LuaTable Table<TKey>(LuaTable row, TKey key, string context) =>
            row.Get<TKey, LuaTable>(key) ?? throw new InvalidDataException($"{context}[{key}] is missing its Lua table.");

        private static LuaTable LoadTable(LuaEnv lua, string name) =>
            LuaConfigLoader.LoadTable(lua, Asset(ResourcePath + name + ".lua"), name);

        private static TextAsset Asset(string path) => Resources.Load<TextAsset>(path) ??
            throw new FileNotFoundException($"Missing original opening configuration '{path}'.");
    }
}
