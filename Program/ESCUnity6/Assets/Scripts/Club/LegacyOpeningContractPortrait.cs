using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal static class LegacyOpeningContractPortrait
    {
        internal static void Show(Transform head, LegacyStarterRoster.Identity person)
        {
            var face = LegacyRosterPortraits.ResolveFace(person.Figure);
            bool custom = !string.IsNullOrEmpty(person.CustomFigure);
            SetLayer("head", custom ? LegacyRosterPortraits.ResolvePlayer(person.CustomFigure) : face.Head);
            SetLayer("hair", custom ? null : face.Hair);
            SetLayer("bread", custom ? null : face.Beard);
            SetLayer("glass", custom ? null : face.Glasses);

            void SetLayer(string path, Sprite sprite)
            {
                var image = head.Find(path).GetComponent<Image>();
                image.sprite = sprite;
                image.enabled = sprite != null;
            }
        }
    }
}
