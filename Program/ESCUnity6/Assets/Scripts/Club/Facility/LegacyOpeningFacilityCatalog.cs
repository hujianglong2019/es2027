using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFacilityCatalog
    {
        private static readonly (string Id, string Title)[] Rooms =
        {
            ("Home", "基地"), ("TrainingRoom", "训练房"), ("BedRoom", "休息室"),
            ("EntertainmentRoom", "娱乐室"), ("Gym", "健身房"), ("DiningRoom", "餐厅"),
            ("HealthCenter", "康复中心"), ("Media", "媒体室"), ("PeripheralProducts", "周边室")
        };

        internal readonly struct Room
        {
            internal readonly string Title, Requirement;
            internal readonly int Level, NextLevel, NextDays;
            internal readonly long MonthlyFee, NextCost;

            internal Room(string title, int level, int nextLevel, long monthlyFee, int days, long cost, string requirement)
            {
                Title = title;
                Level = level;
                NextLevel = nextLevel;
                MonthlyFee = monthlyFee;
                NextDays = days;
                NextCost = cost;
                Requirement = requirement;
            }
        }

        internal static IReadOnlyList<Room> LoadOpeningRooms()
        {
            const string resource = "Configuration/LegacyOpening/CfgFacility.lua";
            var source = Resources.Load<TextAsset>(resource)
                ?? throw new InvalidDataException($"Original facility configuration is missing: {resource}.");
            using var lua = new LuaEnv();
            using var scope = LuaConfigLoader.LoadScope(lua, source);
            using var bases = scope.Get<LuaTable>("CfgFacility")
                ?? throw new InvalidDataException("CfgFacility is missing.");
            using var levels = scope.Get<LuaTable>("CfgFacilityRoom")
                ?? throw new InvalidDataException("CfgFacilityRoom is missing.");

            var roomNames = Rooms.ToDictionary(room => room.Id, room => room.Title, StringComparer.Ordinal);
            var starting = new Dictionary<string, int>(StringComparer.Ordinal) { ["Home"] = 1 };
            var unlock = new Dictionary<string, int>(StringComparer.Ordinal) { ["Home"] = 1 };
            for (int baseLevel = 1; baseLevel <= bases.Length; baseLevel++)
            {
                using var row = GetRow(bases, baseLevel);
                using var rooms = row.Get<LuaTable>("room");
                using var roomLevels = row.Get<LuaTable>("roomLevel");
                if (rooms == null || roomLevels == null || rooms.Length != roomLevels.Length ||
                    row.Get<int>("level") != baseLevel)
                    throw new InvalidDataException($"Invalid room list for base level {baseLevel}.");
                for (int i = 1; i <= rooms.Length; i++)
                {
                    string id = rooms.Get<string>(i);
                    if (!roomNames.ContainsKey(id) || id == "Home")
                        throw new InvalidDataException($"Unknown facility room: {id}.");
                    if (!unlock.ContainsKey(id))
                        unlock.Add(id, baseLevel);
                    if (baseLevel == 1)
                        starting.Add(id, roomLevels.Get<int>(i));
                }
            }

            string unmet = string.Join("、", starting.Where(room => room.Value == 0).Select(room => roomNames[room.Key]));
            var entries = new List<Room>(Rooms.Length);
            foreach (var (id, title) in Rooms)
            {
                if (!unlock.TryGetValue(id, out int unlockLevel))
                    throw new InvalidDataException($"The original facility configuration does not unlock {id}.");
                starting.TryGetValue(id, out int level);
                using var choices = levels.Get<LuaTable>(id)
                    ?? throw new InvalidDataException($"Missing upgrade data for {id}.");
                if (level < 0 || level > choices.Length)
                    throw new InvalidDataException($"Invalid starting level for {id}: {level}.");

                long fee = 0;
                if (level > 0)
                {
                    using var current = GetRow(choices, level);
                    fee = current.Get<long>("cost3");
                }

                int nextLevel = level < choices.Length ? level + 1 : 0;
                int days = 0;
                long cost = 0;
                if (nextLevel != 0)
                {
                    using var next = GetRow(choices, nextLevel);
                    days = next.Get<int>("cost1");
                    cost = next.Get<long>("cost2");
                    if (days <= 0 || cost < 0)
                        throw new InvalidDataException($"Invalid construction terms for {id} level {nextLevel}.");
                }

                string requirement = nextLevel == 0 ? "已达最高等级" :
                    unlockLevel > 1 ? $"基地 {unlockLevel} 级解锁" :
                    id == "Home" && unmet.Length > 0 ? $"需先建造{unmet}" :
                    level > 0 ? $"可升级至 {nextLevel} 级" : "满足建造条件";
                entries.Add(new Room(title, level, nextLevel, fee, days, cost, requirement));
            }
            return entries.AsReadOnly();
        }

        private static LuaTable GetRow(LuaTable table, int index) => table.Get<int, LuaTable>(index)
            ?? throw new InvalidDataException($"Facility configuration is missing row {index}.");
    }
}
