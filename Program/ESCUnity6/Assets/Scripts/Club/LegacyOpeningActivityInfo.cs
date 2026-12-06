using System;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningActivityInfo : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private Text title, description, relationships, members, duration, cost;
        [SerializeField] private LegacyRosterSegmentedBar effect, risk;

        internal void Show(LegacyOpeningCoachOptions.TeamActivity activity, Sprite logo, string name, string summary,
            string requiredRelationships, string days)
        {
            icon.sprite = logo;
            title.text = name;
            description.text = summary;
            relationships.text = requiredRelationships;
            members.text = activity.MinMembers == activity.MaxMembers
                ? FormattableString.Invariant($"{activity.MinMembers}")
                : FormattableString.Invariant($"{activity.MinMembers}-{activity.MaxMembers}");
            duration.text = days;
            cost.text = FormattableString.Invariant($"${activity.Cost:N0}");
            effect.Show(activity.Effect / 5f);
            risk.Show(activity.Risk / 5f);
        }
    }
}
