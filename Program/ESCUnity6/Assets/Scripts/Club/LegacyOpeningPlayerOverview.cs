using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyRosterFoldout;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningPlayerOverview : MonoBehaviour
    {
        [Serializable]
        private struct GoalRow
        {
            public LegacyRosterStars stars;
            public Text category, difficulty, progress;
            public Image difficultyBackground;
            public RectTransform rect;
        }

        [Serializable]
        private struct ClaimLabel
        {
            public string category, label;
        }

        [Serializable]
        private struct TraitLabel
        {
            public int id;
            public string label;
        }

        [SerializeField] private LegacyRosterFoldout evaluation, characteristics;
        [SerializeField] private LegacyRosterStars currentRating;
        [SerializeField] private RectTransform evaluationContent, goalsSection, goalRows, traitContent, traitRows, traitTemplate;
        [SerializeField] private GameObject noPotential;
        [SerializeField] private GoalRow[] rows;
        [SerializeField] private string[] difficultyLabels;
        [SerializeField] private Color[] difficultyColors;
        [SerializeField] private ClaimLabel[] claimLabels;
        [SerializeField] private TraitLabel[] traitLabels;
        [SerializeField] private string unknown;
        [SerializeField] private float headerHeight, traitGap;

        private readonly List<Text> traits = new();

        internal void Show(LegacyStarterRoster.Starter member, float magnification, LegacyStarterGrowthRules.Catalog growth)
        {
            currentRating.Show(member.GetPotentialRating(magnification), member.GetOverallRating(magnification));
            var goals = member.Growth.PotentialGoals;
            if (goals.Count > rows.Length)
                throw new InvalidOperationException($"Opening player template {member.TemplateId} has too many potential goals.");

            float goalHeight = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                row.rect.gameObject.SetActive(i < goals.Count);
                if (i >= goals.Count)
                    continue;

                var goal = goals[i];
                row.rect.anchoredPosition = new Vector2(0, -goalHeight);
                goalHeight += row.rect.sizeDelta.y;
                row.stars.Show((float)goal.Target / member.Abilities.Count * magnification, 0);
                row.progress.text = string.Empty;
                if (goal.ClaimId is int id)
                {
                    var claim = growth.GetClaimDisplay(id);
                    int category = Array.FindIndex(claimLabels, label => label.category == claim.Category);
                    if (category < 0 || claim.Difficulty < 0 || claim.Difficulty >= difficultyLabels.Length)
                        throw new InvalidOperationException($"Missing original label for potential goal {id}.");
                    row.category.text = claimLabels[category].label;
                    row.difficulty.text = difficultyLabels[claim.Difficulty];
                    row.difficultyBackground.color = difficultyColors[claim.Difficulty];
                }
                else
                {
                    // The old generator leaves ID 0 when there is no candidate; retain the rating, not a fictional task.
                    row.category.text = row.difficulty.text = unknown;
                    row.difficultyBackground.color = difficultyColors[2];
                }
            }
            noPotential.SetActive(goals.Count == 0);
            SetHeight(goalRows, goalHeight);
            Layout(goalsSection);
            evaluation.ResizeExpanded(headerHeight + Layout(evaluationContent));
            ShowTraits(member.Growth.Traits);
        }

        private void ShowTraits(IReadOnlyList<int> ids)
        {
            if (traits.Count == 0)
                traits.Add(traitTemplate.GetComponentInChildren<Text>());
            while (traits.Count < ids.Count)
                traits.Add(Instantiate(traitTemplate, traitRows, false).GetComponentInChildren<Text>());

            float height = 0;
            for (int i = 0; i < traits.Count; i++)
            {
                var row = (RectTransform)traits[i].transform.parent;
                row.gameObject.SetActive(i < ids.Count);
                if (i >= ids.Count)
                    continue;

                int label = Array.FindIndex(traitLabels, entry => entry.id == ids[i]);
                if (label < 0)
                    throw new InvalidOperationException($"Missing original name for characteristic {ids[i]}.");
                traits[i].text = traitLabels[label].label;
                row.anchoredPosition = new Vector2(0, -height);
                height += row.sizeDelta.y + traitGap;
            }
            SetHeight(traitRows, ids.Count == 0 ? 0 : height - traitGap);
            characteristics.ResizeExpanded(headerHeight + Layout(traitContent));
        }

        private static float Layout(RectTransform rect)
        {
            // The trait background stretches over the list and is not one of its rows.
            float y = 0;
            foreach (RectTransform child in rect)
            {
                if (!child.gameObject.activeSelf || child.anchorMin.y != child.anchorMax.y)
                    continue;
                child.anchoredPosition = new Vector2(child.anchoredPosition.x, -y);
                y += child.sizeDelta.y;
            }
            SetHeight(rect, y);
            return y;
        }
    }
}
