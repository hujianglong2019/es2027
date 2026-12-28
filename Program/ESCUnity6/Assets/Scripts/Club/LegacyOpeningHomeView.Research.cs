namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private LegacyOpeningMobaResearchView research;
        private LegacyOpeningFpsResearchView fpsResearchView;

        private void OpenMobaResearch() => OpenMobaResearch(null);

        private void OpenPlayerResearch(int? projectId = null)
        {
            if (league.GameType != LegacyOpeningConfig.Game.FPS)
            {
                OpenMobaResearch(projectId);
                return;
            }
            if (advancing != null || FpsPanelOpen)
                return;
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            email.SetSelected(false);
            fpsResearchView ??= new LegacyOpeningFpsResearchView(transform, funds.font, OnClubMailSettlement);
            fpsResearchView.Show(league, currentDate, projectId);
        }

        private void OpenMobaResearch(int? projectId)
        {
            if (advancing != null || DraftOpen)
                return;
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            email.SetSelected(false);
            research ??= new LegacyOpeningMobaResearchView(transform, funds.font, draftBoardPrefab.Localize,
                OnClubMailSettlement, () => research.Close());
            research.Show(league, currentDate, projectId);
        }
    }
}
