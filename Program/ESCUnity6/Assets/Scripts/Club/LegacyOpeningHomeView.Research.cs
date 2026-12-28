namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private LegacyOpeningMobaResearchView research;
        private LegacyOpeningFpsResearchView fpsResearchView;
        private bool ResearchOpen => research?.IsOpen == true || fpsResearchView?.IsOpen == true;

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
            fpsResearchView ??= new LegacyOpeningFpsResearchView(transform, funds.font, OnClubMailSettlement, () =>
            {
                fpsResearchView.Close();
                training?.PauseForResearch(false);
            }, OpenTrainingContract, OpenTeamRelationsForPlayer);
            training?.PauseForResearch(true);
            fpsResearchView.Show(league, currentDate, projectId);
        }

        private void OpenMobaResearch(int? projectId)
        {
            if (advancing != null || DraftOpen)
                return;
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            email.SetSelected(false);
            research ??= new LegacyOpeningMobaResearchView(transform, funds.font, draftBoardPrefab,
                OnClubMailSettlement, ReturnFromResearch, OpenTrainingContract, OpenTeamRelationsForPlayer, () =>
                {
                    ReturnFromResearch();
                    OpenTraining();
                });
            training?.PauseForResearch(true);
            research.Show(league, currentDate, projectId);
        }

        private void ReturnFromResearch()
        {
            research.Close();
            training?.PauseForResearch(false);
        }
    }
}
