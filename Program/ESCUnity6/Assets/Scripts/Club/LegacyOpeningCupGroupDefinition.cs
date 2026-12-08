using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;
using Invitation = ESportsClub.Club.LegacyOpeningCupDefinition.Invitation;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningCupGroupDefinition
    {
        internal readonly Group[] Groups;
        internal readonly (int Group, int Place)[] PlayoffSeeds;
        internal readonly int[] PlayoffDays, PlayoffFormats, GroupDates;

        internal sealed class Group
        {
            internal readonly int Count, Format, Promotion;
            internal readonly int[] Days;
            internal readonly Invitation[] Invitations;

            internal Group(LuaTable row, string context, int expectedCount, int expectedPromotion)
            {
                Count = Integer(row, "teamCount", context);
                Promotion = Integer(row, "promotionCount", context);
                Days = Integers(row, "roundDay", context);
                Invitations = Strings(row, "teams", context).Select(rule => new Invitation(rule, context)).ToArray();
                var systems = LegacyOpeningCupDefinition.ReadSystems(row, context);
                if (Count != expectedCount || Promotion != expectedPromotion || Integer(row, "forceEntry", context) != 0 ||
                    row.Get<string>("type") != "RoundRobin" || Integer(row, "rounds", context) is < 0 or > 1 ||
                    Days.Length != Count - 1 || Days[0] != 0 || !Days.SequenceEqual(Days.OrderBy(day => day)) ||
                    systems.Length != Days.Length || systems.Any(format => format != 1))
                    throw new InvalidDataException($"{context} does not define the expected single round robin.");
                Format = systems[0];
            }
        }

        internal LegacyOpeningCupGroupDefinition(LuaTable row, string context)
        {
            int count = Integer(row, "teamCount", context);
            if (count is not (4 or 8))
                throw new InvalidDataException($"{context} must contain four or eight teams.");
            var group = new Group(row, context, count, expectedPromotion: 0);
            if (group.Invitations.Sum(invite => invite.Count) != group.Count - 1)
                throw new InvalidDataException($"{context} must leave one player slot in its single round robin.");
            Groups = new[] { group };
            GroupDates = group.Days.Distinct().ToArray();
            PlayoffSeeds = Array.Empty<(int Group, int Place)>();
            PlayoffDays = PlayoffFormats = Array.Empty<int>();
        }

        internal LegacyOpeningCupGroupDefinition(LuaTable phases, LuaTable stages, string context)
        {
            using var groupIds = Table(stages, 1, context + ".phase");
            using var playoffIds = Table(stages, 2, context + ".phase");
            if (stages.Length != 2 || groupIds.Length is not (2 or 4) || playoffIds.Length != 1)
                throw new InvalidDataException($"{context} requires two or four groups and a knockout stage.");
            using var playoff = Table(phases, Integer(playoffIds, 1, context + ".phase"), "CfgCupPhase");
            int playoffTeams = Integer(playoff, "teamCount", context);
            if (playoffTeams is not (4 or 8) || playoffTeams / groupIds.Length is not (2 or 4))
                throw new InvalidDataException($"{context} has an unsupported number of playoff entries.");
            int promotion = playoffTeams / groupIds.Length;
            int playoffRounds = playoffTeams == 4 ? 2 : 3;

            Groups = Enumerable.Range(1, groupIds.Length).Select(index =>
            {
                int id = Integer(groupIds, index, context + ".phase");
                using var row = Table(phases, id, "CfgCupPhase");
                return new Group(row, $"CfgCupPhase[{id}]", expectedCount: promotion * 2, expectedPromotion: promotion);
            }).ToArray();
            if (Groups.Take(Groups.Length - 1).Any(group => group.Invitations.Sum(invite => invite.Count) != group.Count) ||
                Groups[^1].Invitations.Sum(invite => invite.Count) != Groups[^1].Count - 1)
                throw new InvalidDataException($"{context} must leave the original single player slot in its last group.");
            PlayoffSeeds = Strings(playoff, "teams", context).Select(rule => ReadSeed(rule, context)).ToArray();
            GroupDates = Groups.SelectMany(group => group.Days).Distinct().OrderBy(day => day).ToArray();
            int groupDuration = GroupDates[^1] + 1;
            PlayoffDays = Integers(playoff, "roundDay", context).Select(day => day + groupDuration).ToArray();
            PlayoffFormats = LegacyOpeningCupDefinition.ReadSystems(playoff, context);
            if (playoff.Get<string>("type") != "KnockOut" ||
                PlayoffSeeds.Length != playoffTeams || PlayoffSeeds.Distinct().Count() != playoffTeams ||
                PlayoffDays.Length != playoffRounds ||
                !PlayoffDays.SequenceEqual(PlayoffDays.Distinct().OrderBy(day => day)) || PlayoffDays[0] < groupDuration ||
                PlayoffFormats.Length != PlayoffDays.Length || PlayoffFormats.Any(format => format is not (1 or 3)))
                throw new InvalidDataException($"{context} has an invalid playoff bracket.");
        }

        private (int, int) ReadSeed(string rule, string context)
        {
            string[] parts = rule.Split('-');
            if (parts.Length != 3 || parts[0] != "GPS" ||
                !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int group) ||
                !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int place) ||
                group < 1 || group > Groups.Length || place < 1 || place > Groups[group - 1].Promotion)
                throw new InvalidDataException($"{context} has an invalid group seed '{rule}'.");
            return (group - 1, place - 1);
        }

        internal static IEnumerable<(int Round, int First, int Second)> Pairings(int count)
        {
            // EMCup.BuildMatches rotates across the first n-1 slots and reverses the fixed slot each round.
            int first = 0;
            for (int round = 0; round < count - 1; round++)
            {
                int second = first;
                yield return round % 2 == 0 ? (round, first, count - 1) : (round, count - 1, first);
                first = (first + 1) % (count - 1);
                for (int pair = 1; pair < count / 2; pair++)
                {
                    second = (second + count - 2) % (count - 1);
                    yield return (round, first, second);
                    first = (first + 1) % (count - 1);
                }
            }
        }
    }
}
