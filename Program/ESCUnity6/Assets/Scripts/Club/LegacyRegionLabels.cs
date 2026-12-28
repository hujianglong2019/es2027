using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ESportsClub.Club
{
    // Region strings are also legacy save, RNG and transfer-filter keys. Only translate at the UI boundary.
    public static class LegacyRegionLabels
    {
        private sealed class Catalog
        {
            internal readonly Dictionary<(string Nation, string Region), (string Chinese, string English)> Labels = new();
            internal readonly HashSet<string> Regions = new(StringComparer.Ordinal);

            internal Catalog()
            {
                const string path = "Configuration/LegacyCreateClub/region-labels";
                var source = Resources.Load<TextAsset>(path) ??
                    throw new FileNotFoundException($"Missing region labels '{path}'.");
                using var input = new StringReader(source.text);
                while (input.ReadLine() is { } line)
                {
                    // Nation code, original key, Simplified Chinese and optional English spelling correction.
                    var columns = line.Split('\t');
                    if (columns.Length is < 3 or > 4 || string.IsNullOrWhiteSpace(columns[2]))
                        throw new InvalidDataException("Malformed club region translation.");
                    Labels.Add((columns[0], columns[1]), (columns[2], columns.Length == 4 ? columns[3] : columns[1]));
                    Regions.Add(columns[1]);
                }
            }
        }

        private static readonly Lazy<Catalog> Names = new(() => new Catalog());

        public static string Display(string nation, string region)
        {
            string key = region?.Trim() ?? "";
            return Names.Value.Labels.TryGetValue((nation, key), out var labels)
                ? LegacyTitleGameSettings.Localize(labels.Chinese, labels.English) : key;
        }

        internal static string Origin(string label, string nation, string region)
        {
            if (string.IsNullOrWhiteSpace(region))
                return label;
            // The original player editor changes nationality without choosing a new home region.
            string key = region.Trim();
            if (Names.Value.Regions.Contains(key) && !Names.Value.Labels.ContainsKey((nation, key)))
                return label;
            return $"{label} · {Display(nation, key)}";
        }

        internal static string OriginalSave(string nation, string region)
        {
            string label = LegacyTitleGameSettings.English ? nation :
                LegacyOpeningPlayerEditView.ChineseNation(nation, nation);
            return Origin(label, nation, region);
        }
    }
}
