using System;
using UnityEngine;
using static ESportsClub.Club.LegacyOpeningBusinessView;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        internal bool CanLeaveCareer => advancing == null && !IsMobaMatchRunning && fpsSpectator == null && fpsResult == null && fpsMapDraft == null && !DraftOpen;

        internal void AddCareerMenuButton(Action leave) =>
            AddButton("Return to Career Menu", transform, funds.font, "主菜单",
                new Vector2(0.895f, 0.93f), new Vector2(0.98f, 0.983f), () => leave());
    }
}
