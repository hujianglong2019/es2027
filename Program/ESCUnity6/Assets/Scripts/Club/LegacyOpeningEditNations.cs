using System;
using System.Linq;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    [Serializable]
    internal struct LegacyOpeningNationLabel
    {
        public string code, label;
    }

    internal sealed class LegacyOpeningEditNations
    {
        private readonly Dropdown continent, nation;
        private readonly LegacyCreateClubConfig config;
        private readonly (string Code, string Label)[][] groups;

        internal LegacyOpeningEditNations(LegacyCreateClubConfig config, LegacyOpeningNationLabel[] labels,
            Dropdown continent, Dropdown nation)
        {
            this.continent = continent;
            this.nation = nation;
            this.config = config;
            var lookup = labels.ToDictionary(entry => entry.code, entry => entry.label, StringComparer.Ordinal);
            groups = config.Continents.Select(key => config.Nations.Where(entry => entry.Continent == key)
                .Select(entry => (entry.Code, Label: lookup[entry.Code])).OrderBy(entry => entry.Label).ToArray()).ToArray();
            continent.ClearOptions();
            continent.AddOptions(config.Continents.Select(config.ContinentLabel).ToList());
            continent.onValueChanged.AddListener(index => Populate(index, 0));
        }

        internal string Code => groups[continent.value][nation.value].Code;
        internal string FirstCode => groups[0][0].Code;
        internal bool Contains(string code) => groups.Any(entries => entries.Any(entry => entry.Code == code));

        internal void Show(string code)
        {
            for (int i = 0; i < config.Continents.Length; i++)
                continent.options[i].text = config.ContinentLabel(config.Continents[i]);
            for (int i = 0; i < groups.Length; i++)
            {
                int index = Array.FindIndex(groups[i], entry => entry.Code == code);
                if (index < 0)
                    continue;
                continent.SetValueWithoutNotify(i);
                continent.RefreshShownValue();
                Populate(i, index);
                return;
            }
            throw new InvalidOperationException($"Missing original editor nationality '{code}'.");
        }

        private void Populate(int group, int selection)
        {
            nation.ClearOptions();
            nation.AddOptions(groups[group].Select(entry => config.NationLabel(entry.Code, entry.Label)).ToList());
            nation.SetValueWithoutNotify(selection);
            nation.RefreshShownValue();
        }
    }
}
