namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private LegacyOpeningAppearanceDialogueView appearanceDialogue;

        private void RefreshAppearanceDialogue()
        {
            if (appearanceDialogue == null && System.Linq.Enumerable.Any(league.TeamRelations.AppearanceDialogues))
                appearanceDialogue = new LegacyOpeningAppearanceDialogueView(this, funds.font, OnClubMailSettlement);
            appearanceDialogue?.Refresh(league);
        }
    }
}
