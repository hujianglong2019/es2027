using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningObserverAreaRow : MonoBehaviour
    {
        [SerializeField] private Text competition, expertise;
        [SerializeField] private Image icon, background;

        private static void Fit(Text label, string caption)
        {
            label.resizeTextMaxSize = label.fontSize;
            label.resizeTextMinSize = 11;
            label.resizeTextForBestFit = true;
            label.text = caption;
        }

        internal void Show(Sprite logo, string competitionName, string level, Color color,
            RectTransform popup, string description)
        {
            icon.sprite = logo;
            Fit(competition, competitionName);
            Fit(expertise, level);
            background.color = color;
            var target = transform.Find("hint");
            if (!target.TryGetComponent<LegacyOpeningTrainingHint>(out var hint))
                hint = target.gameObject.AddComponent<LegacyOpeningTrainingHint>();
            hint.BindText(popup, description, null);
        }
    }
}
