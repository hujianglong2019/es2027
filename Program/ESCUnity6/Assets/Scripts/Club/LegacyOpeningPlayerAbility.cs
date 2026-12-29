using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningPlayerAbility : MonoBehaviour
    {
        [SerializeField] private LegacyRosterExperienceBar experience;
        [SerializeField] private LegacyRosterAbilityPolygon polygon;
        [SerializeField] private LegacyRosterStars rating;
        [SerializeField] private Text[] values;
        [SerializeField] private LegacyOpeningHeroPool heroPool;

        private static readonly string[] ChineseFps = { "枪法", "身法", "意识", "反应", "战术能力" };
        private static readonly string[] EnglishFps = { "Aim", "Agility", "Awareness", "Reaction", "Tactics" };
        internal static readonly string[] EnglishMoba = { "Solo kills", "Teamfights", "Farming", "Awareness", "Judgment" };
        internal static string[] FpsLabels => LegacyTitleGameSettings.English ? EnglishFps : ChineseFps;
        private string[] mobaLabels;

        internal bool IsHeroSection(GameObject section) => section == heroPool.gameObject;

        internal void Show(LegacyOpeningLeague.LeagueMember member, LegacyOpeningLeague league)
        {
            var draft = member.Draft;
            if (draft.Abilities.Count != values.Length)
                throw new InvalidOperationException("The selected player does not have the original five ability values.");

            experience.Show(member.Experience, draft.Growth.ExperienceMax);
            bool hasHeroes = league.GameType == LegacyOpeningConfig.Game.MOBA;
            mobaLabels ??= Array.ConvertAll(values, value => value.transform.parent.GetComponent<Text>()?.text);
            for (int i = 0; i < values.Length; i++)
            {
                values[i].text = ((int)draft.Abilities[i]).ToString(CultureInfo.InvariantCulture);
                if (values[i].transform.parent.TryGetComponent<Text>(out var label))
                {
                    LegacyTitleGameSettings.FitCaption(label);
                    label.text = !hasHeroes ? FpsLabels[i] : LegacyTitleGameSettings.English ? EnglishMoba[i] : mobaLabels[i];
                }
            }

            // Opening morale is normal: the original ability display has no morale modifier.
            polygon.Show(draft.Abilities);
            float magnification = league.RatingMagnification;
            rating.Show(draft.GetPotentialRating(magnification), draft.GetOverallRating(magnification));
            if (hasHeroes)
                heroPool.Show(draft.Development, league.DevelopmentRules);
        }
    }
}
