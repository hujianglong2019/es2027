namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private LegacyOpeningMobaResearchView research;
        private LegacyOpeningFpsResearchView fpsResearchView;
        private bool ResearchOpen => research?.IsOpen == true || fpsResearchView?.IsOpen == true;

        private bool returnToResearchLetter;

        private void OpenMobaResearch() => OpenMobaResearch(null);

        private void OpenResearchFromMail(int id)
        {
            if (advancing != null || DraftOpen || FpsPanelOpen || ResearchOpen)
                return;
            OpenPlayerResearch(id);
            returnToResearchLetter = ResearchOpen;
        }

        private void OpenResearchRemoval(int id)
        {
            if (advancing != null || DraftOpen || FpsPanelOpen || ResearchOpen)
                return;
            if (league.GameType == LegacyOpeningConfig.Game.FPS)
            {
                var result = league.FpsResearch.Find(id);
                if (!league.FpsResearch.CanMakeRoom(result))
                    return;
                OpenPlayerResearch();
                fpsResearchView.MakeRoom(result);
            }
            else
            {
                var result = System.Linq.Enumerable.FirstOrDefault(league.MobaResearch.Projects, project => project.Id == id);
                if (!league.MobaResearch.CanMakeRoom(result))
                    return;
                OpenMobaResearch();
                research.MakeRoom(result);
            }
            returnToResearchLetter = true;
        }

        private void RestoreResearchLetter()
        {
            if (!returnToResearchLetter)
                return;
            returnToResearchLetter = false;
            mailbox.gameObject.SetActive(true);
            email.SetSelected(true);
            mailbox.RefreshResearchLetter();
        }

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
                RestoreResearchLetter();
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
            RestoreResearchLetter();
        }
    }
}
