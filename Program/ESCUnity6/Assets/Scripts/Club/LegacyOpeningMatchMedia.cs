using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMatchMedia
    {
        private readonly string[] mediaNames;
        private readonly string[][] descriptions;

        internal LegacyOpeningMatchMedia(LuaTable scope)
        {
            using var media = Table(scope, "CfgMedia", "CfgMedia.lua");
            mediaNames = ReadRows(media, "CfgMedia", (row, context) => ReadKey(row, "name", context));

            using var prediction = Table(scope, "CfgMediaPrediction", "CfgMedia.lua");
            var predictions = ReadRows(prediction, "CfgMediaPrediction", (row, context) =>
            {
                int tier = Integer(row, "type", context);
                if (tier is < 1 or > 3)
                    throw new InvalidDataException($"{context}.type is outside the original prediction tiers.");
                return (Tier: tier, Key: ReadKey(row, "description", context));
            });
            descriptions = Enumerable.Range(1, 3).Select(tier =>
                predictions.Where(row => row.Tier == tier).Select(row => row.Key).ToArray()).ToArray();
            if (descriptions.Any(tier => tier.Length == 0))
                throw new InvalidDataException("CfgMediaPrediction must supply copy for all three prediction tiers.");
        }

        internal (string MediaKey, string DescriptionKey, bool PrefersPlayer) Predict(DateTime date,
            LegacyOpeningLeague.LeagueTeam player, LegacyOpeningLeague.LeagueTeam opponent)
        {
            float playerStrength = StartingFiveStrength(player.Members);
            float opponentStrength = StartingFiveStrength(opponent.Members);
            bool prefersPlayer = playerStrength > opponentStrength;
            float weaker = prefersPlayer ? opponentStrength : playerStrength;
            float stronger = prefersPlayer ? playerStrength : opponentStrength;
            float gap = (stronger - weaker) / weaker;
            int tier = gap <= 0.025f ? 3 : gap <= 0.05f ? 2 : 1;
            int seed = player.Id + opponent.Id + date.DayOfYear;
            var copy = descriptions[tier - 1];
            // LuaManager starts a separate PRNG with the same seed for each table.
            return (mediaNames[new Random(seed).Next(mediaNames.Length)], copy[new Random(seed).Next(copy.Length)], prefersPlayer);
        }

        private static float StartingFiveStrength(IReadOnlyList<LegacyOpeningLeague.LeagueMember> members)
        {
            float sum = 0;
            for (int i = 0; i < Math.Min(members.Count, 5); i++)
                sum += members[i].Draft.GetOverallAbility();
            return sum;
        }

        private static T[] ReadRows<T>(LuaTable table, string name, Func<LuaTable, string, T> read)
        {
            if (table.Length == 0)
                throw new InvalidDataException($"{name} has no rows.");
            var rows = new T[table.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                int id = i + 1;
                string context = $"{name}[{id}]";
                using var row = Table(table, id, name);
                if (Integer(row, "id", context) != id)
                    throw new InvalidDataException($"{context} has an inconsistent ID.");
                rows[i] = read(row, context);
            }
            return rows;
        }

        private static string ReadKey(LuaTable row, string field, string context)
        {
            string value = row.Get<string>(field);
            return !string.IsNullOrWhiteSpace(value) ? value :
                throw new InvalidDataException($"{context}.{field} has no localization key.");
        }
    }
}
