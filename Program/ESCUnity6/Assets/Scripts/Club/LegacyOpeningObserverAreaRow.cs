using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningObserverAreaRow : MonoBehaviour
    {
        [SerializeField] private Text competition, expertise;
        [SerializeField] private Image icon, background;

        internal void Show(Sprite logo, string competitionName, string level, Color color)
        {
            icon.sprite = logo;
            competition.text = competitionName;
            expertise.text = level;
            background.color = color;
        }
    }
}
