using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;

namespace ESportsClub.Club
{
    internal sealed class LegacyCreateClubConfig
    {
        internal sealed class Nation
        {
            public string Code;
            public string Name;
            public string Continent;
            public string MobaDivision, FpsDivision;
            public string[] Regions;
        }

        [Serializable]
        private sealed class Labels
        {
            public string[] continentKeys;
            public string[] continentLabels;
            public string sensitiveName;
        }

        private const string ResourcePath = "Configuration/LegacyCreateClub/";
        private readonly Labels labels;
        private readonly HashSet<string> sensitiveNames;

        public readonly string[] Continents;
        public readonly List<Nation> Nations = new();
        public readonly Color[] Colors;
        public readonly int ShapeCount;
        public readonly int PatternCount;
        public readonly int LogoCount;

        public LegacyCreateClubConfig()
        {
            labels = JsonUtility.FromJson<Labels>(Load("labels").text);
            sensitiveNames = new HashSet<string>(Load("sensitive_words").text.Split('\u3001'), StringComparer.Ordinal);

            using var lua = new LuaEnv();
            TextAsset nationSource = Load("nations.lua");
            using var continents = LuaConfigLoader.LoadTable(lua, nationSource, "CfgContinent");
            Continents = new string[continents.Length];
            for (int i = 0; i < Continents.Length; i++)
            {
                using var continent = continents.Get<int, LuaTable>(i + 1);
                Continents[i] = continent.Get<string>("name");
            }
            Array.Sort(Continents);

            using var nations = LuaConfigLoader.LoadTable(lua, nationSource, "CfgNation");
            nations.ForEach<string, LuaTable>((code, nation) =>
            {
                using (nation)
                {
                    if (code == "TPE" || code == "HKG")
                        return;

                    string[] regions = nation.Get<string>("region").Split(',').Select(region => region.Trim()).Distinct().ToArray();
                    Array.Sort(regions);
                    Nations.Add(new Nation
                    {
                        Code = code,
                        Name = nation.Get<string>("name"),
                        Continent = nation.Get<string>("continent"),
                        MobaDivision = nation.Get<string>("divisionMoba"),
                        FpsDivision = nation.Get<string>("divisionFps"),
                        Regions = regions
                    });
                }
            });
            Nations.Sort((first, second) => StringComparer.CurrentCulture.Compare(first.Name, second.Name));

            using var badge = LuaConfigLoader.LoadTable(lua, Load("badge.lua"), "CfgClubIcon");
            ShapeCount = badge.Get<int>("shapeCount");
            PatternCount = badge.Get<int>("textureCount");
            LogoCount = badge.Get<int>("logoCount");
            using var colors = badge.Get<LuaTable>("color");
            Colors = new Color[colors.Length];
            for (int i = 0; i < Colors.Length; i++)
            {
                if (!ColorUtility.TryParseHtmlString("#" + colors.Get<int, string>(i + 1), out Colors[i]))
                    throw new InvalidDataException($"Invalid legacy club badge color at index {i}.");
            }
        }

        public string ContinentLabel(string key)
        {
            int index = Array.IndexOf(labels.continentKeys, key);
            if (index < 0)
                throw new InvalidDataException($"Missing legacy continent label for {key}.");
            return LegacyTitleGameSettings.Localize(labels.continentLabels[index], key switch
            {
                "NorthAmerica" => "North America",
                "SouthAmerica" => "South America",
                _ => key
            });
        }

        internal string NationLabel(string code, string chinese) => LegacyTitleGameSettings.English
            ? Nations.FirstOrDefault(nation => nation.Code == code)?.Name ?? code : chinese;

        internal string DisplayNation(string code, string fallback) => LegacyTitleGameSettings.English
            ? Nations.FirstOrDefault(nation => nation.Code == code)?.Name ?? fallback
            : LegacyOpeningPlayerEditView.ChineseNation(code, fallback);

        public string SensitiveName => labels.sensitiveName;

        public bool IsSensitive(string value) =>
            value == SensitiveName || sensitiveNames.Contains(value) ||
            sensitiveNames.Contains(value.ToLower()) || sensitiveNames.Contains(value.ToUpper());

        private static TextAsset Load(string name) =>
            Resources.Load<TextAsset>(ResourcePath + name) ??
            throw new FileNotFoundException($"Missing club creation configuration '{ResourcePath}{name}'.");
    }
}
