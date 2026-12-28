namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private LegacyOpeningAppearanceDialogueView appearanceDialogue;

        private void RefreshAppearanceDialogue()
        {
            if (appearanceDialogue == null && System.Linq.Enumerable.Any(league.TeamRelations.PlayerDialogues))
                appearanceDialogue = CreatePlayerDialogueView();
            appearanceDialogue?.Refresh(league);
        }

        private LegacyOpeningAppearanceDialogueView CreatePlayerDialogueView() =>
            new(this, funds.font, () =>
            {
                OnClubMailSettlement();
                teamRelations?.RefreshConcerns();
            });

        private void OpenSalaryDialogue(int memberId)
        {
            appearanceDialogue ??= CreatePlayerDialogueView();
            appearanceDialogue.OpenSalary(league, memberId);
        }

        private void OpenLineupDialogue(int memberId)
        {
            appearanceDialogue ??= CreatePlayerDialogueView();
            appearanceDialogue.OpenLineup(league, memberId);
        }
    }
}
