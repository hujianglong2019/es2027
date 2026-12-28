using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningObserverArea : MonoBehaviour
    {
        [Serializable]
        private struct Label
        {
            public string key, text;
        }

        [SerializeField] private LegacyOpeningObserverAreaRow template;
        [SerializeField] private LegacyRosterFoldout foldout;
        [SerializeField] private float baseHeight, rowHeight;
        [SerializeField] private Label[] competitionNames;
        [SerializeField] private string[] expertiseLabels;
        [SerializeField] private Color[] expertiseColors;

        private readonly List<LegacyOpeningObserverAreaRow> rows = new();
        private Dictionary<string, Sprite> logos;
        private Dictionary<string, string> names;
        private static readonly string[] EnglishExpertise = { "Practical Type", "Balance Type", "Potential Type" };

        internal void Show(IReadOnlyList<LegacyOpeningStaff.ScoutingArea> areas)
        {
            if (rows.Count == 0)
            {
                rows.Add(template);
                logos = Resources.LoadAll<Sprite>("UI/league_logos").ToDictionary(sprite => sprite.name);
                names = competitionNames.ToDictionary(label => label.key, label => label.text);
            }

            while (rows.Count < areas.Count)
                rows.Add(Instantiate(template, template.transform.parent, false));

            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].gameObject.SetActive(i < areas.Count);
                if (i >= areas.Count)
                    continue;
                var area = areas[i];
                if (!logos.TryGetValue(area.Icon, out var logo))
                    throw new InvalidOperationException($"Missing original scouting league icon for {area.CompetitionId}.");
                // The opening prefab only carries the five MOBA Challenger League names.
                string league = names.TryGetValue(area.NameKey, out string name)
                    ? LegacyMobaEnglish.Resolve(area.NameKey, name) : area.DisplayName;
                int expertise = area.Expertise - 1;
                rows[i].Show(logo, league,
                    LegacyTitleGameSettings.Localize(expertiseLabels[expertise], EnglishExpertise[expertise]), expertiseColors[expertise]);
            }

            foldout.ResizeExpanded(baseHeight + rowHeight * areas.Count, reset: true);
        }
    }
}
