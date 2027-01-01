using UnityEngine;
using Campaign = ESportsClub.Club.LegacyOpeningStaffRecruitment.Campaign;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private LegacyOpeningStaffCenterView staffCenter;
        private CanvasGroup staffOfferMailbox;
        private float mailboxOpacity;

        private LegacyOpeningStaffCenterView GetStaffCenter() => staffCenter ??=
            new LegacyOpeningStaffCenterView(transform, funds.font, () =>
            {
                OnClubMailSettlement();
                mailbox?.RefreshStaffCandidates();
                mailbox?.RefreshStaffUnlock();
            }, OpenScouting)
            {
                OfferVisibilityChanged = visible =>
                {
                    if (visible && staffOfferMailbox == null && mailbox != null && mailbox.gameObject.activeInHierarchy)
                    {
                        if (!mailbox.TryGetComponent(out staffOfferMailbox))
                            staffOfferMailbox = mailbox.gameObject.AddComponent<CanvasGroup>();
                        mailboxOpacity = staffOfferMailbox.alpha;
                        staffOfferMailbox.alpha = 0;
                    }
                    else if (!visible && staffOfferMailbox != null)
                    {
                        staffOfferMailbox.alpha = mailboxOpacity;
                        staffOfferMailbox = null;
                    }
                },
                InvestigationRequested = (analyst, id) =>
                {
                    if (advancing != null || DraftOpen || recruitment?.IsOpen == true)
                        return;
                    OpenRecruitment();
                    if (league.Scouting.Prospect(id) is { } prospect)
                        recruitment.ShowProspect(prospect);
                    else
                        recruitment.ShowRivalReport(analyst, id);
                }
            };

        internal void OpenTeamStaffCenter()
        {
            if (teamHome?.IsOpen != true || teamHome.TeamId != league.PlayerTeam.Id || staffCenter?.IsOpen == true)
                return;
            float position = teamHome.MemberScrollPosition;
            OpenStaffCenter();
            if (staffCenter?.IsOpen == true)
                staffCenter.OnDismissed = () =>
                {
                    OpenTeamHome();
                    if (teamHome.IsOpen)
                    {
                        Canvas.ForceUpdateCanvases();
                        teamHome.MemberScrollPosition = position;
                    }
                };
        }

        private void OpenStaffCenter()
        {
            if (advancing != null || DraftOpen || staffCenter?.IsOpen == true)
                return;
            CloseScouting();
            CloseRoster();
            CloseFacility();
            CloseBusiness();
            CloseTraining();
            CloseSocialPanels();
            finance?.Close();
            schedule?.Close();
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            email.SetSelected(false);
            GetStaffCenter().Show(league, currentDate);
        }

        private void OpenStaffCandidateDetails(Campaign recruitment, int staffId)
        {
            if (advancing == null && !DraftOpen)
                GetStaffCenter().OpenCandidateProfile(league, currentDate, recruitment, staffId);
        }

        private void OpenStaffCandidateContract(Campaign recruitment, int staffId)
        {
            if (advancing != null || DraftOpen)
                return;
            GetStaffCenter().OpenOffer(league, currentDate, recruitment, staffId);
        }

        private void OpenUnlockedStaff(LegacyOpeningStaffRecruitment.Method method)
        {
            if (advancing != null || DraftOpen) return;
            var center = GetStaffCenter();
            if (method == null) center.Show(league, currentDate);
            else center.ShowRecruitment(league, currentDate, method.Role, method.Id);
        }

        private void OpenStaffContractProfile(int staffId)
        {
            if (advancing == null && !DraftOpen)
                GetStaffCenter().OpenProfile(league, currentDate, staffId);
        }
    }
}
