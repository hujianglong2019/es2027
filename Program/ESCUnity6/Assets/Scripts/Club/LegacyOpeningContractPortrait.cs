using UnityEngine;

namespace ESportsClub.Club
{
    internal static class LegacyOpeningContractPortrait
    {
        internal static void Show(Transform head, LegacyStarterRoster.Identity person) =>
            LegacyRosterFaceView.Bind(head).Show(person.Figure, person.CustomFigure ?? "");
    }
}
