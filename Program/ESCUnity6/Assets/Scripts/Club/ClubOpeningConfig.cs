using System;
using System.Collections.Generic;
using System.IO;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;

namespace ESportsClub.Club
{
    [Serializable]
    internal sealed class ClubOpeningConfig
    {
        public int leagueId;
        public int legacyLevel;
        public string leagueName;
        public string startDate;
        public int seasonStartDay;
        public int regularLoops;
        public int[] roundGaps;
        public Opponent[] teams;
        public ClubStarter[] roster;

        internal static (long funds, ClubManagement management) Load(
            TextAsset common, TextAsset source, long? existingFunds = null)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            var opening = JsonUtility.FromJson<ClubOpeningConfig>(source.text);
            if (opening == null || opening.legacyLevel <= 0)
                throw new InvalidDataException("Invalid club opening configuration.");

            using var lua = new LuaEnv();
            using var config = LuaConfigLoader.LoadTable(lua, common, "CfgCommon");
            using var pool = config.Get<LuaTable>("playerInitClubPool");
            using var slots = pool?.Get<LuaTable>("value");
            int slot = checked((int)ReadInteger(slots?.Get<object>(opening.legacyLevel), "playerInitClubPool.value", 1));
            long funds = existingFunds ?? ReadConfigValue(config, "playerInitFinanceNormal", 1);
            int credit = checked((int)ReadConfigValue(config, "playerInitFinanceCreditNormal", 0));
            var management = new ClubManagement
            {
                leagueId = opening.leagueId,
                leagueName = opening.leagueName,
                startDate = opening.startDate,
                credit = credit,
                roster = opening.roster,
                fixtures = opening.BuildFixtures(slot),
            };
            if (!management.IsValid(0))
                throw new InvalidDataException("The opening roster, finance or calendar is incomplete.");
            return (funds, management);
        }

        private ClubFixture[] BuildFixtures(int slot)
        {
            if (!ClubManagement.TryParseDate(startDate, out var openingDate) ||
                teams == null || teams.Length < 2 || teams.Length % 2 != 0 || slot > teams.Length ||
                regularLoops <= 0 || seasonStartDay <= 0 || roundGaps == null || roundGaps.Length == 0)
                throw new InvalidDataException("Invalid regular season configuration.");

            var ids = new HashSet<int>();
            foreach (var team in teams)
            {
                if (team == null || team.id <= 0 || !ids.Add(team.id) || string.IsNullOrWhiteSpace(team.name))
                    throw new InvalidDataException("Invalid or duplicate club in the regular season.");
            }

            long roundCount = (long)(teams.Length - 1) * regularLoops;
            if (roundCount > 366)
                throw new InvalidDataException("The regular season has too many rounds.");

            int player = slot - 1;
            int[] rotation = new int[teams.Length];
            for (int i = 0; i < rotation.Length; i++)
                rotation[i] = i;

            var result = new List<ClubFixture>();
            long dayOfYear = seasonStartDay;
            var firstOfYear = new DateTime(openingDate.Year, 1, 1);
            int daysInYear = DateTime.IsLeapYear(openingDate.Year) ? 366 : 365;
            for (int round = 0; round < roundCount; round++)
            {
                int gap = roundGaps[Math.Min(round, roundGaps.Length - 1)];
                dayOfYear += gap;
                if (gap <= 0 || dayOfYear > daysInYear)
                    throw new InvalidDataException("Invalid regular-season round date.");

                DateTime date = firstOfYear.AddDays(dayOfYear - 1);
                if (date >= openingDate)
                {
                    // The legacy round robin pairs mirrored slots and rotates all but the first slot.
                    int opposingSlot = rotation[rotation.Length - Array.IndexOf(rotation, player) - 1];
                    Opponent opponent = teams[opposingSlot];
                    result.Add(new ClubFixture
                    {
                        dayOffset = (date - openingDate).Days,
                        opponentId = opponent.id,
                        opponentName = opponent.name,
                    });
                }
                int last = rotation[rotation.Length - 1];
                Array.Copy(rotation, 1, rotation, 2, rotation.Length - 2);
                rotation[1] = last;
            }
            return result.ToArray();
        }

        private static long ReadConfigValue(LuaTable config, string key, long minimum)
        {
            using var row = config.Get<LuaTable>(key);
            return ReadInteger(row?.Get<object>("value"), key + ".value", minimum);
        }

        private static long ReadInteger(object value, string key, long minimum)
        {
            switch (value)
            {
                case int amount when amount >= minimum:
                    return amount;
                case long amount when amount >= minimum:
                    return amount;
                case double amount when amount >= minimum && amount < (double)long.MaxValue && amount == Math.Truncate(amount):
                    return checked((long)amount);
                case IDisposable reference:
                    reference.Dispose();
                    break;
            }
            throw new InvalidDataException($"'{key}' must be an integer of at least {minimum}.");
        }

        [Serializable]
        internal sealed class Opponent
        {
            public int id;
            public string name;
        }
    }
}
