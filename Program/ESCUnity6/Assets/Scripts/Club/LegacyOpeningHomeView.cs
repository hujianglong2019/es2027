using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView : MonoBehaviour
    {
        [Serializable]
        private sealed class Navigation
        {
            public string name;
            public Sprite icon;
        }

        [SerializeField] private Text date, weekday, funds, credit, cupPoints;
        [SerializeField] private string[] weekdayLabels;
        [SerializeField] private Color green, yellow, red;
        [SerializeField] private LegacyClubBadgeView clubBadge;
        [SerializeField] private LegacyOpeningHomeNav navTemplate;
        [SerializeField] private Navigation[] navigation;
        [SerializeField] private Button continueButton, financeButton;
        [SerializeField] private LegacyOpeningMailbox mailboxPrefab;
        [SerializeField] private LegacyOpeningMobaOverview pregamePrefab;
        [SerializeField] private LegacyOpeningMobaDraftBoard draftBoardPrefab;
        [SerializeField] private LegacyTeamInitView rosterPrefab;
        [SerializeField] private Button dateButton;

        private LegacyOpeningLeague league;
        private LegacyOpeningHomeNav email, pregameNav, staffNav, constructionNav, scoutingNav;
        private LegacyOpeningMailbox mailbox;
        private LegacyOpeningMobaOverview pregame;
        private LegacyOpeningMobaDraftBoard draftBoard;
        private LegacyTeamInitView roster;
        private LegacyOpeningFinanceView finance;
        private LegacyOpeningFacilityView facility;
        private LegacyOpeningScheduleView schedule;
        private LegacyOpeningCupView cupView;
        private LegacyOpeningMobaResultView mobaResult;
        private LegacyOpeningMobaSpectatorView mobaSpectator;
        private LegacyMobaPlayback mobaPlayback;
        private LegacyOpeningScoutingView scouting;
        private LegacyOpeningBusinessView business;
        private LegacyOpeningPublicityView publicityView;
        private LegacyOpeningEndorsementView endorsementView;
        private LegacyOpeningLeagueSponsorView leagueBusiness;
        private LegacyOpeningHomeNav businessNav;
        private CanvasGroup draftInputLock;
        private Coroutine advancing, matchCoroutine;
        private LegacyOpeningMobaMatchRunner matchRunner;
        private LegacyOpeningMobaMatchRun matchRun;
        private DateTime currentDate;
        private Predicate<LegacyOpeningLeague.PlayerFixture> isFixtureFinished;
        private Text continueLabel;
        private string continueText;
        internal event Action<DateTime> CheckpointChanged;
        internal event Action<DateTime, DateTime> CalendarDayAdvanced;
        public bool IsMobaMatchRunning => matchRun != null;
        internal DateTime CurrentDate => currentDate;
        internal LegacyOpeningSave.CompletedDraft CaptureCompletedDraft() => draftBoard?.CaptureCompletedDraft();
        internal bool DraftAtHome => draftBoard != null && !draftBoard.gameObject.activeSelf;
        private bool DraftOpen => draftBoard != null && draftBoard.gameObject.activeSelf;
        internal bool HasOpenPanel => (managerTutorial != null && managerTutorial.BlocksInput) || clubPause?.activeInHierarchy == true || FpsPanelOpen || (mailbox != null && mailbox.gameObject.activeInHierarchy) ||
            (pregame != null && pregame.gameObject.activeInHierarchy) ||
            (roster != null && roster.gameObject.activeInHierarchy) || finance?.IsOpen == true ||
            facility?.IsOpen == true || schedule?.IsOpen == true || cupView?.IsOpen == true || scouting?.IsOpen == true ||
            recruitment?.IsOpen == true || mobaResult?.IsOpen == true || business?.IsOpen == true || leagueBusiness?.IsOpen == true || publicityView?.IsOpen == true || endorsementView?.IsOpen == true ||
            training?.IsOpen == true || health?.IsOpen == true || staffCenter?.IsOpen == true || research?.IsOpen == true || SocialPanelOpen || appearanceDialogue?.IsOpen == true || DraftOpen || advancing != null;

        private void Awake()
        {
            continueLabel = continueButton.GetComponentInChildren<Text>(true);
            continueText = continueLabel.text;
            continueButton.onClick.AddListener(Continue);
            financeButton.interactable = true;
            financeButton.onClick.AddListener(() => { CloseSocialPanels(); OpenFinance(); });
            dateButton.interactable = true;
            dateButton.onClick.AddListener(() => { CloseSocialPanels(); OpenSchedule(); });
            LegacyTitleGameSettings.PresentationChanged += RefreshGlobalPresentation;
        }

        private void OnDestroy() => LegacyTitleGameSettings.PresentationChanged -= RefreshGlobalPresentation;

        private void OnDisable()
        {
            StopCalendar();
            CloseFpsMapDraft();
            CloseFpsKnifeRound();
            CloseFpsPregame();
            CloseFpsResult();
            CloseFpsSpectator();
            CloseSocialPanels();
            CloseTraining();
            CloseMobaReplay();
            CloseMobaResult();
            var run = matchRun;
            if (run == null)
                return;
            var coroutine = matchCoroutine;
            ReleaseMatchRun(run);
            if (coroutine != null)
                StopCoroutine(coroutine);
            draftBoard?.SetMatchRunning(false);
        }

        public void SetMobaMatchRunner(LegacyOpeningMobaMatchRunner runner)
        {
            matchRunner = runner;
            draftBoard?.SetMatchRunnerAvailable(runner != null);
        }

        public void EnableNativeMobaMatchRunner() => SetMobaMatchRunner(WatchNativeMobaMatch);

        private IEnumerator WatchNativeMobaMatch(LegacyOpeningMobaMatchInput input,
            Action<LegacyOpeningMobaMatchRunResult> complete)
        {
            var playback = new LegacyMobaPlayback(input.Player) { Recording = new LegacyOpeningMobaReplay(input) };
            mobaPlayback = playback;
            return LegacyMobaNativeRunner.Watch(input, complete, playback, frame =>
            {
                mobaSpectator ??= new LegacyOpeningMobaSpectatorView(transform, funds.font, league, input, playback, frame);
                mobaSpectator.Show(frame);
            });
        }

        private void CommitLiveMobaTactics()
        {
            if (mobaPlayback?.TacticsChanged != true)
                return;
            var tactic = league.PlayerTeam.MobaTactics;
            for (int i = 0; i < mobaPlayback.Instructions.Count; i++)
            {
                var instruction = (LegacyOpeningMobaTactics.Instruction)i;
                var (min, _) = LegacyOpeningMobaTactics.InstructionRange(instruction);
                tactic.SetInstructionOption(instruction, mobaPlayback.Instructions[i] - min);
            }
            tactic.CustomLanes = mobaPlayback.CustomLanes;
        }

        public void UpdateMobaMatchStatus(LegacyMobaMatchClock clock, LegacyOpeningMobaResult.TeamTotals player,
            LegacyOpeningMobaResult.TeamTotals opponent)
        {
            if (IsMobaMatchRunning)
                draftBoard?.UpdateMatchStatus(clock.GameSeconds, player, opponent);
        }

        private void CreateNavigation()
        {
            bool isFps = league.GameType == LegacyOpeningConfig.Game.FPS;
            foreach (var item in navigation)
            {
                if (isFps && item.name == "communication")
                    continue;
                var button = Instantiate(navTemplate, navTemplate.transform.parent, false);
                button.name = item.name;
                Action open = null;
                switch (item.name)
                {
                    case "email":
                        email = button;
                        open = OpenEmail;
                        break;
                    case "pergame":
                        pregameNav = button;
                        open = OpenPregame;
                        break;
                    case "staff":
                        staffNav = button;
                        open = OpenManagerStaff;
                        break;
                    case "construction":
                        constructionNav = button;
                        open = OpenFacility;
                        break;
                    case "business":
                        businessNav = button;
                        open = () => OpenBusiness(null);
                        break;
                    case "scouting":
                        scoutingNav = button;
                        open = OpenScouting;
                        break;
                    case "training":
                        trainingNav = button;
                        open = isFps ? null : OpenTraining;
                        break;
                    case "teamrelationmanager":
                        teamRelationsNav = button;
                        open = OpenTeamRelations;
                        break;
                    case "communication":
                        communicationNav = button;
                        open = OpenCommunication;
                        break;
                }
                if (open != null && item.name is not ("teamrelationmanager" or "communication"))
                {
                    Action openExisting = open;
                    open = () => { CloseSocialPanels(); openExisting(); };
                }
                button.Bind(item.icon, open);
                button.gameObject.SetActive(true);
            }
        }

        public void Show(LegacyOpeningLeague state) => Show(state, state?.OpeningDate ?? default);

        internal void Show(LegacyOpeningLeague state, DateTime day)
        {
            if (IsMobaMatchRunning || fpsSpectator != null || fpsMapDraft != null)
                return;
            CloseFpsResult();
            CloseFpsSpectator();
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (state.Stage != LegacyOpeningLeague.OpeningStage.Confirmed)
                throw new InvalidOperationException("Confirm the lineup before displaying the original club home.");
            StopCalendar();
            CloseMobaReplay();
            CloseMobaResult();
            CloseBusiness();
            CloseSocialPanels();
            finance?.Close();
            CloseFacility();
            CloseScouting();
            schedule?.Close();
            CloseTraining();
            staffCenter?.Close();
            league = state;
            CloseDraft();
            if (email == null)
                CreateNavigation();
            CloseRoster();
            gameObject.SetActive(true);
            SetDate(day);
            isFixtureFinished = _ => false;
            RefreshBalance();
            var club = league.PlayerClub;
            clubBadge.ShowNamedBadge(club.Name, club.BadgeFigure, league.IdentityEditConfig.Colors);
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            CloseFpsPregame();
            if (pregame != null)
                pregame.Close();
            continueButton.gameObject.SetActive(true);
            continueButton.interactable = true;
            email.SetSelected(false);
            UpdateUnread();
            if (league.WelcomeMail is { IsRead: false } || league.MandatoryClubMailPending)
                OpenEmail();
            StartManagerTutorial();
        }

        private void Continue()
        {
            if (fpsSpectator != null || fpsResult != null || fpsMapDraft != null || fpsKnife != null || advancing != null || DraftOpen || finance?.IsOpen == true || facility?.IsOpen == true ||
                schedule?.IsOpen == true || cupView?.IsOpen == true || scouting?.IsOpen == true ||
                recruitment?.IsOpen == true || mobaResult?.IsOpen == true || business?.IsOpen == true ||
                leagueBusiness?.IsOpen == true || publicityView?.IsOpen == true || endorsementView?.IsOpen == true || training?.IsOpen == true || health?.IsOpen == true || staffCenter?.IsOpen == true || research?.IsOpen == true || SocialPanelOpen)
                return;
            if (ResumeDraft())
                return;
            CloseRoster();
            if (league.WelcomeMail is { IsRead: false } || league.MandatoryClubMailPending)
            {
                OpenEmail();
                return;
            }
            if (league.NeedsStartingPlayers)
            {
                OpenRecruitment();
                return;
            }
            if (TryShowMatchDay(currentDate, isFixtureFinished))
                return;

            var nextFixture = league.GetNextPlayerFixture(currentDate, isFixtureFinished);
            var calendarEnd = league.GetCalendarEndDate(currentDate);
            if (nextFixture == null && currentDate >= calendarEnd)
            {
                OpenSchedule();
                return;
            }
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            CloseFpsPregame();
            if (pregame != null)
                pregame.Close();
            email.SetSelected(false);
            continueButton.interactable = false;
            var regularEnd = league.GetActiveRegularFixtures(currentDate)[^1].Date.Date.AddDays(1);
            var milestone = currentDate < regularEnd && regularEnd < calendarEnd ? regularEnd : calendarEnd;
            var finalsEnd = currentDate.Year >= league.End2018CalendarDate.Year
                ? new DateTime(currentDate.Year, 12, DateTime.IsLeapYear(currentDate.Year) ? 21 : 22)
                : league.End2018CalendarDate;
            if (currentDate.Year == finalsEnd.Year && currentDate >= regularEnd && currentDate < finalsEnd && finalsEnd < milestone)
                milestone = finalsEnd;
            var target = nextFixture != null && nextFixture.Date.Date < milestone ? nextFixture.Date.Date : milestone;
            advancing = StartCoroutine(AdvanceToMatchDay(target));
        }

        private IEnumerator AdvanceToMatchDay(DateTime matchDay)
        {
            var delay = new WaitForSecondsRealtime(0.26f);
            while (currentDate < matchDay)
            {
                yield return delay;
                DateTime previousDay = currentDate;
                SetDate(previousDay.AddDays(1));
                bool isFps = league.GameType == LegacyOpeningConfig.Game.FPS;
                if (!isFps)
                    league.CupRegistration.ProcessDay(currentDate);
                league.AdvanceAiMatchesThrough(currentDate);
                if (!isFps)
                {
                    league.AdvancePromotionThrough(currentDate);
                    league.AdvanceWinterPromotionThrough(currentDate);
                    league.AdvanceOpeningCupThrough(currentDate);
                    league.AdvanceWorldCupRewardsThrough(currentDate);
                }
                else if (currentDate >= league.RegularSeasonEndDate)
                    league.AdvancePromotionThrough(currentDate);
                league.AdvanceLeagueResultMail(currentDate);
                league.AdvanceRetirements(currentDate);
                league.MatchMail.AdvanceThrough(currentDate);
                league.Publicity.Advance(currentDate);
                league.AdvanceLeagueSponsors(currentDate);
                league.IssueLeagueSponsorOffer(currentDate);
                if (!isFps && (currentDate.Day == 1 || currentDate.Month == 1))
                    league.CupSponsors.ProcessCalendarDay(currentDate);
                league.Construction.AdvanceThrough(currentDate);
                league.FacilityMaintenance.ProcessDay(currentDate);
                league.StaffRecruitment.AdvanceThrough(currentDate);
                league.StaffRecruitment.AdvanceStaffUnlocks(currentDate);
                league.Scouting.AdvanceSeek(currentDate);
                league.Training.AdvanceThrough(currentDate);
                league.Payroll.ProcessDay(currentDate);
                league.ProcessContractDepartures(currentDate);
                league.AdvanceOutgoingSales(currentDate);
                league.Endorsements.Advance(currentDate);
                league.AdvanceAiReserveDeals(currentDate);
                league.BackfillAiTransferReserves(currentDate);
                league.CheckAiRetirementRequests(currentDate);
                if (!isFps)
                    league.ProcessWinterTransferWindow(currentDate);
                league.TeamRelations.AdvanceThrough(currentDate);
                if (!isFps)
                {
                    league.MemberEvents.AdvanceThrough(currentDate);
                    league.Communication.AdvanceThrough(currentDate);
                    league.MobaResearch.AdvanceThrough(currentDate);
                }
                league.FinanceLedger.CheckForBankruptcy(currentDate);
                UpdateUnread();
                CheckpointChanged?.Invoke(currentDate);
                CalendarDayAdvanced?.Invoke(previousDay, currentDate);
                if (league.MandatoryClubMailPending || league.NeedsStartingPlayers ||
                    league.GetDuePlayerFixture(currentDate, isFixtureFinished) != null)
                    break;
            }
            advancing = null;
            continueButton.interactable = true;
            if (league.MandatoryClubMailPending)
                OpenEmail();
            else
                TryShowMatchDay(currentDate, isFixtureFinished);
        }

        private void StopCalendar()
        {
            if (advancing == null)
                return;
            StopCoroutine(advancing);
            advancing = null;
            continueButton.interactable = true;
        }

        public bool TryShowMatchDay(DateTime day, Predicate<LegacyOpeningLeague.PlayerFixture> isFinished) =>
            TryShowMatchDay(day, isFinished, OpenDraft);

        public bool TryShowMatchDay(DateTime day, Predicate<LegacyOpeningLeague.PlayerFixture> isFinished,
            Action<LegacyOpeningMobaDraft> openDraft)
        {
            if (league == null)
                throw new InvalidOperationException("Show the confirmed club before opening match-day preparation.");
            if (draftBoard != null || mobaResult?.IsOpen == true || training?.IsOpen == true || health?.IsOpen == true || research?.IsOpen == true || SocialPanelOpen ||
                league.MandatoryClubMailPending || league.NeedsStartingPlayers ||
                !(league.GameType == LegacyOpeningConfig.Game.FPS
                      ? ShowFpsMatchDay(day, isFinished)
                      : GetPregame().TryShowMatchDay(league, day, isFinished, openDraft)))
                return false;

            SetDate(day);
            finance?.Close();
            CloseFacility();
            CloseScouting();
            schedule?.Close();
            CloseRoster();
            isFixtureFinished = isFinished;
            continueButton.gameObject.SetActive(false);
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            email.SetSelected(false);
            pregameNav.SetSelected(true);
            CheckpointChanged?.Invoke(currentDate);
            return true;
        }

        internal void OpenDraft(LegacyOpeningMobaDraft draft)
        {
            if (IsMobaMatchRunning)
                return;
            if (draft.Fixture.IsCup)
                league.CupSponsors.Lock(draft.Fixture);
            CloseBusiness();
            finance?.Close();
            CloseFacility();
            CloseScouting();
            schedule?.Close();
            CloseRoster();
            CloseFpsPregame();
            pregame?.Close();
            continueButton.gameObject.SetActive(false);
            if (draftInputLock == null)
                draftInputLock = gameObject.AddComponent<CanvasGroup>();
            draftInputLock.interactable = false;
            draftBoard = Instantiate(draftBoardPrefab, transform, false);
            draftBoard.SelectionCompleted += () => CheckpointChanged?.Invoke(currentDate);
            draftBoard.ReturnToClub += ParkDraft;
            draftBoard.StartMatch += StartMobaMatch;
            draftBoard.SetMatchRunnerAvailable(matchRunner != null);
            draftBoard.Show(league, draft);
            CheckpointChanged?.Invoke(currentDate);
        }

        private void StartMobaMatch(LegacyOpeningMobaDraft draft)
        {
            var runner = matchRunner;
            if (runner == null || IsMobaMatchRunning || !DraftOpen || draftBoard.Fixture != draft.Fixture ||
                draft.Fixture.Date.Date != currentDate || !draft.IsComplete)
                return;

            LegacyOpeningMobaMatchInput input;
            try
            {
                input = draft.CreateMatchInput(draft.GetSimulationSeed());
            }
            catch (InvalidOperationException error)
            {
                ReportMatchFailure(error.Message);
                return;
            }
            if (!league.TryLockMobaDraft(draft))
                return;

            var run = new LegacyOpeningMobaMatchRun(draft);
            matchRun = run;
            draftBoard.SetMatchRunning(true);
            CheckpointChanged?.Invoke(currentDate);
            matchCoroutine = StartCoroutine(RunMobaMatch(run, runner, input));
        }

        private IEnumerator RunMobaMatch(LegacyOpeningMobaMatchRun run, LegacyOpeningMobaMatchRunner runner,
            LegacyOpeningMobaMatchInput input)
        {
            yield return null;
            yield return run.Execute(runner, input);
            if (matchRun != run)
                yield break;

            string failure = run.Error?.Message;
            bool settled = false;
            try
            {
                if (failure == null && run.Result is { } result)
                    settled = CompleteMobaMatch(input, result.Clock, result.Player, result.Opponent, result.Statistics);
            }
            catch (Exception error)
            {
                failure = error.Message;
            }
            finally
            {
                ReleaseMatchRun(run);
            }
            if (settled)
                ShowMobaResultPage(league.GetLatestMobaGame(input.Fixture), nowPlaying: true);
            else
                ReportMatchFailure(failure ?? "The match runner did not return a settled result.");
        }

        private void ReleaseMatchRun(LegacyOpeningMobaMatchRun run)
        {
            mobaSpectator?.Close();
            mobaSpectator = null;
            mobaPlayback = null;
            matchRun = null;
            matchCoroutine = null;
            league.UnlockMobaDraft(run.Draft);
            run.Dispose();
        }

        private void ReportMatchFailure(string reason)
        {
            draftBoard?.SetMatchRunning(false, failed: true);
            Debug.LogWarning($"Opening MOBA match could not finish: {reason}");
        }

        public bool TryCompleteMobaMatch(LegacyOpeningMobaMatchInput input, LegacyMobaMatchClock clock,
            LegacyOpeningMobaResult.TeamTotals player, LegacyOpeningMobaResult.TeamTotals opponent) =>
            !IsMobaMatchRunning && CompleteMobaMatch(input, clock, player, opponent);

        private bool CompleteMobaMatch(LegacyOpeningMobaMatchInput input, LegacyMobaMatchClock clock,
            LegacyOpeningMobaResult.TeamTotals player, LegacyOpeningMobaResult.TeamTotals opponent,
            LegacyOpeningMobaResult.Scorecard statistics = null)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));
            if (draftBoard == null || !draftBoard.IsComplete ||
                draftBoard.Fixture != input.Fixture || input.Fixture.Date.Date != currentDate)
                return false;
            if (!league.TryRecordMobaResult(input, clock, player, opponent, statistics))
                return false;

            if (mobaPlayback?.Recording is { } replay && replay.CanPlay(clock.TickCount))
                league.GetLatestMobaGame(input.Fixture).Replay = replay;
            league.MatchMail.RecordResult(input.Fixture);
            CommitLiveMobaTactics();
            CloseDraft();
            UpdateUnread();
            continueButton.gameObject.SetActive(true);
            continueButton.interactable = true;
            continueLabel.text = continueText;
            CheckpointChanged?.Invoke(currentDate);
            return true;
        }

        public bool ShowMobaResult(LegacyOpeningMobaResult result) => ShowMobaResultPage(result, nowPlaying: false);

        private bool ShowMobaResultPage(LegacyOpeningMobaResult result, bool nowPlaying, bool fromMail = false)
        {
            if (league == null || result == null || DraftOpen || IsMobaMatchRunning || advancing != null ||
                (fromMail ? !league.GetMobaGames(result.Fixture).Contains(result) : league.GetLatestMobaGame(result.Fixture) != result))
                return false;

            mobaResult ??= new LegacyOpeningMobaResultView(transform, funds.font, CloseMobaResult, OpenMobaReplay);
            bool onMatchDay = result.Fixture.Date.Date == currentDate;
            bool nextGameDue = onMatchDay && league.GetMobaResult(result.Fixture) == null;
            bool nextFixtureDue = nowPlaying && onMatchDay && !nextGameDue &&
                league.GetDuePlayerFixture(currentDate, isFixtureFinished) != null;
            mobaResult.Show(league, result, nextGameDue || nextFixtureDue ? StartNextMobaGame : null, nextFixtureDue);
            draftInputLock ??= gameObject.AddComponent<CanvasGroup>();
            draftInputLock.interactable = false;
            return true;
        }

        private void StartNextMobaGame()
        {
            CloseMobaResult();
            if (!TryShowMatchDay(currentDate, isFixtureFinished) && league.MandatoryClubMailPending)
                OpenEmail();
        }

        private void CloseMobaResult()
        {
            if (mobaResult?.IsOpen != true)
                return;
            mobaResult.Close();
            draftInputLock.interactable = !DraftOpen;
        }

        private void CloseDraft()
        {
            if (draftBoard == null)
                return;
            draftBoard.gameObject.SetActive(false);
            Destroy(draftBoard.gameObject);
            draftBoard = null;
            draftInputLock.interactable = true;
        }

        internal void ParkDraft()
        {
            if (IsMobaMatchRunning || !DraftOpen || !draftBoard.IsComplete)
                return;
            draftBoard.gameObject.SetActive(false);
            draftInputLock.interactable = true;
            continueButton.gameObject.SetActive(true);
            continueLabel.text = "返回选禁";
            CheckpointChanged?.Invoke(currentDate);
        }

        private bool ResumeDraft()
        {
            if (!DraftAtHome)
                return false;
            finance?.Close();
            CloseFacility();
            CloseScouting();
            schedule?.Close();
            CloseRoster();
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            email.SetSelected(false);
            continueButton.gameObject.SetActive(false);
            draftInputLock.interactable = false;
            draftBoard.transform.SetAsLastSibling();
            draftBoard.gameObject.SetActive(true);
            CheckpointChanged?.Invoke(currentDate);
            return true;
        }

        private void SetDate(DateTime day)
        {
            currentDate = day.Date;
            date.text = LegacyTitleGameSettings.FormatDate(currentDate);
            weekday.text = weekdayLabels[(int)currentDate.DayOfWeek];
            string calendarEndCaption = league.GameType == LegacyOpeningConfig.Game.FPS ? "查看联赛积分榜" :
                currentDate <= league.NextSeasonStartDate ? "查看下季参赛" :
                currentDate.Month is 6 or 12 ? "查看赛程" :
                    "查看联赛积分榜";
            continueLabel.text = currentDate >= league.GetCalendarEndDate(currentDate) ? calendarEndCaption : continueText;
        }

        private Color FundsColor(LegacyOpeningLeague state)
        {
            long monthlyCost = state.MonthlyPayrollOn(currentDate);
            long remainingMonths = monthlyCost == 0 ? long.MaxValue : state.Balance / monthlyCost;
            return remainingMonths >= 12 ? green : remainingMonths >= 6 ? yellow : red;
        }

        private void RefreshGlobalPresentation()
        {
            if (league == null)
                return;
            date.text = LegacyTitleGameSettings.FormatDate(currentDate);
            RefreshBalance();
        }

        private void RefreshBalance()
        {
            funds.text = LegacyTitleGameSettings.FormatMoney(league.Balance);
            credit.text = league.Communication.AvailableCredit.ToString(CultureInfo.InvariantCulture);
            cupPoints.text = league.CupPoints.ToString(CultureInfo.InvariantCulture);
            funds.color = FundsColor(league);
        }

        private void OnClubMailSettlement()
        {
            RefreshBalance();
            UpdateUnread();
            CheckpointChanged?.Invoke(currentDate);
        }

        private void OpenEmail()
        {
            if (advancing != null)
                return;
            CloseTraining();
            CloseSocialPanels();
            CloseScouting();
            finance?.Close();
            CloseFacility();
            CloseRoster();
            if (mailbox == null)
            {
                mailbox = Instantiate(mailboxPrefab, transform, false);
                mailbox.PayrollChanged += OnClubMailSettlement;
                mailbox.FinanceRiskChanged += OnClubMailSettlement;
                mailbox.FacilityMaintenanceChanged += OnClubMailSettlement;
                mailbox.BankruptcyExitRequested += () => leaveBankruptCareer?.Invoke();
                mailbox.CupRewardsChanged += OnClubMailSettlement;
                mailbox.CupRegistrationChanged += OnClubMailSettlement;
                mailbox.WinterTransferChanged += OnClubMailSettlement;
                mailbox.SponsorMailChanged += OnClubMailSettlement;
                mailbox.FirstLeagueSponsorTutorialRequested += StartSponsorTutorial;
                mailbox.CupSponsorBusinessRequested += () => OpenBusiness(null);
                mailbox.TrainingReportChanged += OnClubMailSettlement;
                mailbox.StaffRecruitmentChanged += OnClubMailSettlement;
                mailbox.StaffCandidateRequested += OpenStaffCandidateContract;
                mailbox.StaffContractProfileRequested += OpenStaffContractProfile;
                mailbox.MemberEventChanged += OnClubMailSettlement;
                mailbox.RetirementMailChanged += OnClubMailSettlement;
                mailbox.PublicityMailChanged += OnClubMailSettlement;
                mailbox.EndorsementMailChanged += OnClubMailSettlement;
                mailbox.RetiredProfileRequested += OpenRetiredProfile;
                mailbox.SoldProfileRequested += OpenMailPlayerProfile;
                mailbox.ReminderProfileRequested += OpenMailPlayerProfile;
                mailbox.ReminderRenewalRequested += OpenRenewalFromMail;
                mailbox.MatchMailChanged += OnClubMailSettlement;
                mailbox.MatchMailStatisticsRequested += game => ShowMobaResultPage(game, nowPlaying: false, fromMail: true);
                mailbox.MatchMailFpsResultRequested += result => ShowSavedFpsResult(result);
                mailbox.MatchMailFpsReplayRequested += OpenFpsReplay;
                mailbox.LeagueResultMailChanged += OnClubMailSettlement;
                mailbox.MatchMailReplayRequested += game =>
                {
                    if (ShowMobaResultPage(game, nowPlaying: false, fromMail: true))
                        OpenMobaReplay(game);
                };
                mailbox.InjuryNoticeChanged += OnClubMailSettlement;
                mailbox.InjuryHealthRequested += OpenHealth;
                mailbox.SocialNoticeChanged += OnClubMailSettlement;
                mailbox.SocialOfferRequested += id => OpenCommunication(id);
                mailbox.SocialResearchRequested += id => OpenMobaResearch(id);
                mailbox.WinterMarketRequested += OpenWinterMarket;
                mailbox.FacilityReportRead += () =>
                {
                    UpdateUnread();
                    CheckpointChanged?.Invoke(currentDate);
                };
            }
            CloseFpsPregame();
            if (pregame != null)
                pregame.Close();
            email.SetSelected(true);
            mailbox.Show(league, currentDate);
            UpdateUnread();
            CheckpointChanged?.Invoke(currentDate);
        }

        private void OpenWinterMarket()
        {
            if (advancing != null || DraftOpen)
                return;
            mailbox.gameObject.SetActive(false);
            email.SetSelected(false);
            OpenRecruitment();
            OpenContractMarket(renew: false);
        }

        private void OpenPregame()
        {
            if (fpsSpectator != null || fpsResult != null || fpsMapDraft != null || fpsKnife != null || advancing != null || DraftOpen || ResumeDraft() || TryShowMatchDay(currentDate, isFixtureFinished))
                return;
            CloseScouting();
            finance?.Close();
            CloseFacility();
            CloseRoster();
            var fixture = league.GetNextPlayerFixture(currentDate, isFixtureFinished);
            if (league.GameType == LegacyOpeningConfig.Game.FPS)
                ShowFpsPregame(fixture, null);
            else
                GetPregame().Show(league, fixture);
            continueButton.gameObject.SetActive(true);
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            email.SetSelected(false);
            pregameNav.SetSelected(true);
        }

        private void OpenRoster() => OpenRosterPanel(null);

        private void OpenRetiredProfile(LegacyOpeningLeague.RetirementNotice notice) =>
            OpenRosterPanel(() => roster.ShowRetiredMemberDetail(notice));

        private void OpenMailPlayerProfile(LegacyOpeningLeague.LeagueMember player) =>
            OpenRosterPanel(() => roster.ShowMailMemberDetail(player));

        private bool returnToRetirementMail;

        private void OpenRosterPanel(Action showMailProfile)
        {
            if (advancing != null || DraftOpen)
                return;
            CloseScouting();
            finance?.Close();
            CloseFacility();
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            CloseFpsPregame();
            pregame?.Close();
            email.SetSelected(false);
            staffNav.SetSelected(true);
            if (roster == null)
            {
                roster = Instantiate(rosterPrefab, transform, false);
                roster.Back += CloseRosterFromBack;
                roster.ListingRequested += OpenListingFromRoster;
            }
            returnToRetirementMail = showMailProfile != null;
            roster.transform.SetAsLastSibling();
            roster.ShowConfirmedRoster(league, "LTPL", currentDate);
            if (showMailProfile != null)
                showMailProfile();
            else
                roster.ShowManagerTutorial(funds.font, () => CheckpointChanged?.Invoke(currentDate));
        }

        private void OpenBusiness(LegacyOpeningLeague.PlayerFixture fixture)
        {
            if (advancing != null || DraftOpen)
                return;

            if (fixture == null)
            {
                CloseScouting();
                CloseFacility();
                CloseRoster();
                finance?.Close();
                schedule?.Close();
                cupView?.Close();
                if (mailbox != null)
                    mailbox.gameObject.SetActive(false);
                CloseFpsPregame();
                pregame?.Close();
                email.SetSelected(false);
            }

            if (league.GameType == LegacyOpeningConfig.Game.FPS)
            {
                businessNav.SetSelected(true);
                OpenLeagueSponsors();
                return;
            }

            leagueBusiness?.Close();
            publicityView?.Close();
            endorsementView?.Close();
            if (business == null)
            {
                business = new LegacyOpeningBusinessView(transform, funds.font,
                    OnBusinessChanged, CloseBusiness, OpenLeagueSponsors);
                business.BindBusinessTabs(funds.font, OpenPublicity, OpenEndorsements);
            }
            businessNav.SetSelected(fixture == null);
            business.Show(league, currentDate, fixture);
        }

        private void OpenLeagueSponsors()
        {
            business?.Close();
            publicityView?.Close();
            endorsementView?.Close();
            if (leagueBusiness == null)
            {
                leagueBusiness = new LegacyOpeningLeagueSponsorView(transform, funds.font,
                    OnBusinessChanged, league.GameType == LegacyOpeningConfig.Game.FPS ? CloseBusiness : () => OpenBusiness(null),
                    CloseBusiness);
                leagueBusiness.BindBusinessTabs(funds.font, OpenPublicity, OpenEndorsements);
            }
            leagueBusiness.Show(league, currentDate);
            CheckpointChanged?.Invoke(currentDate);
        }

        private void OpenPublicity()
        {
            endorsementView?.Close();
            business?.Close();
            leagueBusiness?.Close();
            publicityView ??= new LegacyOpeningPublicityView(transform, funds.font, OnBusinessChanged,
                () => OpenBusiness(null), OpenEndorsements, CloseBusiness);
            publicityView.Show(league, currentDate);
            businessNav.SetSelected(true);
        }

        private void OpenEndorsements()
        {
            business?.Close();
            leagueBusiness?.Close();
            publicityView?.Close();
            endorsementView ??= new LegacyOpeningEndorsementView(transform, funds.font, OnBusinessChanged,
                () => OpenBusiness(null), OpenPublicity, CloseBusiness, OpenEndorserProfile);
            endorsementView.Show(league, currentDate);
            businessNav.SetSelected(true);
        }

        private void OpenEndorserProfile(LegacyOpeningLeague.LeagueMember player)
        {
            OpenRosterPanel(() => roster.ShowMailMemberDetail(player));
            returnToRetirementMail = false;
        }

        private void OnBusinessChanged()
        {
            RefreshBalance();
            CheckpointChanged?.Invoke(currentDate);
        }

        private void CloseBusiness()
        {
            business?.Close();
            leagueBusiness?.Close();
            publicityView?.Close();
            endorsementView?.Close();
            businessNav?.SetSelected(false);
        }

        private void OpenFinance()
        {
            if (fpsSpectator != null || fpsResult != null || fpsMapDraft != null || fpsKnife != null || advancing != null || DraftOpen || finance?.IsOpen == true)
                return;
            CloseScouting();
            CloseFacility();
            schedule?.Close();
            CloseRoster();
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            CloseFpsPregame();
            pregame?.Close();
            email.SetSelected(false);
            finance ??= new LegacyOpeningFinanceView(transform, funds.font);
            finance.Show(league, FundsColor(league), currentDate);
        }

        private void OpenFacility()
        {
            if (advancing != null || DraftOpen || facility?.IsOpen == true)
                return;
            CloseScouting();
            finance?.Close();
            schedule?.Close();
            CloseRoster();
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            CloseFpsPregame();
            pregame?.Close();
            email.SetSelected(false);
            facility ??= new LegacyOpeningFacilityView(transform, funds.font, CloseFacility, PlaceConstructionOrder, OpenHealth);
            constructionNav.SetSelected(true);
            facility.Show(league, currentDate);
        }

        private void PlaceConstructionOrder(string roomId)
        {
            if (!league.Construction.TryOrder(roomId, currentDate))
                return;
            RefreshBalance();
            CheckpointChanged?.Invoke(currentDate);
        }

        private void CloseFacility()
        {
            health?.Close();
            if (facility != null)
            {
                facility.Close();
                constructionNav.SetSelected(false);
            }
        }

        private void CloseRosterFromBack()
        {
            bool showMail = returnToRetirementMail;
            CloseRoster();
            if (showMail && mailbox != null)
            {
                mailbox.gameObject.SetActive(true);
                email.SetSelected(true);
            }
        }

        private void CloseRoster()
        {
            returnToRetirementMail = false;
            if (roster != null)
            {
                roster.gameObject.SetActive(false);
                staffNav.SetSelected(false);
            }
        }

        private void OpenSchedule()
        {
            if (advancing != null || DraftOpen || schedule?.IsOpen == true)
                return;
            CloseScouting();
            CloseRoster();
            CloseFacility();
            finance?.Close();
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            CloseFpsPregame();
            pregame?.Close();
            email.SetSelected(false);
            schedule ??= new LegacyOpeningScheduleView(transform, date.font, ShowMobaResult, OpenCup, ShowSavedFpsResult);
            schedule.Show(league, currentDate);
            schedule.ShowTutorial(() => FinishManagerTutorial(LegacyManagerTutorial.Sequence.Calendar));
        }

        private void OpenCup()
        {
            if (advancing != null || DraftOpen || cupView?.IsOpen == true)
                return;
            schedule?.Close();
            if (league.HasPendingCupRegistration)
            {
                OpenEmail();
                return;
            }
            cupView ??= new LegacyOpeningCupView(transform, date.font, () => CheckpointChanged?.Invoke(currentDate));
            cupView.Show(league, currentDate);
        }

        private void OpenScouting()
        {
            if (advancing != null || DraftOpen || scouting?.IsOpen == true)
                return;
            CloseRoster();
            CloseFacility();
            finance?.Close();
            schedule?.Close();
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            CloseFpsPregame();
            pregame?.Close();
            email.SetSelected(false);
            CloseRecruitment();
            scouting ??= new LegacyOpeningScoutingView(transform, date.font,
                () => CheckpointChanged?.Invoke(currentDate), CloseScouting, OpenRecruitment);
            scoutingNav.SetSelected(true);
            scouting.Show(league, currentDate);
        }

        private void CloseScouting()
        {
            CloseRecruitment();
            if (scouting == null)
                return;
            scouting.Close();
            scoutingNav.SetSelected(false);
        }

        private LegacyOpeningMobaOverview GetPregame()
        {
            if (pregame == null)
            {
                pregame = Instantiate(pregamePrefab, transform, false);
                pregame.gameObject.SetActive(false);
                pregame.CupSponsorsRequested += OpenBusiness;
                pregame.Closed += () =>
                {
                    continueButton.gameObject.SetActive(true);
                    pregameNav.SetSelected(false);
                    CheckpointChanged?.Invoke(currentDate);
                };
            }
            return pregame;
        }

        private void UpdateUnread()
        {
            email.SetUnreadCount(league.UnreadMailCount);
            RefreshAppearanceDialogue();
        }
    }
}
