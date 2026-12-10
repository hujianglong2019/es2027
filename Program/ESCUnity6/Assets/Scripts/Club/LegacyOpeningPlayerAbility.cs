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

        internal void Show(LegacyOpeningLeague.LeagueMember member, LegacyOpeningLeague league)
        {
            var draft = member.Draft;
            if (draft.Abilities.Count != values.Length)
                throw new InvalidOperationException("The selected player does not have the original five ability values.");

            experience.Show(member.Experience, draft.Growth.ExperienceMax);
            for (int i = 0; i < values.Length; i++)
                values[i].text = ((int)draft.Abilities[i]).ToString(CultureInfo.InvariantCulture);

            // Opening morale is normal: the original ability display has no morale modifier.
            polygon.Show(draft.Abilities);
            float magnification = league.RatingMagnification;
            rating.Show(draft.GetPotentialRating(magnification), draft.GetOverallRating(magnification));
            bool hasHeroes = league.GameType == LegacyOpeningConfig.Game.MOBA;
            heroPool.gameObject.SetActive(hasHeroes);
            if (hasHeroes)
                heroPool.Show(draft.Development, league.DevelopmentRules);
        }
    }
}
