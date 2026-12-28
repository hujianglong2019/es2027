using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaLineupRow : MonoBehaviour
    {
        [SerializeField] private Text position;
        [SerializeField] private TMP_Text nickname;
        [SerializeField] private LegacyRosterFaceView face;
        [SerializeField] private LegacyRosterStars stars;
        [SerializeField] private LegacyOpeningPlayerStatus status;

        internal void Show(LegacyStarterRoster.Starter member, string lane, float magnification, bool showEndurance, bool injured,
            float moraleAdjustment)
        {
            var identity = member.PlayerIdentity;
            position.text = lane;
            nickname.richText = false;
            nickname.text = injured ? identity.Nickname + LegacyTitleGameSettings.Localize(" · 伤病", " · Injured") : identity.Nickname;
            face.Show(identity.Figure, identity.CustomFigure);
            stars.Show(member.GetPotentialRating(magnification), member.GetOverallRating(magnification));
            if (showEndurance)
                status.Show(member, moraleAdjustment);
            else
                status.ShowMorale(member, moraleAdjustment);
        }
    }
}
