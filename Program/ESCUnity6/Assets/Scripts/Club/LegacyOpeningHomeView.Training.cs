namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private LegacyOpeningTrainingView training;
        private LegacyOpeningHomeNav trainingNav;
        private LegacyOpeningHealthView health;

        private void OpenHealth()
        {
            if (advancing != null || DraftOpen || health?.IsOpen == true)
                return;
            CloseFacility();
            CloseRoster();
            CloseTraining();
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            email.SetSelected(false);
            health ??= new LegacyOpeningHealthView(transform, funds.font, () => health.Close(), () =>
            {
                RefreshBalance();
                UpdateUnread();
                CheckpointChanged?.Invoke(currentDate);
            });
            health.Show(league, currentDate);
        }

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
                () => CheckpointChanged?.Invoke(currentDate), CloseTraining, OpenMobaResearch);
            trainingNav.SetSelected(true);
            training.Show(league, currentDate);
        }

        private void CloseTraining()
        {
            research?.Close();
            training?.Close();
            trainingNav?.SetSelected(false);
        }
    }
}
