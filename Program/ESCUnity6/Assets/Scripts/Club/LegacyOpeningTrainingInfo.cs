using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningTrainingInfo : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private Text title, age, duration;
        [SerializeField] private Text[] positionTags, abilities;
        [SerializeField] private LegacyRosterSegmentedBar[] effects;
        [SerializeField] private GameObject enduranceMarker, experienceMarker;
        private readonly List<GameObject> endurance = new(), experience = new();

        internal void Show(LegacyOpeningCoachOptions.TrainingPlan plan, Sprite logo, string name, string days,
            IReadOnlyList<string> positions, IReadOnlyList<string> abilityNames)
        {
            if (plan.MainFocus.Count > abilities.Length)
                throw new InvalidOperationException($"Training plan {plan.Id} exceeds the original MOBA ability rows.");
            icon.sprite = logo;
            title.text = name;
            age.text = FormattableString.Invariant($"{plan.MinAge}-{plan.MaxAge}");
            duration.text = days;
            LegacyOpeningCoachRow.ShowPositions(positionTags, positions, name);
            ShowMarkers(endurance, enduranceMarker, plan.EnduranceCost);
            ShowMarkers(experience, experienceMarker, plan.ExperienceCost);

            var ordered = plan.MainFocus.OrderBy(id => id).ToArray();
            for (int i = 0; i < abilities.Length; i++)
            {
                abilities[i].gameObject.SetActive(i < ordered.Length);
                effects[i].gameObject.SetActive(i < ordered.Length);
                if (i >= ordered.Length)
                    continue;
                abilities[i].text = abilityNames[ordered[i] - 1];
                effects[i].Show(plan.Effects[i] / 5f);
            }
        }

        private static void ShowMarkers(List<GameObject> markers, GameObject template, int count)
        {
            if (markers.Count == 0)
                markers.Add(template);
            while (markers.Count < count)
                markers.Add(Instantiate(template, template.transform.parent, false));
            for (int i = 0; i < markers.Count; i++)
                markers[i].SetActive(i < count);
        }
    }
}
