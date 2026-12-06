using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningCoachView : MonoBehaviour
    {
        [Serializable]
        private struct Label
        {
            public string key, text;
        }

        [Serializable]
        private sealed class Section
        {
            public LegacyOpeningCoachRow template;
            public LegacyRosterFoldout foldout;
            public float rowHeight;
            private readonly List<LegacyOpeningCoachRow> rows = new();

            public void Show<T>(IReadOnlyList<T> entries, Action<LegacyOpeningCoachRow, T> present)
            {
                if (rows.Count == 0)
                    rows.Add(template);
                while (rows.Count < entries.Count)
                    rows.Add(Instantiate(template, template.transform.parent, false));

                for (int i = 0; i < rows.Count; i++)
                {
                    if (i < entries.Count)
                        present(rows[i], entries[i]);
                    rows[i].gameObject.SetActive(i < entries.Count);
                }

                foldout.ResizeExpanded(37 + entries.Count * rowHeight, reset: true);
            }
        }

        [SerializeField] private Section training, activities;
        [SerializeField] private Label[] localizedLabels;
        private Dictionary<string, string> labels;
        private Sprite[] trainingLogos, activityLogos;

        internal void Show(LegacyOpeningStaff coach)
        {
            if (labels == null)
            {
                labels = localizedLabels.ToDictionary(label => label.key, label => label.text);
                trainingLogos = Resources.LoadAll<Sprite>("UI/UITrainingLogo/TrainingLogo");
                activityLogos = Resources.LoadAll<Sprite>("UI/common2");
            }

            training.Show(coach.TrainingPlans, (row, plan) =>
                row.ShowTraining(Logo(trainingLogos, plan.Icon), TrainingName(plan), plan.Positions.Select(Position).ToArray()));
            activities.Show(coach.TeamActivities, (row, activity) =>
                row.ShowActivity(Logo(activityLogos, activity.Icon), Localize(activity.NameKey), Localize(activity.DescriptionKey)));
        }

        private string TrainingName(LegacyOpeningCoachOptions.TrainingPlan plan)
        {
            const string prefix = "STRINGS.CONFIG.TRAINING.";
            string level = string.Format(CultureInfo.InvariantCulture, Localize(prefix + "LEVEL"),
                plan.NameLevel.ToString(CultureInfo.InvariantCulture));
            string name = Position(plan.NamePosition) + level + "-" + Localize(prefix + "TYPE_" + plan.NameType.ToUpperInvariant());
            return plan.NameBuffer.Length == 0 ? name :
                name + "(" + Localize(prefix + "BUFFER_" + plan.NameBuffer.ToUpperInvariant()) + ")";
        }

        private string Position(string position) => Localize("STRINGS.CONFIG.POSITION_MOBA." + position.ToUpperInvariant());

        private string Localize(string key) => labels.TryGetValue(key, out string value) ? value :
            throw new InvalidOperationException($"Missing original coach option label '{key}'.");

        private static Sprite Logo(Sprite[] atlas, string key) => atlas.FirstOrDefault(sprite => sprite.name == key) ??
            throw new InvalidOperationException($"Missing original coach option sprite '{key}'.");
    }
}
