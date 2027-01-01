using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyRosterFoldout;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Stage = ESportsClub.Club.LegacyOpeningTraining.PotentialStage;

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

            // Reuse the original request row, including its extra height while a goal is in progress.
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
                row.rect.Find("request").gameObject.SetActive(false);
                row.progress.text = string.Empty;
                ShowGoalLabels(row, goal.ClaimId, growth);
            }
            noPotential.SetActive(goals.Count == 0);
            SetHeight(goalRows, goalHeight);
            Layout(goalsSection);
            evaluation.ResizeExpanded(headerHeight + Layout(evaluationContent));
            ShowTraits(member.Growth.Traits);
        }

        private void ShowGoalLabels(GoalRow row, int? claimId, LegacyStarterGrowthRules.Catalog growth)
        {
            Fit(row.category);
            Fit(row.difficulty);
            if (claimId is int id)
            {
                var claim = growth.GetClaimDisplay(id);
                int category = Array.FindIndex(claimLabels, label => label.category == claim.Category);
                if (category < 0 || claim.Difficulty < 0 || claim.Difficulty >= difficultyLabels.Length)
                    throw new InvalidOperationException($"Missing original label for potential goal {id}.");
                row.category.text = Localize(claimLabels[category].label, claim.Category switch
                {
                    "PersonalData" => "Stats",
                    "TeamMember" => "Player",
                    _ => claim.Category
                });
                row.difficulty.text = Localize(difficultyLabels[claim.Difficulty], EnglishDifficulty[claim.Difficulty]);
                row.difficultyBackground.color = difficultyColors[claim.Difficulty];
            }
            else
            {
                // A hidden goal and an empty generated claim both use the original unknown labels.
                row.category.text = row.difficulty.text = Localize(unknown, "Unknown");
                row.difficultyBackground.color = difficultyColors[2];
            }
        }

        internal void BindScoutedEvaluation(Transform section, Font font, LegacyStarterRoster.Starter draft,
            LegacyOpeningLeague league, LegacyOpeningScouting.Report report)
        {
            var content = (RectTransform)section.Find("content");
            var upgrade = (RectTransform)content.Find("upgrade");
            var list = (RectTransform)upgrade.Find("futureContent");
            var goals = draft.Growth.PotentialGoals;
            var scale = league.RatingMagnification;
            var current = content.Find("current");
            current.GetComponent<Text>().text = Localize("当前评分", "Current rating");
            ShowRating(current.Find("overall"), report.Knowledge > 0,
                draft.GetPotentialRating(scale), draft.GetOverallRating(scale));
            upgrade.Find("futureText/futureText (1)").GetComponent<Text>().text = Localize("未来潜力", "Potential rating");
            var empty = upgrade.Find("futureText/NoEvaluation").GetComponent<Text>();
            // UITeamMemberEvaluation keeps one masked row per claim even with zero knowledge.
            int goalCount = goals.Count;
            empty.gameObject.SetActive(goalCount == 0);
            empty.text = Localize("暂无潜力目标", "No potential goals");
            Fit(empty);

            // UITeamMemberEvaluation reveals the value and the condition independently.
            int known = (int)(report.Potential * goalCount);
            float height = 0;
            for (int i = 0; i < list.childCount || i < goalCount; i++)
            {
                var row = i < list.childCount ? (RectTransform)list.GetChild(i) :
                    (RectTransform)Instantiate(list.GetChild(0), list, false);
                row.gameObject.SetActive(i < goalCount);
                if (i >= goalCount)
                    continue;
                var goal = goals[i];
                var main = row.Find("main");
                row.anchoredPosition = new Vector2(0, -height);
                height += row.sizeDelta.y;
                row.Find("request").gameObject.SetActive(false);
                main.Find("tip").GetComponent<Text>().text = string.Empty;
                ShowRating(main.Find("overall"), report.Potential >= .1f,
                    (float)goal.Target / draft.Abilities.Count * scale, 0);
                ShowGoalLabels(new GoalRow
                {
                    category = main.Find("type").GetComponent<Text>(),
                    difficulty = main.Find("difficulty").GetComponent<Text>(),
                    difficultyBackground = main.Find("bg").GetComponent<Image>()
                }, i < known ? goal.ClaimId : null, league.GrowthRules);
            }
            SetHeight(list, height);
            Layout(upgrade);
            section.GetComponentInChildren<LegacyRosterFoldout>(true).ResizeExpanded(headerHeight + Layout(content));

            void ShowRating(Transform strip, bool visible, float potential, float value)
            {
                strip.gameObject.SetActive(visible);
                var mask = strip.parent.Find("Unknown Rating");
                if (mask != null)
                    mask.gameObject.SetActive(!visible);
                if (visible)
                {
                    LegacyRosterStars.Bind(strip).Show(potential, value);
                    return;
                }
                if (mask != null)
                {
                    mask.GetComponent<Text>().text = Localize("未知", "Unknown");
                    return;
                }
                var original = (RectTransform)strip;
                var text = LegacyOpeningScheduleView.Label("Unknown Rating", strip.parent, font,
                    Localize("未知", "Unknown"), 18, original.anchorMin, original.anchorMax, TextAnchor.MiddleCenter);
                text.rectTransform.sizeDelta = new Vector2(133, 30);
                text.rectTransform.anchoredPosition = original.anchoredPosition;
            }
        }

        internal void ShowPotential(LegacyOpeningTraining training, LegacyOpeningLeague.LeagueMember member)
        {
            var state = training.PotentialFor(member.Id);
            for (int index = 0; index < member.Draft.Growth.PotentialGoals.Count; index++)
            {
                var row = rows[index];
                string progress = index < state.level ? Localize("已突破", "Done") :
                    state.stage is Stage.Closed or Stage.Expired ? Localize("已结束", "Closed") :
                    index != state.level ? "" : state.stage switch
                    {
                        Stage.Offered => Localize("待答复", "Reply"),
                        Stage.Active => training.ProgressText(state),
                        Stage.Success => Localize("已达成", "Met"),
                        _ => ""
                    };
                if (progress.Length > 0)
                {
                    Fit(row.progress);
                    row.progress.text = progress;
                }
                if (index != state.level || state.stage != Stage.Active)
                    continue;

                var request = row.rect.Find("request").GetComponent<Text>();
                request.text = training.DescribePotential(member, state);
                request.gameObject.SetActive(true);
                float height = Mathf.Max(30, Mathf.Ceil(request.preferredHeight) + 4);
                SetHeight(request.rectTransform, height);
                for (int next = index + 1; next < member.Draft.Growth.PotentialGoals.Count; next++)
                    rows[next].rect.anchoredPosition += Vector2.down * height;
                SetHeight(goalRows, goalRows.sizeDelta.y + height);
                Layout(goalsSection);
                evaluation.ResizeExpanded(headerHeight + Layout(evaluationContent));
            }
        }

        private static void Fit(Text label)
        {
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = Math.Max(16, label.fontSize);
        }

        // Compact labels for the original 80-unit column. STRINGS.UI.STAFF_DETAIL.POTENTIAL_CLAIM_DIFFICULTY0..5.
        private static readonly string[] EnglishDifficulty = { "Very easy", "Easy", "Normal", "Hard", "Very hard", "Extreme" };

        private static string EnglishTrait(int id) => id switch
        {
            1 => "Lazy", 2 => "Just a Job", 3 => "Diligent", 4 => "Pro Trainee",
            11 => "Nightclub Regular", 12 => "Romantic", 13 => "Fashion Insider", 14 => "Rap Fan",
            15 => "Lead Street Dancer", 16 => "Anime Lover", 17 => "Soul Singer", 18 => "Instant Noodle Fan",
            21 => "Cup Trash Talker",
            _ => throw new InvalidOperationException($"Missing English trait {id}.")
        };

        internal string TraitName(int id)
        {
            int label = Array.FindIndex(traitLabels, entry => entry.id == id);
            if (label < 0)
                throw new InvalidOperationException($"Missing original name for characteristic {id}.");
            return Localize(traitLabels[label].label, EnglishTrait(id));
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

                traits[i].text = TraitName(ids[i]);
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
