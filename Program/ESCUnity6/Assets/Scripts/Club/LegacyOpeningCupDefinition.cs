using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningCupDefinition
    {
        private static readonly int[] SupportedCups =
            { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26,
                27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 501 };
        private static readonly int[] SupportedFpsCups =
            { 1001, 1002, 1003, 1004, 1005, 1006, 1007, 1008, 1009, 1010, 1011, 1012, 1013, 1014, 1015, 1016, 1017,
                1018, 1019, 1020, 1021, 1022, 1023, 1024, 1025, 1026, 1027, 1028, 1029, 1030, 1031, 1032, 1033, 1034,
                1035, 1036, 1501 };

        internal readonly struct Invitation
        {
            internal readonly string Division;
            internal readonly int Count, ClubId;

            internal Invitation(string rule, string context)
            {
                var parts = rule.Split('-');
                if (parts.Length == 3 && parts[0] == "SPC" && parts[1] == "NO" &&
                    int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int clubId) && clubId > 0)
                {
                    (Division, Count, ClubId) = (null, 1, clubId);
                    return;
                }
                if (parts.Length != 3 || parts[0] != "RAND" || (parts[1].Length != 3 && parts[1] is not ("AS" or "CN" or "KR")) ||
                    !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int count) || count <= 0)
                    throw new InvalidDataException($"{context} has an unsupported invitation '{rule}'.");
                (Division, Count, ClubId) = (parts[1], count, 0);
            }
        }

        internal readonly int Id, BaseDay, FirstYear, RepeatYears;
        internal readonly int PlayerSlot;
        internal readonly Invitation? SpectatorReplacement;
        // Display only. CfgCompetition shares names across the two projects.
        // Keep the original identifiers and Chinese names in archives and ledger rows.
        internal static string DisplayName(string name) => !LegacyTitleGameSettings.English ? name : name switch
        {
            "狂风杯" => "Hurricane Cup",
            "先锋杯" => "Pioneer Cup",
            "新加坡公开赛" => "Singapore Open Tournament",
            "游轮挑战赛" => "Cruise Challenge Cup",
            "独木桥杯" => "Plank Cup",
            "月牙杯" => "Moon Cup",
            "伦敦特级锦标赛" => "London Super Tournament",
            "摩天轮杯" => "Ferris Wheel Cup",
            "冲锋杯" => "Charge Cup",
            "金鼠标大师赛" => "Golden Mouse Master Cup",
            "古堡挑战赛" => "Castle Challenger Cup",
            "蜜蜂杯" => "Honey Cup",
            "刀剑杯" => "Sword Cup",
            "悉尼公开赛" => "Sydney Open Tournament",
            "星耀大师赛" => "Star Master Cup",
            "鲨鱼杯" => "Shark Cup",
            "骑士杯" => "Knights Cup",
            "上海特级锦标赛" => "Shanghai Tournament",
            "美食杯" => "Gourmet Cup",
            "美酒杯" => "Wine Cup",
            "金键盘大师赛" => "Golden Keyboard Master Cup",
            "玫瑰挑战赛" => "Rose Challenger Cup",
            "荣耀杯" => "Glory Cup",
            "马戏团杯" => "Circus Cup",
            "马德里特级锦标赛" => "Madrid Tournament",
            "地铁杯" => "Subway Cup",
            "网吧杯" => "Net Cafe Cup",
            "华盛顿公开赛" => "Washington Open Tournament",
            "侠士挑战赛" => "Chivalry Challenger Cup",
            "飞翔杯" => "Aviator Cup",
            "神速杯" => "Haste Cup",
            "东京公开赛" => "Tokyo Open Tournament",
            "群星大师赛" => "Nebula Master Cup",
            "美人杯" => "Beauty Cup",
            "闪电杯" => "Lightning Cup",
            "纽约特级锦标赛" => "New York Super Tournament",
            "季中冠军赛" => "Mid-season Championship",
            "全球总冠军赛" => "World Championship",
            "中国青年电子竞技大赛" => "China Youth E-Sports Competition",
            "伦敦特级冠军赛" => "London Super Champion Cup",
            "上海特级冠军赛" => "Shanghai Super Champion Cup",
            "马德里特级冠军赛" => "Madrid Super Champion Cup",
            "纽约特级冠军赛" => "New York Super Champion Cup",
            _ => name
        };

        internal static string DisplayRound(string round) => !LegacyTitleGameSettings.English ? round : round switch
        {
            "资格赛" => "Qualifier",
            "半决赛" => "Semifinal",
            "决赛" => "Final",
            "循环赛" => "Round robin",
            "小组赛" => "Group stage",
            "四分之一决赛" => "Quarterfinal",
            _ when round.StartsWith("小组赛 ", StringComparison.Ordinal) && round.EndsWith(" 组", StringComparison.Ordinal)
                => "Group " + round[4],
            _ => round
        };

        internal readonly string Name;
        internal readonly bool IsCityCup;
        internal readonly string Tier;
        internal readonly float BonusLevel, ChallengeLevel, FansLevel;
        internal readonly int[] Days, Systems;
        internal readonly bool ReseedSemifinals;
        internal readonly Invitation[] Invitations;
        internal readonly int[] FixedReplacements;
        internal readonly LegacyOpeningCupGroupDefinition GroupStage;
        internal int PlayoffRoundOffset => GroupStage?.GroupDates.Length ?? 0;
        internal int PlayoffRoundCount => Days.Length - PlayoffRoundOffset;
        internal bool OccursIn(int year) => year >= FirstYear && (year - FirstYear) % RepeatYears == 0;

        internal LegacyOpeningCupDefinition(int id, LuaTable cups, LuaTable phases, Game game)
        {
            Id = id;
            string context = $"CfgCup[{id}]";
            using var cup = Table(cups, id, "CfgCup");
            Name = cup.Get<string>("nameCN");
            Tier = cup.Get<string>("type");
            IsCityCup = Tier == "MINI";
            BonusLevel = cup.Get<float>("bonusLevel");
            ChallengeLevel = cup.Get<float>("challengeLevel");
            FansLevel = cup.Get<float>("fansLevel");
            BaseDay = Integer(cup, "date", context);
            var cycle = Integers(cup, "cycle", context);
            if (string.IsNullOrWhiteSpace(Name) || cycle.Length != 2 || cycle[1] < 1 ||
                cup.Get<string>("game") != game.ToString() || BaseDay is < 1 or > 360)
                throw new InvalidDataException($"{context} has invalid cup metadata.");
            (FirstYear, RepeatYears) = (cycle[0], cycle[1]);

            using var groups = Table(cup, "phase", context);
            if (groups.Length is < 1 or > 2)
                throw new InvalidDataException($"{context} is not a supported cup bracket.");
            using var openingGroups = Table(groups, 1, context + ".phase");
            if (openingGroups.Length > 1)
            {
                GroupStage = new LegacyOpeningCupGroupDefinition(phases, groups, context);
                Invitations = GroupStage.Groups.SelectMany(group => group.Invitations).ToArray();
                PlayerSlot = Invitations.Sum(invitation => invitation.Count);
                if (cup.Get<string>("type") == "IC")
                {
                    int last = Integer(openingGroups, openingGroups.Length, context);
                    using var group = Table(phases, last, "CfgCupPhase");
                    var replacements = Strings(group, "replaceTeams", context);
                    if (replacements.Length != 1 || new Invitation(replacements[0], context) is not
                        { Count: 1, Division: not null } replacement)
                        throw new InvalidDataException($"{context} has no substitute for the open intercontinental slot.");
                    SpectatorReplacement = replacement;
                }
                Days = GroupStage.GroupDates.Concat(GroupStage.PlayoffDays).ToArray();
                Systems = GroupStage.GroupDates.Select(_ => GroupStage.Groups[0].Format)
                    .Concat(GroupStage.PlayoffFormats).ToArray();
                return;
            }
            using var firstGroup = Phase(phases, groups, 1, context);
            if (groups.Length == 1 && firstGroup.Get<string>("type") == "RoundRobin")
            {
                GroupStage = new LegacyOpeningCupGroupDefinition(firstGroup, context);
                var group = GroupStage.Groups[0];
                Invitations = group.Invitations;
                FixedReplacements = ReadFixedReplacements(firstGroup, Invitations, context);
                PlayerSlot = group.Count - 1;
                Days = GroupStage.GroupDates;
                Systems = Days.Select(_ => group.Format).ToArray();
                return;
            }
            ReseedSemifinals = groups.Length == 2;
            int teamCount = Integer(firstGroup, "teamCount", context);
            int knockoutRounds = teamCount == 4 ? 2 : 3;
            int aiSlots = teamCount - 1;
            int[] firstDays = Integers(firstGroup, "roundDay", context);
            var invitations = Strings(firstGroup, "teams", context).Select(rule => new Invitation(rule, context)).ToList();
            int invited = invitations.Sum(invitation => invitation.Count);
            if (teamCount is not (4 or 8) || (ReseedSemifinals && teamCount != 8) ||
                Integer(firstGroup, "forceEntry", context) != 0 || firstGroup.Get<string>("type") != "KnockOut" ||
                invited > aiSlots || firstDays.Length != (ReseedSemifinals ? 1 : knockoutRounds))
                throw new InvalidDataException($"{context} has an unsupported first phase.");
            // BuildMatches adds the registered player before filling an unoccupied slot from replaceTeams.
            PlayerSlot = invited;
            if (invited < aiSlots)
            {
                var replacements = Strings(firstGroup, "replaceTeams", context);
                var replacement = new Invitation(replacements.First(), context);
                invitations.Add(replacement);
                invited += replacement.Count;
            }
            if (invited != aiSlots)
                throw new InvalidDataException($"{context} must fill all available AI slots and leave one player slot.");
            Invitations = invitations.ToArray();
            FixedReplacements = ReadFixedReplacements(firstGroup, Invitations, context);
            var systems = ReadSystems(firstGroup, context);
            if (ReseedSemifinals)
            {
                using var finals = Phase(phases, groups, 2, context);
                if (Integer(firstGroup, "promotionCount", context) != 4 ||
                    Integer(finals, "teamCount", context) != 4 || finals.Get<string>("type") != "KnockOut" ||
                    !Strings(finals, "teams", context).SequenceEqual(new[] { "APT-NO-4" }))
                    throw new InvalidDataException($"{context} must advance the four qualifying winners.");
                var finalDays = Integers(finals, "roundDay", context);
                Days = firstDays.Concat(finalDays.Select(day => firstDays[^1] + 1 + day)).ToArray();
                Systems = systems.Concat(ReadSystems(finals, context)).ToArray();
            }
            else
            {
                Days = firstDays;
                Systems = systems;
            }
            if (Days.Length != knockoutRounds || Systems.Length != Days.Length || Days[0] < 0 ||
                !Days.SequenceEqual(Days.OrderBy(day => day)) ||
                Systems.Any(format => !LegacyOpeningLeague.SupportsMobaSeries(format)))
                throw new InvalidDataException($"{context} has an unsupported round calendar or series format.");
        }

        internal static IReadOnlyDictionary<int, LegacyOpeningCupDefinition> Load(LuaTable scope, Game game)
        {
            using var cups = Table(scope, "CfgCup", "CfgCompetition.lua");
            using var phases = Table(scope, "CfgCupPhase", "CfgCompetition.lua");
            var ids = game == Game.FPS ? SupportedFpsCups : SupportedCups;
            return ids.ToDictionary(id => id, id => new LegacyOpeningCupDefinition(id, cups, phases, game));
        }

        private static LuaTable Phase(LuaTable phases, LuaTable groups, int index, string context)
        {
            using var group = Table(groups, index, context + ".phase");
            if (group.Length != 1)
                throw new InvalidDataException($"{context} must have one bracket per phase.");
            return Table(phases, Integer(group, 1, context + ".phase"), "CfgCupPhase");
        }

        internal static int[] ReadSystems(LuaTable phase, string context) =>
            Strings(phase, "system", context).Select(value => value.StartsWith("BO", StringComparison.Ordinal) &&
                int.TryParse(value.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out int format) ? format : 0).ToArray();

        private static int[] ReadFixedReplacements(LuaTable phase, Invitation[] invitations, string context)
        {
            if (!invitations.Any(invitation => invitation.ClubId != 0))
                return null;
            var replacements = Strings(phase, "replaceTeams", context).Select(rule => new Invitation(rule, context).ClubId).ToArray();
            if (invitations.Any(invitation => invitation.ClubId == 0) || replacements.Length == 0 ||
                replacements.Any(clubId => clubId == 0))
                throw new InvalidDataException($"{context} must draw from the original specified club IDs.");
            return replacements;
        }
    }
}
