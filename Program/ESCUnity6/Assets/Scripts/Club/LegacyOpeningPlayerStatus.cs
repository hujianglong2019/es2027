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

        [SerializeField] private Button toggle;
        [SerializeField] private RectTransform arrow, segment;
        [SerializeField] private Image moraleIcon;
        [SerializeField] private float collapsedHeight, expandedHeight, segmentStep;
        [SerializeField] private EnduranceColor[] enduranceColors;
        [SerializeField] private EnduranceMorale[] enduranceMorale;

        private readonly List<Image> fills = new();
        private RectTransform panel;
        private bool expanded = true;

        private void Awake()
        {
            panel = (RectTransform)transform;
            fills.Add(segment.GetChild(0).GetComponent<Image>());
            SetExpanded(true);
            toggle.onClick.AddListener(() => SetExpanded(!expanded));
        }

        private void Update()
        {
            var size = panel.sizeDelta;
            float height = Mathf.MoveTowards(size.y, expanded ? expandedHeight : collapsedHeight, 50f);
            if (size.y != height)
                panel.sizeDelta = new Vector2(size.x, height);
        }

        internal void Show(LegacyStarterRoster.Starter member)
        {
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

            // The new member's base morale and calm emotion contribute zero.
            int morale = 0;
            foreach (var band in enduranceMorale)
            {
                if (endurance <= band.above)
                    continue;
                morale = band.morale;
                break;
            }
            (Color tint, float rotation) = morale switch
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

        private void SetExpanded(bool show)
        {
            expanded = show;
            arrow.localEulerAngles = new Vector3(0, 0, show ? 270 : 0);
        }
    }
}
