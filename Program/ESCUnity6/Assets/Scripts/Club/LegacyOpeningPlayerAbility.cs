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

        internal void Show(LegacyOpeningLeague.LeagueMember member, float magnification)
        {
            var draft = member.Draft;
            if (draft.Abilities.Count != values.Length)
                throw new InvalidOperationException("The selected player does not have the original MOBA ability count.");

            experience.Show(member.Experience, draft.Growth.ExperienceMax);
            for (int i = 0; i < values.Length; i++)
                values[i].text = ((int)draft.Abilities[i]).ToString(CultureInfo.InvariantCulture);

            // Opening morale is normal: the original ability display has no morale modifier.
            polygon.Show(draft.Abilities);
            rating.Show(draft.GetPotentialRating(magnification), draft.GetOverallRating(magnification));
        }
    }
}
