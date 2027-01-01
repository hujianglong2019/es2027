using System.Collections.Generic;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        // UIManager.Last / Next keep the forward branch. Closing a page removes just the
        // current entry. Keep page identities rather than delegates to old saves or mail.
        private enum ClubPage
        {
            Home, Inbox, Calendar, Finance, Team, Facility, Business, Scouting,
            Staff, Training, Relations, Communication, Pregame
        }

        private readonly List<ClubPage> pageHistory = new();
        private int historyPosition = -1;
        private Button previousPage, nextPage;

        // Full-window tints should intercept clicks on the scene, but leave the two
        // original HUD strips available. Modal children still block all input.
        internal static void FitPageBackdrop(Image backdrop)
        {
            backdrop.raycastPadding = new UnityEngine.Vector4(0, 64, 0, 58);
        }

        private void BindPageHistory()
        {
            previousPage = transform.Find("Btn_UILast").GetComponent<Button>();
            nextPage = transform.Find("Btn_UINext").GetComponent<Button>();
            previousPage.onClick.AddListener(() => MoveInHistory(-1));
            nextPage.onClick.AddListener(() => MoveInHistory(1));
            ClearPageHistory();
        }

        private void ClearPageHistory()
        {
            pageHistory.Clear();
            historyPosition = -1;
            if (previousPage != null)
                previousPage.interactable = nextPage.interactable = false;
        }

        private ClubPage CurrentHistoryPage =>
            historyPosition < 0 ? ClubPage.Home : pageHistory[historyPosition];

        private ClubPage VisiblePage()
        {
            if (mailbox != null && mailbox.isActiveAndEnabled) return ClubPage.Inbox;
            if (business?.IsOpen == true || leagueBusiness?.IsOpen == true ||
                publicityView?.IsOpen == true || endorsementView?.IsOpen == true) return ClubPage.Business;
            if (finance?.IsOpen == true) return ClubPage.Finance;
            if (schedule?.IsOpen == true) return ClubPage.Calendar;
            if (staffCenter?.IsOpen == true) return ClubPage.Staff;
            if (facility?.IsOpen == true) return ClubPage.Facility;
            if (training?.IsOpen == true) return ClubPage.Training;
            if (scouting?.IsOpen == true || marketFromHome && recruitment?.IsOpen == true) return ClubPage.Scouting;
            if (communication?.IsOpen == true) return ClubPage.Communication;
            if (teamRelations?.IsOpen == true) return ClubPage.Relations;
            if (teamHome?.IsOpen == true) return ClubPage.Team;
            if ((fpsPregame != null && fpsPregame.activeInHierarchy) ||
                (pregame != null && pregame.isActiveAndEnabled)) return ClubPage.Pregame;
            return ClubPage.Home;
        }

        // Dialogs, payment returns and live matches own their close actions. The arrows
        // must never bypass a modal or start a match as a side effect of browsing.
        // A parked MOBA draft is resumed from today's calendar. CanLeaveCareer already
        // blocks the visible draft board, as well as the live runner and FPS intermissions.
        private bool CanBrowsePages => league != null && worldFinal == null && CanLeaveCareer && mobaReplay == null &&
            !returnToRenewalMail && !rosterContractMember.HasValue && clubPause?.activeInHierarchy != true &&
            managerTutorial?.BlocksInput != true && appearanceDialogue?.IsOpen != true &&
            businessFixture == null && business?.ComparingOffers != true && returnToCampaign == null &&
            mailbox?.ReturnToCupSponsors == null &&
            roster?.gameObject.activeInHierarchy != true && health?.IsOpen != true &&
            (recruitment?.IsOpen != true || marketFromHome && recruitment.CanUsePageHistory) &&
            mobaResult?.IsOpen != true && cupView?.IsOpen != true && !ResearchOpen;

        private void UpdatePageHistory()
        {
            if (previousPage == null)
                return;
            bool enabled = CanBrowsePages;
            if (enabled)
            {
                var visible = VisiblePage();
                if (visible != CurrentHistoryPage)
                {
                    if (historyPosition >= 0 && (visible == ClubPage.Home ||
                        historyPosition > 0 && pageHistory[historyPosition - 1] == visible))
                    {
                        // X, including a child page whose own close callback already restored its parent.
                        pageHistory.RemoveAt(historyPosition--);
                        if (visible == ClubPage.Home && historyPosition >= 0)
                            ReopenHistoryPage(CurrentHistoryPage);
                    }
                    else
                        RecordPage(visible);
                }
                enabled = CanBrowsePages;
            }
            previousPage.interactable = enabled && historyPosition >= 0;
            nextPage.interactable = enabled && historyPosition + 1 < pageHistory.Count;
        }

        private void RecordPage(ClubPage page)
        {
            if (page == ClubPage.Home || CurrentHistoryPage == page)
                return;
            int first = historyPosition + 1;
            if (first < pageHistory.Count)
                pageHistory.RemoveRange(first, pageHistory.Count - first);
            pageHistory.Add(page);
            historyPosition = first;
        }

        private void FromClubBar(ClubPage destination, System.Action open)
        {
            if (!CanBrowsePages)
            {
                // Tutorials keep the original handlers. A modal or live match owns its own close path.
                if (managerTutorial?.BlocksInput == true)
                    open();
                return;
            }
            var current = VisiblePage();
            // UIGameMain.OnClickMainBtn, OpenCalendar and OpenFinance reset the stack.
            // The team badge and actions inside a page (e.g. a letter) push on top of it.
            if (destination == ClubPage.Team)
                RecordPage(current);
            else
                ClearPageHistory();
            if (current != destination)
                LeaveHistoryPage(current);
            open();
            RecordPage(VisiblePage());
            UpdatePageHistory();
        }

        private void MoveInHistory(int step)
        {
            int target = historyPosition + step;
            if (!CanBrowsePages || target < -1 || target >= pageHistory.Count ||
                CurrentHistoryPage != VisiblePage())
                return;
            if (target >= 0 && BrowseCommunicationRelations(pageHistory[target]))
            {
                historyPosition = target;
                UpdatePageHistory();
                return;
            }
            LeaveHistoryPage(CurrentHistoryPage);
            historyPosition = target;
            ReopenHistoryPage(CurrentHistoryPage);
            UpdatePageHistory();
        }

        private void LeaveHistoryPage(ClubPage page)
        {
            switch (page)
            {
                case ClubPage.Inbox:
                    mailbox.gameObject.SetActive(false);
                    email.SetSelected(false);
                    break;
                case ClubPage.Business:
                    if (businessSourceMail != null && historyPosition > 0 &&
                        pageHistory[historyPosition - 1] == ClubPage.Inbox)
                        ExitBusiness();
                    else
                        CloseBusiness();
                    break;
                case ClubPage.Finance: finance.Close(); break;
                case ClubPage.Calendar: schedule.Close(); break;
                case ClubPage.Staff: staffCenter.Close(); break;
                case ClubPage.Facility: CloseFacility(); break;
                case ClubPage.Scouting: CloseScouting(); break;
                case ClubPage.Training: CloseTraining(); break;
                case ClubPage.Relations:
                case ClubPage.Communication: CloseSocialPanels(); break;
                case ClubPage.Team: CloseRoster(); break;
                case ClubPage.Pregame:
                    CloseFpsPregame();
                    pregame?.Close();
                    pregameNav.SetSelected(false);
                    continueButton.gameObject.SetActive(true);
                    break;
            }
        }

        private void ReopenHistoryPage(ClubPage page)
        {
            switch (page)
            {
                // Do not select or auto-confirm a new letter just by returning to the inbox.
                case ClubPage.Inbox:
                    mailbox.gameObject.SetActive(true);
                    mailbox.transform.SetAsLastSibling();
                    email.SetSelected(true);
                    UpdateUnread();
                    break;
                case ClubPage.Business: OpenBusiness(null); break;
                case ClubPage.Finance: OpenFinance(); break;
                case ClubPage.Calendar: OpenSchedule(); break;
                case ClubPage.Staff: OpenStaffCenter(); break;
                case ClubPage.Facility: OpenFacility(); break;
                case ClubPage.Scouting: OpenTransferCenter(); break;
                case ClubPage.Training: OpenTraining(); break;
                case ClubPage.Relations: OpenTeamRelations(); break;
                case ClubPage.Communication: OpenCommunication(); break;
                case ClubPage.Team: OpenTeamHome(); break;
                case ClubPage.Pregame: OpenPregame(); break;
            }
        }
    }
}
