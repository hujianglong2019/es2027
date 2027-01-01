namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private LegacyOpeningHomeNav teamRelationsNav, communicationNav;
        private LegacyOpeningTeamRelationsView teamRelations;
        private LegacyOpeningLeague.LeagueTeam lineupBeforeRelations;
        private int rosterProfileId;
        private LegacyOpeningCommunicationView communication;
        private bool relationsFromCommunication;

        private bool SocialPanelOpen => teamRelations?.IsOpen == true || communication?.IsOpen == true;

        private void OpenTeamRelations() => OpenTeamRelationsForPlayer(0);

        internal void InspectTacticsMood(int memberId)
        {
            if (pregame == null || !pregame.isActiveAndEnabled || SocialPanelOpen)
                return;
            OpenTeamRelationsForPlayer(memberId);
            if (teamRelations?.IsOpen == true)
                pregame.InspectRelations(true);
        }

        private void OpenTeamRelationsForPlayer(int memberId)
        {
            if (advancing != null || DraftOpen || teamRelations?.IsOpen == true)
                return;

            if (memberId == 0)
                PrepareSocialPanel();
            lineupBeforeRelations = roster != null && roster.gameObject.activeInHierarchy ? league.PlayerTeam : null;
            rosterProfileId = returnToTeamHome && roster != null ? roster.ProfileMemberId ?? memberId : memberId;
            teamRelations ??= new LegacyOpeningTeamRelationsView(transform, funds.font, OnClubMailSettlement,
                CloseTeamRelations, OpenSalaryDialogue, OpenLineupDialogue);
            teamRelations.ShowFocused(league, currentDate, memberId);
            teamRelationsNav.SetSelected(true);
        }

        private void CloseTeamRelations()
        {
            if (relationsFromCommunication)
            {
                relationsFromCommunication = false;
                teamRelations.Close();
                teamRelationsNav.SetSelected(false);
                communication.ReturnFromRelations();
                communicationNav.SetSelected(true);
                return;
            }
            CloseSocialPanels();
            contractMarketView?.RefreshAfterConcern();
            if (teamHome?.IsOpen == true)
            {
                teamHome.RefreshAfterProfile();
                if (returnToTeamHome && roster != null && roster.ProfileOnly)
                {
                    teamHome.PositionForProfile(true);
                    teamHome.SelectMember(rosterProfileId);
                    roster.AllowTeamSelection(teamHome.MemberViewport);
                }
            }
            if (roster == null || !roster.gameObject.activeInHierarchy)
                return;
            if (lineupBeforeRelations == league.PlayerTeam)
            {
                roster.RefreshPlayerEmotion();
                return;
            }
            // A replacement can move the player whose emotion we opened to the bench.
            roster.RefreshPlayerEdits();
            foreach (var player in league.AllPlayerMembers)
                if (player.Id == rosterProfileId)
                {
                    roster.ShowMailMemberDetail(player);
                    break;
                }
        }

        private bool communicationFromMail;

        private void InspectCommunicationMood(int memberId)
        {
            if (communication?.InspectedMember != memberId || teamRelations?.IsOpen == true)
                return;
            OpenTeamRelationsForPlayer(memberId);
            if (teamRelations?.IsOpen != true)
                return;
            relationsFromCommunication = true;
            communication.Close();
            communicationNav.SetSelected(false);
        }

        private bool BrowseCommunicationRelations(ClubPage destination)
        {
            if (destination == ClubPage.Communication && relationsFromCommunication)
            {
                CloseTeamRelations();
                return true;
            }
            if (destination == ClubPage.Relations && communication?.InspectedMember is int memberId)
            {
                InspectCommunicationMood(memberId);
                return relationsFromCommunication;
            }
            return false;
        }

        private void OpenCommunication() => OpenCommunication(null);

        private void OpenCommunication(int? offerId)
        {
            if (advancing != null || DraftOpen || communication?.IsOpen == true)
                return;

            bool fromMail = offerId.HasValue && mailbox != null && mailbox.gameObject.activeInHierarchy;
            PrepareSocialPanel();
            communicationFromMail = fromMail;
            communication ??= new LegacyOpeningCommunicationView(transform, funds.font, draftBoardPrefab.Localize,
                OnClubMailSettlement, CloseCommunicationPage, InspectCommunicationMood);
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

        private void CloseCommunicationPage()
        {
            bool restoreLetter = communicationFromMail;
            CloseSocialPanels();
            if (!restoreLetter || mailbox == null) return;
            mailbox.gameObject.SetActive(true);
            mailbox.RefreshCommunicationLetter();
            email.SetSelected(true);
        }

        private void CloseSocialPanels()
        {
            relationsFromCommunication = false;
            communicationFromMail = false;
            teamRelations?.Close();
            pregame?.InspectRelations(false);
            communication?.Close();
            teamRelationsNav?.SetSelected(false);
            communicationNav?.SetSelected(false);
        }
    }
}
