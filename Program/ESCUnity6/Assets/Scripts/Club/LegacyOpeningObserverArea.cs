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
                if (!logos.TryGetValue(area.Icon, out var logo) || !names.TryGetValue(area.NameKey, out string name))
                    throw new InvalidOperationException($"Missing original scouting league icon or label for {area.CompetitionId}.");
                int expertise = area.Expertise - 1;
                rows[i].Show(logo, name, expertiseLabels[expertise], expertiseColors[expertise]);
            }

            foldout.ResizeExpanded(baseHeight + rowHeight * areas.Count, reset: true);
        }
    }
}
