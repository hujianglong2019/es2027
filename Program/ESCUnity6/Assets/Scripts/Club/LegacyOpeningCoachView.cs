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
        [SerializeField] private LegacyOpeningTrainingInfo trainingInfo;
        [SerializeField] private LegacyOpeningActivityInfo activityInfo;
        [SerializeField] private string dayLabel, allRelationships;
        [SerializeField] private string[] abilityNames, relationshipNames;
        private Dictionary<string, string> labels;
        private Sprite[] trainingLogos, activityLogos;
        private RectTransform infoAnchor;
        private static LegacyOpeningCoachView trainingLabelSource;

        private static LegacyOpeningCoachView TrainingLabelSource => trainingLabelSource != null ? trainingLabelSource :
            trainingLabelSource = Resources.Load<LegacyTeamInitView>("UI/Club/team_init")
                .GetComponentInChildren<LegacyOpeningCoachView>(true);

        internal static string TrainingPlanName(LegacyOpeningCoachOptions.TrainingPlan plan) =>
            TrainingLabelSource.TrainingName(plan);

        internal static IReadOnlyList<string> TrainingAbilityNames => TrainingLabelSource.abilityNames;

        internal static string TrainingPositionName(string position) => TrainingLabelSource.Position(position);

        internal static string TeamActivityLabel(string key) => LegacyOpeningTeamActivityCard.Localize(key);

        internal void Show(LegacyOpeningStaff coach)
        {
            HideInfo();
            trainingLogos ??= Resources.LoadAll<Sprite>("UI/UITrainingLogo/TrainingLogo");
            activityLogos ??= Resources.LoadAll<Sprite>("UI/common2");

            training.Show(coach.TrainingPlans, ShowPlanRow);
            activities.Show(coach.TeamActivities, ShowActivityRow);
        }

        private void ShowPlanRow(LegacyOpeningCoachRow row, LegacyOpeningCoachOptions.TrainingPlan plan)
        {
            var logo = Logo(trainingLogos, plan.Icon);
            string name = TrainingName(plan);
            string[] positions = plan.Positions.Select(Position).ToArray();
            row.ShowTraining(logo, name, positions);
            row.BindInfo(anchor =>
            {
                trainingInfo.Show(plan, logo, name, FormattableString.Invariant($"{plan.Days} {dayLabel}"), positions, abilityNames);
                Present((RectTransform)trainingInfo.transform, anchor);
            }, HideFrom);
        }

        private void ShowActivityRow(LegacyOpeningCoachRow row, LegacyOpeningCoachOptions.TeamActivity activity)
        {
            var logo = Logo(activityLogos, activity.Icon);
            string name = Localize(activity.NameKey), summary = Localize(activity.DescriptionKey);
            row.ShowActivity(logo, name, summary);
            row.BindInfo(anchor =>
            {
                string relationships = activity.Scope.Count == relationshipNames.Length ? allRelationships :
                    string.Join(",", activity.Scope.Select(relation => relationshipNames[relation + 2]));
                activityInfo.Show(activity, logo, name, summary, relationships,
                    FormattableString.Invariant($"{activity.Days}{dayLabel}"));
                Present((RectTransform)activityInfo.transform, anchor);
            }, HideFrom);
        }

        private void Present(RectTransform popup, RectTransform anchor)
        {
            HideInfo();
            var home = popup.parent;
            var camera = anchor.GetComponentInParent<Canvas>().worldCamera;
            Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, anchor.position);
            Vector2 corner = point.y > Screen.height / 2f ? Vector2.one : Vector2.right;
            popup.SetParent(anchor, false);
            popup.anchorMin = popup.anchorMax = popup.pivot = corner;
            popup.anchoredPosition = Vector2.zero;
            popup.SetParent(home, true);
            popup.SetAsLastSibling();
            KeepOnScreen(popup, camera);
            infoAnchor = anchor;
            popup.gameObject.SetActive(true);
        }

        private static void KeepOnScreen(RectTransform popup, Camera camera)
        {
            Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, popup.TransformPoint(popup.rect.min));
            Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, popup.TransformPoint(popup.rect.max));
            var offset = new Vector2(
                Mathf.Max(0, -min.x) - Mathf.Max(0, max.x - Screen.width),
                Mathf.Max(0, -min.y) - Mathf.Max(0, max.y - Screen.height));
            if (offset != Vector2.zero && RectTransformUtility.ScreenPointToWorldPointInRectangle(popup,
                RectTransformUtility.WorldToScreenPoint(camera, popup.position) + offset, camera, out var position))
                popup.position = position;
        }

        private void HideFrom(RectTransform anchor)
        {
            if (infoAnchor == anchor)
                HideInfo();
        }

        private void OnDisable() => HideInfo();

        private void HideInfo()
        {
            infoAnchor = null;
            trainingInfo.gameObject.SetActive(false);
            activityInfo.gameObject.SetActive(false);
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

        private string Position(string position) => Array.IndexOf(LegacyStarterRoster.FpsSlots, position) >= 0
            ? LegacyOpeningFpsPresentation.RoleLabel(position)
            : Localize("STRINGS.CONFIG.POSITION_MOBA." + position.ToUpperInvariant());

        private string Localize(string key)
        {
            labels ??= localizedLabels.ToDictionary(label => label.key, label => label.text);
            return labels.TryGetValue(key, out string value) ? value :
                throw new InvalidOperationException($"Missing original coach option label '{key}'.");
        }

        private static Sprite Logo(Sprite[] atlas, string key) => atlas.FirstOrDefault(sprite => sprite.name == key) ??
            throw new InvalidOperationException($"Missing original coach option sprite '{key}'.");
    }
}
