using System;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaTacticsRow : MonoBehaviour
    {
        [SerializeField] private LegacyRosterCard card;
        [SerializeField] private LegacyOpeningPlayerStatus status;
        [SerializeField] private Text lineupPosition;
        [SerializeField] private GameObject wrongPosition;
        [SerializeField] private Button change;

        internal Button Change => change;

        internal void Show(LegacyStarterRoster.Starter member, LegacyOpeningLeague league, string lane,
            Func<string, string> positionLabel, bool misplaced, float moraleAdjustment)
        {
            card.Show(member, league.OpeningDate, league.RatingMagnification, positionLabel);
            status.Show(member, moraleAdjustment);
            lineupPosition.text = lane;
            wrongPosition.SetActive(misplaced);
        }
    }
}
