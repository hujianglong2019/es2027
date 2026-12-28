using System;
using System.Collections.Generic;
using System.IO;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFacilityCatalog
    {
        internal const string Home = "Home";
        internal const string TrainingRoom = "TrainingRoom";
        internal static readonly (string Id, string Title)[] Rooms =
        {
            (Home, "基地"), (TrainingRoom, "训练房"), ("BedRoom", "休息室"),
            ("EntertainmentRoom", "娱乐室"), ("Gym", "健身房"), ("DiningRoom", "餐厅"),
            ("HealthCenter", "康复中心"), ("Media", "媒体室"), ("PeripheralProducts", "周边室")
        };

        internal readonly struct Level
        {
            internal readonly int Days;
            internal readonly long Price, MonthlyFee;

            internal Level(int days, long price, long monthlyFee)
            {
                Days = days;
                Price = price;
                MonthlyFee = monthlyFee;
            }
        }

        internal readonly struct TrainingEffect
        {
            internal readonly float Chance, Growth;

            internal TrainingEffect(float chance, float growth) => (Chance, Growth) = (chance, growth);
        }

        private readonly Dictionary<string, Level[]> levels = new(StringComparer.Ordinal);
        private readonly Dictionary<string, int> starting = new(StringComparer.Ordinal) { [Home] = 1 };
        private readonly Dictionary<string, int> unlock = new(StringComparer.Ordinal) { [Home] = 1 };
        private readonly string[][] roomsByBaseLevel;
        private readonly TrainingEffect[] trainingEffects;
        private readonly (float Chance, float Gain)[] gymFollowers;
        private readonly Dictionary<string, (float Chance, float Gain)[]> bonuses = new(StringComparer.Ordinal);

        internal int InitialLevel(string room) => starting.TryGetValue(room, out int level) ? level : 0;
        internal int UnlockLevel(string room) => unlock[room];
        internal int MaxLevel(string room) => levels[room].Length;
        internal Level GetLevel(string room, int level) => levels[room][level - 1];
        internal IReadOnlyList<string> AvailableRooms(int baseLevel) => roomsByBaseLevel[baseLevel - 1];
        internal TrainingEffect GetTrainingEffect(int level) =>
            level > 0 && level <= trainingEffects.Length ? trainingEffects[level - 1] : default;
        internal (float Chance, float Gain) GetGymFollowers(int level) =>
            level > 0 && level <= gymFollowers.Length ? gymFollowers[level - 1] : default;
        internal (float Chance, float Gain) GetBonus(string room, int level) =>
            level > 0 && bonuses.TryGetValue(room, out var values) && level <= values.Length ? values[level - 1] : default;
        internal static string Name(string id) => Array.Find(Rooms, room => room.Id == id).Title;

        internal static string DisplayName(string id) => LocalizedRoom(Name(id));

        internal static string LocalizedRoom(string title) => !LegacyTitleGameSettings.English ? title : title switch
        {
            "基地" => "Base", "训练房" => "Training room", "休息室" => "Rest room",
            "娱乐室" => "Games room", "健身房" => "Gym", "餐厅" => "Cafeteria",
            "康复中心" => "Rehab center", "媒体室" => "Media room", "周边室" => "Merchandise room",
            _ => title
        };

        internal LegacyOpeningFacilityCatalog()
        {
            const string resource = "Configuration/LegacyOpening/CfgFacility.lua";
            var source = Resources.Load<TextAsset>(resource) ??
                throw new InvalidDataException($"Original facility configuration is missing: {resource}.");
            using var lua = new LuaEnv();
            using var scope = LuaConfigLoader.LoadScope(lua, source);
            using var bases = scope.Get<LuaTable>("CfgFacility") ?? throw new InvalidDataException("CfgFacility is missing.");
            using var data = scope.Get<LuaTable>("CfgFacilityRoom") ?? throw new InvalidDataException("CfgFacilityRoom is missing.");

            foreach (var (id, _) in Rooms)
            {
                using var choices = data.Get<LuaTable>(id) ??
                    throw new InvalidDataException($"Missing construction data for {id}.");
                if (choices.Length == 0)
                    throw new InvalidDataException($"No facility level is defined for {id}.");
                var terms = new Level[choices.Length];
                for (int i = 0; i < terms.Length; i++)
                {
                    using var row = GetRow(choices, i + 1);
                    var level = new Level(row.Get<int>("cost1"), row.Get<long>("cost2"), row.Get<long>("cost3"));
                    if (row.Get<string>("id") != id || row.Get<int>("level") != i + 1 ||
                        level.Days <= 0 || level.Price < 0 || level.MonthlyFee < 0)
                        throw new InvalidDataException($"Invalid construction terms for {id} level {i + 1}.");
                    terms[i] = level;
                }
                levels.Add(id, terms);
            }
            if (bases.Length != MaxLevel(Home))
                throw new InvalidDataException("The original building and room tables define different base levels.");
            roomsByBaseLevel = new string[bases.Length][];
            for (int baseLevel = 1; baseLevel <= bases.Length; baseLevel++)
            {
                using var row = GetRow(bases, baseLevel);
                using var rooms = row.Get<LuaTable>("room");
                using var roomLevels = row.Get<LuaTable>("roomLevel");
                if (rooms == null || roomLevels == null || rooms.Length != roomLevels.Length ||
                    row.Get<int>("level") != baseLevel)
                    throw new InvalidDataException($"Invalid room list for base level {baseLevel}.");

                var available = new string[rooms.Length];
                for (int i = 1; i <= rooms.Length; i++)
                {
                    string id = rooms.Get<string>(i);
                    int level = roomLevels.Get<int>(i);
                    if (id == Home || !levels.TryGetValue(id, out var terms) || level < 0 || level > terms.Length)
                        throw new InvalidDataException($"Invalid facility room: {id}.");
                    available[i - 1] = id;
                    unlock.TryAdd(id, baseLevel);
                    if (baseLevel == 1)
                        starting.Add(id, level);
                }
                roomsByBaseLevel[baseLevel - 1] = available;
            }
            if (unlock.Count != Rooms.Length)
                throw new InvalidDataException("An original facility room has no unlock level.");

            using var training = scope.Get<string, LuaTable>("CfgTrainingRoom") ??
                throw new InvalidDataException("CfgTrainingRoom is missing.");
            if (training.Length != MaxLevel(TrainingRoom))
                throw new InvalidDataException("Training room construction and function levels differ.");
            trainingEffects = new TrainingEffect[training.Length];
            for (int level = 1; level <= trainingEffects.Length; level++)
            {
                using var row = GetRow(training, level);
                double chance = LegacyOpeningConfig.Number(row, "chance", $"CfgTrainingRoom[{level}]");
                double growth = LegacyOpeningConfig.Number(row, "value", $"CfgTrainingRoom[{level}]");
                if (row.Get<string, int>("level") != level || row.Get<string, string>("func") != "TraningEffectChanceAdd" ||
                    !(chance is > 0 and <= 1) || !(growth is > 0 and <= 1))
                    throw new InvalidDataException($"Invalid training room effect at level {level}.");
                trainingEffects[level - 1] = new TrainingEffect((float)chance, (float)growth);
            }

            using var gym = scope.Get<string, LuaTable>("CfgGym") ?? throw new InvalidDataException("CfgGym is missing.");
            if (gym.Length != MaxLevel("Gym"))
                throw new InvalidDataException("Gym construction and function levels differ.");
            gymFollowers = new (float, float)[gym.Length];
            for (int level = 1; level <= gym.Length; level++)
            {
                using var row = GetRow(gym, level);
                double chance = LegacyOpeningConfig.Number(row, "chance", $"CfgGym[{level}]");
                double gain = LegacyOpeningConfig.Number(row, "value", $"CfgGym[{level}]");
                if (row.Get<string, int>("level") != level || row.Get<string, string>("func") != "FansChangeAdd" ||
                    !(chance is > 0 and <= 1) || !(gain is > 0 and <= 1))
                    throw new InvalidDataException($"Invalid gym effect at level {level}.");
                gymFollowers[level - 1] = ((float)chance, (float)gain);
            }

            AddBonus("BedRoom", "EnduranceRecoverChanceAdd");
            AddBonus("EntertainmentRoom", "TeambuildAngryChanceReduce");
            AddBonus("HealthCenter", "LowEnduranceRecoverChanceAdd");
            AddBonus("DiningRoom", "WinMoralChanceAdd");

            void AddBonus(string room, string function)
            {
                string name = "Cfg" + room;
                using var rows = scope.Get<string, LuaTable>(name) ?? throw new InvalidDataException($"{name} is missing.");
                if (rows.Length != MaxLevel(room))
                    throw new InvalidDataException($"{room} construction and function levels differ.");
                var result = new (float, float)[rows.Length];
                for (int level = 1; level <= rows.Length; level++)
                {
                    using var row = GetRow(rows, level);
                    double chance = LegacyOpeningConfig.Number(row, "chance", name);
                    double gain = LegacyOpeningConfig.Number(row, "value", name);
                    if (row.Get<int>("level") != level || row.Get<string>("func") != function ||
                        !(chance is > 0 and <= 1) || !(gain is > 0 and <= 1))
                        throw new InvalidDataException($"Invalid {room} effect at level {level}.");
                    result[level - 1] = ((float)chance, (float)gain);
                }
                bonuses.Add(room, result);
            }
        }

        private static LuaTable GetRow(LuaTable table, int index) => table.Get<int, LuaTable>(index)
            ?? throw new InvalidDataException($"Facility configuration is missing row {index}.");
    }
}
