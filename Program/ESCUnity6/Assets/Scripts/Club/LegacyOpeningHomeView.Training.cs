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
            }, () =>
            {
                if (advancing != null || DraftOpen || health?.IsOpen != true)
                    return;
                health.Close();
                OpenFacility();
                facility?.ShowRehabPlan();
            });
            health.Show(league, currentDate);
        }

        private void OpenMemberTraining(int memberId)
        {
            OpenTraining();
            if (training?.IsOpen == true)
                training.FocusPlayer(memberId);
        }

        private void OpenTraining()
        {
            if (advancing != null || DraftOpen || FpsPanelOpen || training?.IsOpen == true)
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
                () => CheckpointChanged?.Invoke(currentDate), CloseTraining, OpenTrainingReports, () => OpenPlayerResearch(),
                draftBoardPrefab, OpenTrainingContract, OpenTeamRelationsForPlayer);
            trainingNav.SetSelected(true);
            training.Show(league, currentDate);
            StartTrainingTutorial();
        }

        private void OpenTrainingContract(LegacyOpeningLeague.LeagueMember player, bool listing, bool terminate)
        {
            CloseTraining();
            OpenMailPlayerProfile(player);
            returnToRetirementMail = false;
            OpenRosterContract(player, listing, terminate);
        }

        private void OpenTrainingResult(int memberId, System.DateTime completed)
        {
            OpenTraining();
            if (training?.IsOpen == true)
                training.ShowResult(memberId, completed);
        }

        private void OpenTrainingReports()
        {
            OpenMailboxForDay(false, teamOnly: true, trainee: training.SelectedLetter);
        }

        private void CloseTraining()
        {
            CancelPanelTutorial(LegacyManagerTutorial.Sequence.Training);
            research?.Close();
            fpsResearchView?.Close();
            training?.Close();
            trainingNav?.SetSelected(false);
        }
    }
}
