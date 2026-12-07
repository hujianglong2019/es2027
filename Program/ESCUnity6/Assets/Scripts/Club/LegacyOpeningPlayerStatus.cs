using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningPlayerStatus : MonoBehaviour
    {
        [Serializable]
        private struct EnduranceColor
        {
            public int max;
            public Color color;
        }

        [Serializable]
        private struct EnduranceMorale
        {
            public int above, morale;
        }

        [SerializeField] private RectTransform segment;
        [SerializeField] private Image moraleIcon;
        [SerializeField] private float segmentStep;
        [SerializeField] private EnduranceColor[] enduranceColors;
        [SerializeField] private EnduranceMorale[] enduranceMorale;

        private readonly List<Image> fills = new();
        internal void Show(LegacyStarterRoster.Starter member)
        {
            if (fills.Count == 0)
                fills.Add(segment.GetChild(0).GetComponent<Image>());
            // Opening generation and rerolls both call ResetEndurance, so all segments are full.
            int endurance = member.Growth.Endurance;
            int colorIndex = Array.FindIndex(enduranceColors, entry => endurance <= entry.max);
            Color color = enduranceColors[colorIndex < 0 ? enduranceColors.Length - 1 : colorIndex].color;
            while (fills.Count < endurance)
            {
                var cell = Instantiate(segment, segment.parent, false);
                cell.anchoredPosition = segment.anchoredPosition + new Vector2(segmentStep * fills.Count, 0);
                fills.Add(cell.GetChild(0).GetComponent<Image>());
            }
            for (int i = 0; i < fills.Count; i++)
            {
                fills[i].transform.parent.gameObject.SetActive(i < endurance);
                fills[i].color = color;
            }

            ShowMorale(member);
        }

        internal int GetOpeningMorale(LegacyStarterRoster.Starter member)
        {
            int endurance = member.Growth.Endurance;
            // The new member's base morale and calm emotion contribute zero.
            foreach (var band in enduranceMorale)
            {
                if (endurance > band.above)
                    return band.morale;
            }
            return 0;
        }

        internal void ShowMorale(LegacyStarterRoster.Starter member)
        {
            (Color tint, float rotation) = GetOpeningMorale(member) switch
            {
                >= 7 => (Color.green, 0f),
                >= 3 => (new Color(0.5f, 1, 0), -45f),
                > -3 => (new Color(1, 1, 0), -90f),
                > -5 => (new Color(1, 0.5f, 0), -135f),
                _ => (Color.red, -180f)
            };
            moraleIcon.color = tint;
            moraleIcon.rectTransform.localEulerAngles = new Vector3(0, 0, rotation);
        }

    }
}
