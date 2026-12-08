namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private LegacyOpeningTrainingView training;
        private LegacyOpeningHomeNav trainingNav;

        private void OpenTraining()
        {
            if (advancing != null || DraftOpen || training?.IsOpen == true)
                return;
            CloseScouting();
            CloseFacility();
            CloseRoster();
            CloseBusiness();
            finance?.Close();
            schedule?.Close();
            cupView?.Close();
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            pregame?.Close();
            email.SetSelected(false);
            pregameNav.SetSelected(false);
            training ??= new LegacyOpeningTrainingView(transform, funds.font,
                () => CheckpointChanged?.Invoke(currentDate), CloseTraining);
            trainingNav.SetSelected(true);
            training.Show(league, currentDate);
        }

        private void CloseTraining()
        {
            training?.Close();
            trainingNav?.SetSelected(false);
        }
    }
}
