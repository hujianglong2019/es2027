namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private LegacyOpeningHomeNav teamRelationsNav, communicationNav;
        private LegacyOpeningTeamRelationsView teamRelations;
        private LegacyOpeningCommunicationView communication;

        private bool SocialPanelOpen => teamRelations?.IsOpen == true || communication?.IsOpen == true;

        private void OpenTeamRelations()
        {
            if (advancing != null || DraftOpen || teamRelations?.IsOpen == true)
                return;

            PrepareSocialPanel();
            teamRelations ??= new LegacyOpeningTeamRelationsView(transform, funds.font, OnClubMailSettlement, CloseSocialPanels, OpenSalaryDialogue);
            teamRelations.Show(league, currentDate);
            teamRelationsNav.SetSelected(true);
        }

        private void OpenCommunication() => OpenCommunication(null);

        private void OpenCommunication(int? offerId)
        {
            if (advancing != null || DraftOpen || communication?.IsOpen == true)
                return;

            PrepareSocialPanel();
            communication ??= new LegacyOpeningCommunicationView(transform, funds.font, draftBoardPrefab.Localize,
                OnClubMailSettlement, CloseSocialPanels);
            communication.Show(league, currentDate, offerId);
            communicationNav.SetSelected(true);
        }

        private void PrepareSocialPanel()
        {
            CloseSocialPanels();
            CloseScouting();
            CloseFacility();
            CloseRoster();
            CloseBusiness();
            CloseTraining();
            finance?.Close();
            schedule?.Close();
            cupView?.Close();
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            CloseFpsPregame();
            pregame?.Close();
            email.SetSelected(false);
            pregameNav.SetSelected(false);
        }

        private void CloseSocialPanels()
        {
            teamRelations?.Close();
            communication?.Close();
            teamRelationsNav?.SetSelected(false);
            communicationNav?.SetSelected(false);
        }
    }
}
