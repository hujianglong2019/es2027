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

        private Button profileButton;
        private Color normalColor;
        internal Button Change => change;

        internal void BindProfile(UnityEngine.Events.UnityAction open)
        {
            profileButton = GetComponent<Button>();
            profileButton.interactable = true;
            normalColor = profileButton.colors.normalColor;
            profileButton.onClick.AddListener(open);
        }

        internal void SetSelected(bool selected)
        {
            var colors = profileButton.colors;
            colors.normalColor = selected ? colors.pressedColor : normalColor;
            profileButton.colors = colors;
        }

        internal void Show(LegacyStarterRoster.Starter member, DateTime day, float magnification, string lane,
            Func<string, string> positionLabel, bool misplaced, float moraleAdjustment)
        {
            card.Show(member, day, magnification, positionLabel);
            status.Show(member, moraleAdjustment);
            lineupPosition.text = lane;
            wrongPosition.SetActive(misplaced);
        }
    }
}
