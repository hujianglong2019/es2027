using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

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
        [SerializeField] private Image help;
        [SerializeField] private LegacyRosterFoldout foldout;
        [SerializeField] private float baseHeight, rowHeight;
        [SerializeField] private Label[] competitionNames;
        [SerializeField] private string[] expertiseLabels;
        [SerializeField] private Color[] expertiseColors;

        private readonly List<LegacyOpeningObserverAreaRow> rows = new();
        private Dictionary<string, Sprite> logos;
        private Dictionary<string, string> names;
        private static readonly string[] EnglishExpertise = { "Practical", "Balanced", "Potential" };
        private LegacyOpeningClubTip divisionHint;
        private RectTransform typeHint;

        private string LabelFor(int index) => Localize(expertiseLabels[index], EnglishExpertise[index]);

        private static string Description(int index) => index switch
        {
            0 => Localize("通常能直接上场，提升空间较小。", "These players are often ready to play but have less room to grow."),
            1 => Localize("当前能力和潜力较为均衡。", "These players usually balance current ability and potential."),
            2 => Localize("潜力高，通常需要先培养再上场。", "These players have more potential but usually need training before they can compete."),
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };

        private void BindHints()
        {
            // The detail panel sits outside the scrolling viewport, as in UIStaffDetail.
            var panel = (RectTransform)GetComponentInParent<LegacyOpeningStaffDetail>(true).transform;
            var font = help.transform.parent.GetComponent<Text>().font;
            var button = help.gameObject.AddComponent<Button>();
            button.targetGraphic = help;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            divisionHint = LegacyOpeningClubTip.Bind(button, panel, font, "Observer Division");
            typeHint = LegacyOpeningTrainingHint.Create(panel, font, "Observer Type Hint");
        }

        internal void Show(IReadOnlyList<LegacyOpeningStaff.ScoutingArea> areas)
        {
            if (rows.Count == 0)
            {
                BindHints();
                rows.Add(template);
                logos = Resources.LoadAll<Sprite>("UI/league_logos").ToDictionary(sprite => sprite.name);
                names = competitionNames.ToDictionary(label => label.key, label => label.text);
            }

            string section = Localize("赛区决定分析师去哪里寻找选手。类型影响更容易找到哪类选手。",
                "The region determines where the analyst scouts. The type affects which players they tend to find.");
            for (int i = 0; i < expertiseLabels.Length; i++)
                section += "\n\n" + LabelFor(i) + " · " + Description(i);
            divisionHint.SetText(Localize("了解程度", "Division Knowledge"), section);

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
                rows[i].Show(logo, league, LabelFor(expertise), expertiseColors[expertise], typeHint, Description(expertise));
            }

            foldout.ResizeExpanded(baseHeight + rowHeight * areas.Count, reset: true);
        }
    }
}
