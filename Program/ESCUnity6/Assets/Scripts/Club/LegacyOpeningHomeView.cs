using System;
using System.Collections;
using System.Collections.Generic;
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
        private LegacyOpeningTeamHomeView teamHome;
        private bool returnToTeamHome;
        private LegacyOpeningFinanceView finance;
        private LegacyOpeningFacilityView facility;
        private LegacyOpeningScheduleView schedule;
        private LegacyOpeningCupView cupView;
        private LegacyOpeningMobaResultView mobaResult;
        private LegacyOpeningMobaSpectatorView mobaSpectator;
        private LegacyMobaPlayback mobaPlayback;
        private LegacyOpeningScoutingView scouting;
        private LegacyOpeningBusinessView business;
        private LegacyOpeningCupSponsors.Reminder businessSourceMail;
        private LegacyOpeningLeague.PlayerFixture businessFixture;
        private GameObject coveredPreparation;
        private Action restorePreparation;
        private enum SponsorPage { Default, Cup, League }
        private SponsorPage sponsorPage;
        private LegacyOpeningPublicityView publicityView;
        private Action returnToCampaign;
        private LegacyOpeningEndorsementView endorsementView;
        private LegacyOpeningLeagueSponsorView leagueBusiness;
        private bool resumeLeagueDetails;
        private LegacyOpeningHomeNav businessNav;
        private CanvasGroup draftInputLock;
        private Coroutine advancing, matchCoroutine;
        private LegacyOpeningCalendarAdvance calendarAdvance;
        private LegacyOpeningMatchLoading matchLoading;

        private void CloseMatchLoading()
        {
            matchLoading?.Close();
            matchLoading = null;
        }
        private LegacyOpeningMobaMatchRunner matchRunner;
        private LegacyOpeningMobaMatchRun matchRun;
        private DateTime currentDate;
        private Predicate<LegacyOpeningLeague.PlayerFixture> isFixtureFinished;
        private Text continueLabel;
        private string continueText;
        private Image continueBackground;
        private Color normalContinueColor;
        private Action refreshHomeCaptions;
        private string ContinueCaption => LegacyTitleGameSettings.Localize(continueText, "Continue");
        private static string DraftCaption => LegacyTitleGameSettings.Localize("返回选禁", "Back to draft");
        internal event Action<DateTime> CheckpointChanged;
        internal void SavePlayerIdentity() => CheckpointChanged?.Invoke(currentDate);
        internal event Action ManagerMatchCompleted;
        internal event Action<DateTime, DateTime> CalendarDayAdvanced;
        public bool IsMobaMatchRunning => matchRun != null;
        internal DateTime CurrentDate => currentDate;
        internal LegacyOpeningSave.CompletedDraft CaptureCompletedDraft()
        {
            // A normal quit can arrive before the scroll view's delayed checkpoint.
            if (mobaSpectator != null && matchRun?.Draft.LiveTick > 0)
                matchRun.Draft.LiveView = mobaSpectator.CaptureView();
            return draftBoard?.CaptureCompletedDraft();
        }
        internal void CaptureMobaProgress(LegacyOpeningSave.Checkpoint checkpoint)
        {
            checkpoint.mobaPreparation = draftBoard == null && pregame != null ? pregame.CapturePreparation() : default;
            checkpoint.draft = CaptureCompletedDraft();
            checkpoint.draftAtHome = DraftAtHome;
        }

        internal bool ResumeMobaPreparation(LegacyOpeningSave.MobaPreparation saved)
        {
            // This is a navigation hint only. Never use it to create a fixture or skip a game.
            if (saved.fixtureTicks == 0 || saved.step is < 0 or > 2 ||
                !Enum.IsDefined(typeof(LegacyOpeningSave.MobaPreparation.Page), saved.page) ||
                league.GameType != LegacyOpeningConfig.Game.MOBA || league.WelcomeMail is { IsRead: false } ||
                league.GetDuePlayerFixture(currentDate, isFixtureFinished) is not { } fixture ||
                (saved.page == LegacyOpeningSave.MobaPreparation.Page.Cup && !fixture.IsCup) ||
                fixture.Date.Ticks != saved.fixtureTicks || fixture.Team2Id != saved.opponent ||
                fixture.SeasonId != saved.seasonId || fixture.MatchId != saved.matchId ||
                league.GetNextMobaGameNumber(fixture) != saved.gameNumber ||
                !TryShowMatchDay(currentDate, isFixtureFinished))
                return false;
            pregame.ResumePreparation(saved);
            return true;
        }
        internal bool BlurFacility => calendarAdvance?.ViewingTeam == true ||
            (fpsPregame != null && fpsPregame.activeInHierarchy) || fpsResult != null ||
            schedule?.IsOpen == true || (pregame != null && pregame.gameObject.activeInHierarchy) || ResearchOpen || training?.IsOpen == true || facility?.IsOpen == true || business?.IsOpen == true || leagueBusiness?.IsOpen == true ||
            publicityView?.IsOpen == true || endorsementView?.IsOpen == true || recruitment?.IsOpen == true ||
            finance?.IsOpen == true || scouting?.IsOpen == true || contractMarketView?.IsOpen == true ||
            cupView?.IsOpen == true || staffCenter?.IsOpen == true || teamHome?.IsOpen == true || SocialPanelOpen ||
            (mailbox != null && mailbox.gameObject.activeInHierarchy);
        internal bool DraftAtHome => draftBoard != null && !draftBoard.gameObject.activeSelf;
        private bool DraftOpen => draftBoard != null && draftBoard.gameObject.activeSelf;
        internal bool HasOpenPanel => (managerTutorial != null && managerTutorial.BlocksInput) || clubPause?.activeInHierarchy == true || FpsPanelOpen || (mailbox != null && mailbox.gameObject.activeInHierarchy) ||
            returnToRenewalMail || (pregame != null && pregame.gameObject.activeInHierarchy) ||
            teamHome?.IsOpen == true || (roster != null && roster.gameObject.activeInHierarchy) || finance?.IsOpen == true ||
            facility?.IsOpen == true || schedule?.IsOpen == true || cupView?.IsOpen == true || scouting?.IsOpen == true ||
            recruitment?.IsOpen == true || mobaResult?.IsOpen == true || business?.IsOpen == true || leagueBusiness?.IsOpen == true || publicityView?.IsOpen == true || endorsementView?.IsOpen == true ||
            training?.IsOpen == true || health?.IsOpen == true || staffCenter?.IsOpen == true || ResearchOpen || SocialPanelOpen || appearanceDialogue?.IsOpen == true || DraftOpen || advancing != null;

        private void Update()
        {
            if (matchLoading != null)
            {
                if (matchLoading.Advance(Time.unscaledDeltaTime))
                    CloseMatchLoading();
                return;
            }
            fpsMapDraft?.Advance(Time.unscaledDeltaTime);
            fpsKnife?.Advance(Time.unscaledDeltaTime);
            fpsSpectator?.Advance(Time.unscaledDeltaTime);
            mobaSpectator?.AdvanceMap(Time.unscaledDeltaTime);
        }

        private void Awake()
        {
            continueLabel = continueButton.GetComponentInChildren<Text>(true);
            continueText = continueLabel.text;
            continueBackground = continueButton.transform.Find("bg").GetComponent<Image>();
            normalContinueColor = continueBackground.color;
            refreshHomeCaptions = LegacyTitleGameSettings.BindCaptions(gameObject);
            ReserveCounterSpace(funds, 49);
            ReserveCounterSpace(cupPoints, 73);
            ReserveCounterSpace(credit, 66);
            var cupButton = cupPoints.transform.parent.GetComponent<Button>();
            cupButton.interactable = true;
            cupButton.onClick.AddListener(() =>
            {
                if (!CanBrowsePages)
                    return;
                LegacyTitleSettingsView.PlayClick();
                CupBrowser.ShowJourney(league, currentDate);
            });
            continueButton.onClick.AddListener(Continue);
            // UIGameMain binds OpenTeam to the transparent button covering the whole badge.
            var teamButton = clubBadge.transform.parent.Find("Button").GetComponent<Button>();
            teamButton.interactable = true;
            BindPageHistory();
            teamButton.onClick.AddListener(() => FromClubBar(ClubPage.Team, OpenTeamHome));
            financeButton.interactable = true;
            financeButton.onClick.AddListener(() => FromClubBar(ClubPage.Finance, OpenFinance));
            dateButton.interactable = true;
            dateButton.onClick.AddListener(() => FromClubBar(ClubPage.Calendar, OpenSchedule));
            LegacyTitleGameSettings.PresentationChanged += RefreshGlobalPresentation;
        }

        private void OnDestroy()
        {
            LegacyTitleGameSettings.PresentationChanged -= RefreshGlobalPresentation;
            if (league != null)
                league.CashPosted -= OnCashPosted;
        }

        private void OnCashPosted(long amount)
        {
            if (isActiveAndEnabled)
                LegacyTitleSettingsView.PlayFinance(amount);
        }

        private void OnDisable()
        {
            CloseMatchLoading();
            ClearPageHistory();
            HideAdvice();
            if (panelTutorial is { } sequence)
                CancelPanelTutorial(sequence);
            StopCalendar();
            CloseWorldFinal();
            CloseCupIntro();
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
            var draft = matchRun.Draft;
            playback.ManualBattles = draft.ManualBattles;
            playback.ReviewingBattle = draft.ReviewingBattle;
            playback.PausedBattleHit = draft.PausedBattleHit;
            playback.PinnedBattlePlayer = draft.PinnedBattlePlayer;
            playback.PinnedBattleEffect = draft.PinnedBattleEffect;
            playback.PendingBattle = draft.PendingBattle;
            foreach (var decision in draft.Battles)
                playback.Recording.RecordDecision(decision);
            void OpenSpectator(LegacyMobaLiveFrame initial, IReadOnlyList<LegacyMobaLiveFrame> history = null)
            {
                // Subscribe only after reconstruction. Replaying old orders must never write a partial recovery.
                var view = new LegacyOpeningMobaSpectatorView(transform, funds.font, league, input, playback, initial);
                mobaSpectator = view;
                if (history != null)
                    view.ShowRecovery(history, draft.LiveOrders.Length > 0 && draft.LiveOrders[^1].tick == draft.LiveTick,
                        draft.PendingTactics, draft.LiveView);
                void SaveView()
                {
                    if (mobaSpectator != view)
                        return;
                    draft.LiveView = view.CaptureView();
                    draft.ManualBattles = playback.ManualBattles;
                    draft.ReviewingBattle = playback.ReviewingBattle;
                    draft.PausedBattleHit = playback.PausedBattleHit;
                    draft.PinnedBattlePlayer = playback.PinnedBattlePlayer;
                    draft.PinnedBattleEffect = playback.PinnedBattleEffect;
                    draft.PendingBattle = playback.PendingBattle;
                    draft.PendingTactics = view.CapturePendingTactics();
                    CheckpointChanged?.Invoke(currentDate);
                }
                playback.SpectatorPaused += SaveView;
                view.PausedViewChanged += SaveView;
                playback.OrdersRecorded += () =>
                {
                    draft.LiveOrders = playback.Recording.CaptureOrders();
                    draft.Battles = playback.Recording.CaptureDecisions();
                    SaveView();
                };
            }
            return LegacyMobaNativeRunner.Watch(input, complete, playback, frame =>
            {
                if (mobaSpectator == null)
                    OpenSpectator(frame);
                if (frame.ResumeTick != 0)
                    draft.LiveTick = frame.ResumeTick;
                mobaSpectator.Show(frame);
            }, draft.LiveOrders, draft.LiveTick, history => OpenSpectator(history[0], history));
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
                var destination = ClubPage.Home;
                switch (item.name)
                {
                    case "email":
                        destination = ClubPage.Inbox;
                        email = button;
                        open = OpenEmail;
                        break;
                    case "pergame":
                        destination = ClubPage.Pregame;
                        pregameNav = button;
                        open = OpenPregame;
                        break;
                    case "staff":
                        destination = ClubPage.Staff;
                        staffNav = button;
                        open = OpenStaffCenter;
                        break;
                    case "construction":
                        destination = ClubPage.Facility;
                        constructionNav = button;
                        open = OpenFacility;
                        break;
                    case "business":
                        destination = ClubPage.Business;
                        businessNav = button;
                        open = () => OpenBusiness(null);
                        break;
                    case "scouting":
                        destination = ClubPage.Scouting;
                        scoutingNav = button;
                        open = OpenTransferCenter;
                        break;
                    case "training":
                        destination = ClubPage.Training;
                        trainingNav = button;
                        open = OpenTraining;
                        break;
                    case "teamrelationmanager":
                        destination = ClubPage.Relations;
                        teamRelationsNav = button;
                        open = OpenTeamRelations;
                        break;
                    case "communication":
                        destination = ClubPage.Communication;
                        communicationNav = button;
                        open = OpenCommunication;
                        break;
                }
                button.Bind(item.icon, open == null ? null : () => FromClubBar(destination, open));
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
            CloseWorldFinal();
            CloseCupIntro();
            CloseMobaReplay();
            CloseMobaResult();
            CloseBusiness();
            CloseSocialPanels();
            finance?.Close();
            CloseFacility();
            CloseScouting();
            schedule?.Close();
            cupView?.Close();
            CloseTraining();
            staffCenter?.Close();
            ClearPageHistory();
            if (league != null)
                league.CashPosted -= OnCashPosted;
            league = state;
            league.CashPosted += OnCashPosted;
            CloseDraft();
            if (email == null)
                CreateNavigation();
            CloseRoster();
            gameObject.SetActive(true);
            refreshHomeCaptions?.Invoke();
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
                OpenRequiredMail();
            StartManagerTutorial();
        }

        private void Continue()
        {
            if (worldFinal != null || returnToRenewalMail || rosterContractMember.HasValue || fpsSpectator != null || fpsResult != null || fpsMapDraft != null || fpsKnife != null || advancing != null || DraftOpen || finance?.IsOpen == true || facility?.IsOpen == true ||
                schedule?.IsOpen == true || cupView?.IsOpen == true || scouting?.IsOpen == true ||
                recruitment?.IsOpen == true || mobaResult?.IsOpen == true || business?.IsOpen == true ||
                leagueBusiness?.IsOpen == true || publicityView?.IsOpen == true || endorsementView?.IsOpen == true || training?.IsOpen == true || health?.IsOpen == true || staffCenter?.IsOpen == true || ResearchOpen || SocialPanelOpen)
                return;
            CloseRoster();
            if (league.WelcomeMail is { IsRead: false } || league.MandatoryClubMailPending)
            {
                OpenRequiredMail();
                return;
            }
            if (ResumeDraft())
                return;
            bool needsPlayers = league.NeedsStartingPlayers;
            if (needsPlayers && (league.GetDuePlayerFixture(currentDate, isFixtureFinished) != null ||
                league.Recruitment.Market(currentDate).Count != 0))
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
            var target = needsPlayers && currentDate < milestone ? currentDate.AddDays(1) :
                nextFixture != null && nextFixture.Date.Date < milestone ? nextFixture.Date.Date : milestone;
            if (target <= currentDate)
            {
                continueButton.interactable = true;
                return;
            }
            advancing = StartCoroutine(AdvanceToMatchDay(target));
        }

        private IEnumerator AdvanceToMatchDay(DateTime matchDay)
        {
            var strip = calendarAdvance = new LegacyOpeningCalendarAdvance(this, funds.font, league);
            while (currentDate < matchDay)
            {
                strip.BeginDay(currentDate.AddDays(1));
                do { yield return null; } while (!strip.Ready());
                DateTime previousDay = currentDate;
                int unread = league.UnreadMailCount;
                SetDate(previousDay.AddDays(1));
                league.AdvanceManagementDay(currentDate);
                LegacyTitleSettingsView.PlayNextDay();
                strip.OnNewMail(currentDate, league.UnreadMailCount - unread);
                UpdateUnread();
                CheckpointChanged?.Invoke(currentDate);
                CalendarDayAdvanced?.Invoke(previousDay, currentDate);
                if (league.WonGlobalFinalsOn(currentDate))
                {
                    FinishCalendar();
                    ShowWorldFinal(() => ResumeAfterCalendar(strip.PauseRequested));
                    yield break;
                }
                if (strip.PauseRequested || league.MandatoryClubMailPending || league.NeedsStartingPlayers ||
                    league.GetDuePlayerFixture(currentDate, isFixtureFinished) != null)
                    break;
            }
            FinishCalendar();
            ResumeAfterCalendar(strip.PauseRequested);
        }

        private void ResumeAfterCalendar(bool paused)
        {
            if (league.MandatoryClubMailPending)
                OpenRequiredMail();
            else if (paused && league.UnreadMailCount > 0)
                OpenEmail();
            else
                TryShowMatchDay(currentDate, isFixtureFinished);
        }

        private void StopCalendar()
        {
            if (advancing != null)
                StopCoroutine(advancing);
            if (calendarAdvance != null)
                FinishCalendar();
        }

        private void FinishCalendar()
        {
            calendarAdvance.Close();
            calendarAdvance = null;
            advancing = null;
            continueButton.interactable = true;
        }

        public bool TryShowMatchDay(DateTime day, Predicate<LegacyOpeningLeague.PlayerFixture> isFinished) =>
            TryShowMatchDay(day, isFinished, OpenPreparedDraft);

        public bool TryShowMatchDay(DateTime day, Predicate<LegacyOpeningLeague.PlayerFixture> isFinished,
            Action<LegacyOpeningMobaDraft> openDraft)
        {
            if (league == null)
                throw new InvalidOperationException("Show the confirmed club before opening match-day preparation.");
            if (draftBoard != null || mobaResult?.IsOpen == true || training?.IsOpen == true || health?.IsOpen == true || ResearchOpen || SocialPanelOpen ||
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
            pregame?.CloseForDraft();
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
            if (draft.LiveTick != 0)
                StartMobaMatch(draft);
            else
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
            if (runner == WatchNativeMobaMatch && run.Draft.LiveTick == 0)
                matchLoading = LegacyOpeningMatchLoading.Moba(transform.parent, funds.font, league, input);
            do
            {
                yield return null;
            } while (matchLoading != null && matchRun == run);
            if (matchRun != run)
                yield break;
            yield return run.Execute(runner, input);
            if (matchRun != run)
                yield break;

            var liveCharts = mobaSpectator?.CaptureView().Charts ?? default;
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
            {
                if (ShowMobaResultPage(league.GetLatestMobaGame(input.Fixture), nowPlaying: true))
                    mobaResult.SetDamageFilters(liveCharts);
            }
            else
                ReportMatchFailure(failure ?? "The match runner did not return a settled result.");
        }

        private void ReleaseMatchRun(LegacyOpeningMobaMatchRun run)
        {
            CloseMatchLoading();
            mobaSpectator?.Close();
            mobaSpectator = null;
            mobaPlayback = null;
            matchRun = null;
            matchCoroutine = null;
            run.Draft.LiveTick = 0;
            run.Draft.LiveView = default;
            run.Draft.PendingTactics = default;
            run.Draft.LiveOrders = Array.Empty<LegacyOpeningMobaReplay.Order>();
            run.Draft.Battles = Array.Empty<LegacyOpeningMobaReplay.Decision>();
            run.Draft.ManualBattles = false;
            run.Draft.ReviewingBattle = false;
            run.Draft.PausedBattleHit = 0;
            run.Draft.PinnedBattlePlayer = 0;
            run.Draft.PinnedBattleEffect = LegacyOpeningSave.BattleEffect.None;
            run.Draft.PendingBattle = default;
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

            var game = league.GetLatestMobaGame(input.Fixture);
            if (mobaPlayback?.Recording is { } replay && replay.MatchesResult(game))
                game.Replay = replay;
            if (league.GetMobaResult(input.Fixture) != null)
                ManagerMatchCompleted?.Invoke();
            league.MatchMail.RecordResult(input.Fixture);
            CommitLiveMobaTactics();
            CloseDraft();
            UpdateUnread();
            continueButton.gameObject.SetActive(true);
            continueButton.interactable = true;
            CheckpointChanged?.Invoke(currentDate);
            return true;
        }

        public bool ShowMobaResult(LegacyOpeningMobaResult result) => ShowMobaResultPage(result, nowPlaying: false);

        private bool ShowMobaResultPage(LegacyOpeningMobaResult result, bool nowPlaying, bool readOnly = false)
        {
            if (league == null || result == null || DraftOpen || IsMobaMatchRunning || advancing != null ||
                (readOnly ? !league.GetMobaGames(result.Fixture).Contains(result) : league.GetLatestMobaGame(result.Fixture) != result))
                return false;

            mobaResult ??= new LegacyOpeningMobaResultView(transform, funds.font, CloseMobaResult, OpenMobaReplay);
            bool onMatchDay = result.Fixture.Date.Date == currentDate;
            var due = !readOnly && onMatchDay ? league.GetDuePlayerFixture(currentDate, isFixtureFinished) : null;
            Action proceed = null;
            string caption = null;
            // Same kickoff times are common in cups. Only the immediate predecessor may
            // lead to a different fixture. Archive, mail and pregame reports stay read-only.
            bool previousMatch = due != null && due != result.Fixture &&
                (nowPlaying || schedule?.IsOpen == true && PreviousMobaFixture(due) == result.Fixture);
            if (due != null && (due == result.Fixture || previousMatch) && CanEnterMobaFixture(due))
            {
                proceed = () => EnterMobaFixture(due);
                caption = DraftAtHome ? DraftCaption :
                    due == result.Fixture ? LegacyTitleGameSettings.Localize("下一局", "Next game")
                    : LegacyTitleGameSettings.Localize("下一场", "Next match");
            }
            mobaResult.BindProfiles(currentDate, () => CheckpointChanged?.Invoke(currentDate));
            mobaResult.Show(league, result, proceed, caption);
            if (proceed != null)
                mobaResult.ShowUpcoming(due, FixtureEntryRequirement());
            draftInputLock ??= gameObject.AddComponent<CanvasGroup>();
            draftInputLock.interactable = false;
            return true;
        }

        private LegacyOpeningLeague.PlayerFixture PreviousMobaFixture(LegacyOpeningLeague.PlayerFixture due) =>
            league.GetScheduledPlayerFixtures(currentDate).TakeWhile(match => match != due).LastOrDefault();

        private (string Caption, Action Enter) NextMatchFromReceipt(LegacyOpeningLeague.PlayerFixture completed)
        {
            if (league.GameType != LegacyOpeningConfig.Game.MOBA || completed == null ||
                completed.Date.Date != currentDate || league.GetMobaResult(completed) == null ||
                league.GetDuePlayerFixture(currentDate, isFixtureFinished) is not { } due ||
                PreviousMobaFixture(due) != completed || !CanEnterMobaFixture(due))
                return default;
            string caption = FixtureEntryRequirement() ?? (DraftAtHome ? DraftCaption :
                LegacyTitleGameSettings.Localize("下一场", "Next match"));
            return (caption, () => EnterMobaFixture(due));
        }

        private string FixtureEntryRequirement()
        {
            if (league.WelcomeMail is { IsRead: false } || league.MandatoryClubMailPending)
                return LegacyTitleGameSettings.Localize("先处理邮件", "Check mail first");
            return league.NeedsStartingPlayers ? LegacyTitleGameSettings.Localize("补齐首发", "Fill lineup") : null;
        }

        private bool CanEnterMobaFixture(LegacyOpeningLeague.PlayerFixture fixture) =>
            draftBoard == null || (DraftAtHome && draftBoard.Fixture == fixture &&
                league.PreparedMobaDraft is { IsComplete: true } prepared && prepared.Fixture == fixture &&
                prepared.GameNumber == league.GetNextMobaGameNumber(fixture));

        private void EnterMobaFixture(LegacyOpeningLeague.PlayerFixture fixture)
        {
            if (advancing != null || IsMobaMatchRunning || fixture == null || fixture.Date.Date != currentDate ||
                league.GameType != LegacyOpeningConfig.Game.MOBA ||
                league.GetDuePlayerFixture(currentDate, isFixtureFinished) != fixture || !CanEnterMobaFixture(fixture))
                return;
            CloseMobaResult();
            schedule?.Close();
            if (league.WelcomeMail is { IsRead: false } || league.MandatoryClubMailPending)
                OpenMailboxForDay(preferPending: true);
            else if (league.NeedsStartingPlayers)
                OpenRecruitment();
            else if (!ResumeDraft())
                TryShowMatchDay(currentDate, isFixtureFinished);
        }

        private void CloseMobaResult()
        {
            if (mobaResult?.IsOpen != true)
                return;
            mobaResult.Close();
            draftInputLock.interactable = !DraftOpen;
            pregame?.RestoreReportFocus();
        }

        private void CloseDraft()
        {
            if (draftBoard == null)
                return;
            draftBoard.ReleaseLineup();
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
            continueLabel.text = DraftCaption;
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
            draftBoard.RefreshAfterClub();
            CheckpointChanged?.Invoke(currentDate);
            return true;
        }

        private void SetDate(DateTime day)
        {
            HideAdvice();
            if (day.Date != currentDate)
                ClearPageHistory();
            currentDate = day.Date;
            date.text = LegacyTitleGameSettings.FormatDate(currentDate);
            weekday.text = LegacyTitleGameSettings.English ? currentDate.ToString("ddd", CultureInfo.InvariantCulture) :
                weekdayLabels[(int)currentDate.DayOfWeek];
            RefreshContinueAction();
        }

        private void RefreshContinueAction()
        {
            bool pending = league.MandatoryClubMailPending;
            continueBackground.color = pending ? new Color32(183, 35, 62, 134) : normalContinueColor;
            if (pending)
                continueLabel.text = LegacyTitleGameSettings.Localize("必须回复", "Must respond");
            else if (DraftAtHome)
                continueLabel.text = DraftCaption;
            else if (currentDate < league.GetCalendarEndDate(currentDate))
                continueLabel.text = ContinueCaption;
            else if (league.GameType != LegacyOpeningConfig.Game.FPS && currentDate <= league.NextSeasonStartDate)
                continueLabel.text = LegacyTitleGameSettings.Localize("查看下季参赛", "Next season");
            else if (league.GameType != LegacyOpeningConfig.Game.FPS && currentDate.Month is 6 or 12)
                continueLabel.text = LegacyTitleGameSettings.Localize("查看赛程", "Schedule");
            else
                continueLabel.text = LegacyTitleGameSettings.Localize("查看联赛积分榜", "Standings");
        }

        private Color FundsColor(LegacyOpeningLeague state)
        {
            var outlook = LegacyOpeningFinanceView.AssessPayroll(state.Balance, state.MonthlyPayrollOn(currentDate), out _);
            return outlook switch
            {
                LegacyOpeningFinanceView.PayrollOutlook.Tight => red,
                LegacyOpeningFinanceView.PayrollOutlook.Fair => yellow,
                _ => green
            };
        }

        private void RefreshGlobalPresentation()
        {
            if (league == null)
                return;
            refreshHomeCaptions?.Invoke();
            refreshPauseCaptions?.Invoke();
            SetDate(currentDate);
            RefreshBalance();
        }

        // The original value and label overlap by 26 units. A long balance or an imported
        // nine-digit score needs its own bounds, including after an in-game language switch.
        private static void ReserveCounterSpace(Text value, float captionWidth)
        {
            const float left = -64, right = 88, gap = 5;
            var caption = value.transform.parent.Find("name").GetComponent<Text>();
            Fit(caption, left, captionWidth, TextAnchor.MiddleLeft);
            Fit(value, left + captionWidth + gap, right - left - gap - captionWidth, TextAnchor.MiddleRight);

            static void Fit(Text text, float start, float width, TextAnchor alignment)
            {
                var rect = text.rectTransform;
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                rect.anchoredPosition = new Vector2(start + width * rect.pivot.x, rect.anchoredPosition.y);
                text.alignment = alignment;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.verticalOverflow = VerticalWrapMode.Truncate;
                text.resizeTextMaxSize = text.fontSize;
                text.resizeTextMinSize = 9;
                text.resizeTextForBestFit = true;
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 21);
            }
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

        private void OpenEmail() => OpenMailboxForDay(preferPending: false);

        // Continue must reveal the action that stopped the calendar even when a newer letter is unread.
        private void OpenRequiredMail() => OpenMailboxForDay(preferPending: league.MandatoryClubMailPending);

        private void OpenMailboxForDay(bool preferPending, LegacyOpeningFacilityMaintenance.Statement bill = null,
            LegacyOpeningEndorsements.Receipt endorsement = null, bool teamOnly = false,
            LegacyOpeningTraining.Completion trainee = null, LegacyOpeningPublicity.Campaign campaign = null,
            LegacyOpeningCupRegistration.Mail registration = null, LegacyOpeningCupRewards.Award reward = null,
            LegacyOpeningLeagueSponsors.Notice? sponsor = null, Action returnToPayment = null,
            LegacyOpeningLeagueResultMail.TeamSeason teamResult = null, LegacyOpeningPayroll.Statement payroll = null,
            Action returnToCupSponsors = null)
        {
            if (advancing != null)
                return;
            // A payment can open the ledger, then a second receipt. Keep the live preparation
            // underneath the whole round trip, including its selected tab and pending lineup.
            bool fromFinance = returnToPayment != null && finance?.IsOpen == true;
            bool overlay = returnToCupSponsors != null || (fromFinance &&
                (fpsPregame != null || pregame != null && pregame.isActiveAndEnabled));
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
                mailbox.FacilityRequested += OpenFacility;
                mailbox.BankruptcyExitRequested += () => leaveBankruptCareer?.Invoke();
                mailbox.CupRewardsChanged += OnClubMailSettlement;
                mailbox.CupLedgerRequested += OpenCupMailLedger;
                mailbox.CupRegistrationChanged += OnClubMailSettlement;
                mailbox.CupDetailsRequested += (mail, id, toggle) =>
                    CupBrowser.ShowInvitation(league, currentDate, mail, id, toggle);
                mailbox.CupNoticeDetailsRequested += cup => CupBrowser.ShowEdition(league, currentDate, cup);
                mailbox.WorldCupDetailsRequested += (day, id) => CupBrowser.ShowWorldEdition(league, day, id);
                mailbox.WinterTransferChanged += OnClubMailSettlement;
                mailbox.SponsorMailChanged += OnClubMailSettlement;
                mailbox.FirstLeagueSponsorTutorialRequested += StartSponsorTutorial;
                mailbox.CupSponsorBusinessRequested += OpenBusinessFromCupMail;
                mailbox.TrainingReportChanged += OnClubMailSettlement;
                mailbox.TrainingResultRequested += OpenTrainingResult;
            mailbox.TrainingPlanRequested += OpenTraining;
                mailbox.StaffRecruitmentChanged += OnClubMailSettlement;
                mailbox.StaffCandidateRequested += OpenStaffCandidateContract;
            mailbox.StaffCandidateDetailsRequested += OpenStaffCandidateDetails;
                mailbox.StaffContractProfileRequested += OpenStaffContractProfile;
            mailbox.UnlockStaffRequested += OpenUnlockedStaff;
                mailbox.MemberEventChanged += OnClubMailSettlement;
                mailbox.RetirementMailChanged += OnClubMailSettlement;
                mailbox.PublicityMailChanged += OnClubMailSettlement;
                mailbox.EndorsementMailChanged += OnClubMailSettlement;
                BindEndorsementPayments();
                mailbox.RetiredProfileRequested += OpenRetiredProfile;
                mailbox.SoldProfileRequested += OpenMailPlayerProfile;
            mailbox.MatchParticipantRequested += OpenMailPlayerProfile;
                mailbox.SaleMarketRequested += OpenSaleMarket;
                mailbox.ReminderProfileRequested += OpenMailPlayerProfile;
                mailbox.ReminderRenewalRequested += OpenRenewalFromMail;
                mailbox.MatchMailChanged += OnClubMailSettlement;
                mailbox.NextMatchFromReceipt = NextMatchFromReceipt;
                mailbox.MatchMailStatisticsRequested += game => ShowMobaResultPage(game, nowPlaying: false, readOnly: true);
                mailbox.MatchMailFpsResultRequested += result => ShowSavedFpsResult(result);
                mailbox.MatchMailFpsReplayRequested += OpenFpsReplay;
                mailbox.LeagueResultMailChanged += OnClubMailSettlement;
                mailbox.MatchMailReplayRequested += game =>
                {
                    if (ShowMobaResultPage(game, nowPlaying: false, readOnly: true))
                        OpenMobaReplay(game);
                };
                mailbox.InjuryNoticeChanged += OnClubMailSettlement;
                mailbox.InjuryHealthRequested += OpenHealth;
                mailbox.InjuryTrainingRequested += OpenMemberTraining;
                mailbox.MailContractRequested += OpenTrainingContract;
                mailbox.MailMoodRequested += OpenTeamRelationsForPlayer;
                mailbox.SocialNoticeChanged += OnClubMailSettlement;
                mailbox.SocialOfferRequested += id => OpenCommunication(id);
                mailbox.ScoutReportRequested += OpenScoutReportFromMail;
                mailbox.ScoutCandidateRequested += OpenScoutCandidateFromMail;
                mailbox.ResearchArt = draftBoardPrefab;
                mailbox.SocialResearchRequested += OpenResearchFromMail;
                mailbox.ResearchSpaceRequested += OpenResearchRemoval;
                mailbox.WinterMarketRequested += OpenWinterMarket;
            }
            if (!overlay)
            {
                CloseFpsPregame();
                pregame?.Close();
            }
            // Keep the existing finance return destination while inspecting a receipt from that page.
            mailbox.SponsorLedgerRequested = fromFinance ? null : OpenSponsorMailLedger;
            mailbox.TeamPrizeLedgerRequested = fromFinance ? null : OpenTeamPrizeLedger;
            mailbox.SetPreparationOverlay(overlay);
            email.SetSelected(true);
            mailbox.ShowInbox(league, currentDate, preferPending, bill, endorsement, teamOnly, trainee, campaign,
                registration, reward, sponsor, returnToPayment, teamResult, payroll, returnToCupSponsors);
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

        private void ReopenAfterPregameRelease()
        {
            // A departure may promote the first reserve or leave a vacancy. Drop
            // all old slot bindings before offering another lineup action.
            CloseFpsPregame();
            if (pregame != null && pregame.isActiveAndEnabled)
                pregame.CloseForDraft();
            if (league.NeedsStartingPlayers)
                OpenRecruitment();
            else
                OpenPregame();
        }

        private void OpenPregame()
        {
            if (fpsSpectator != null || fpsResult != null || fpsMapDraft != null || fpsKnife != null || advancing != null || DraftOpen)
                return;
            if (league.GameType == LegacyOpeningConfig.Game.MOBA &&
                league.GetDuePlayerFixture(currentDate, isFixtureFinished) is { } due)
            {
                EnterMobaFixture(due);
                return;
            }
            if (TryShowMatchDay(currentDate, isFixtureFinished))
                return;
            CloseScouting();
            finance?.Close();
            CloseFacility();
            CloseRoster();
            var fixture = league.GetNextPlayerFixture(currentDate, isFixtureFinished);
            if (league.GameType == LegacyOpeningConfig.Game.FPS)
                ShowFpsPregame(fixture, null);
            else
                GetPregame().ShowOn(league, fixture, currentDate);
            continueButton.gameObject.SetActive(true);
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            email.SetSelected(false);
            pregameNav.SetSelected(true);
        }

        private void OpenTeamHome()
        {
            if (advancing != null || DraftOpen || league == null || teamHome?.IsOpen == true)
                return;
            CloseSocialPanels();
            CloseTraining();
            CloseBusiness();
            CloseScouting();
            CloseRoster();
            CloseFacility();
            CloseFpsPregame();
            pregame?.Close();
            finance?.Close();
            schedule?.Close();
            staffCenter?.Close();
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            email.SetSelected(false);
            teamHome ??= new LegacyOpeningTeamHomeView(transform, funds.font, InspectTeamMember,
                id => GetStaffCenter().OpenProfile(league, currentDate, id, teamPage: teamHome),
                OpenTeamRecruitment, OpenTeamSchedule, CloseRoster, () =>
                {
                    var club = league.PlayerClub;
                    clubBadge.ShowNamedBadge(club.Name, club.BadgeFigure, league.IdentityEditConfig.Colors);
                    CheckpointChanged?.Invoke(currentDate);
                });
            teamHome.OpenMood = OpenTeamRelationsForPlayer;
            teamHome.Show(league, currentDate, league.PlayerTeam.Id);
            teamHome.ShowTutorial(() => CheckpointChanged?.Invoke(currentDate));
        }

        private void OpenTeamSchedule()
        {
            OpenSchedule();
            if (schedule?.IsOpen == true)
                schedule.OnDismissed = OpenTeamHome;
        }

        private void InspectTeamMember(LegacyOpeningLeague.LeagueMember member)
        {
            if (member.TeamId != league.PlayerTeam.Id)
            {
                teamHome.ShowRival(member, OpenRivalListing, () => CheckpointChanged?.Invoke(currentDate));
                return;
            }
            if (returnToTeamHome && roster != null && roster.ProfileOnly)
            {
                if (rosterContractMember.HasValue || !roster.GetComponent<CanvasGroup>().interactable) return;
                roster.ShowProfileOverview(member);
                teamHome.SelectMember(member.Id);
                return;
            }
            teamHome.PositionForProfile(true);
            OpenRosterPanel(() => roster.ShowMailMemberDetail(member));
            roster.AllowTeamSelection(teamHome.MemberViewport);
            teamHome.SelectMember(member.Id);
            returnToTeamHome = true;
            roster.ShowProfileTutorial(funds.font, () => CheckpointChanged?.Invoke(currentDate));
        }

        private void OpenRoster()
        {
            if (advancing != null || DraftOpen || roster != null && roster.gameObject.activeInHierarchy)
                return;
            CloseSocialPanels();
            CloseTraining();
            CloseBusiness();
            schedule?.Close();
            staffCenter?.Close();
            OpenRosterPanel(null);
        }

        private void OpenRetiredProfile(LegacyOpeningLeague.RetirementNotice notice) =>
            OpenRosterPanel(() => roster.ShowRetiredMemberDetail(notice), fromMail: true);

        private void OpenMailPlayerProfile(LegacyOpeningLeague.LeagueMember player) =>
            OpenRosterPanel(() => roster.ShowMailMemberDetail(player), fromMail: true);

        private bool returnToRetirementMail;

        private void OpenRosterPanel(Action showProfile, bool fromMail = false)
        {
            if (advancing != null || DraftOpen)
                return;
            CloseScouting();
            finance?.Close();
            CloseFacility();
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            if (businessFixture == null || endorsementView?.IsOpen != true)
            {
                CloseFpsPregame();
                pregame?.Close();
            }
            email.SetSelected(false);
            if (roster == null)
            {
                roster = Instantiate(rosterPrefab, transform, false);
                roster.Back += CloseRosterFromBack;
                roster.BindRosterEditor(() =>
                {
                    if (returnToTeamHome)
                    {
                        teamHome.RefreshAfterProfile();
                        teamHome.PositionForProfile(true);
                        roster.AllowTeamSelection(teamHome.MemberViewport);
                        if (roster.ProfileMemberId is int selected) teamHome.SelectMember(selected);
                    }
                    CheckpointChanged?.Invoke(currentDate);
                });
                roster.BindContracts(player => OpenRosterContract(player, true), player => OpenRosterContract(player, false),
                    player => OpenRosterContract(player, false, terminate: true));
                roster.BindPlayerEmotion(OpenTeamRelationsForPlayer);
            }
            returnToRetirementMail = fromMail;
            roster.transform.SetAsLastSibling();
            int leagueId = league.GetEnrolledLeagueId(currentDate);
            roster.ShowConfirmedRoster(league, league.LeagueOptions.Single(option => option.Id == leagueId).Abbreviation, currentDate);
            if (showProfile != null)
            {
                roster.UseProfileSidebar();
                showProfile();
            }
            else
                roster.ShowManagerTutorial(funds.font, () => CheckpointChanged?.Invoke(currentDate));
        }

        private void OpenBusiness(LegacyOpeningLeague.PlayerFixture fixture) => ShowBusiness(fixture);

        private void OpenCupSponsorBusiness()
        {
            returnToCampaign = null;
            resumeLeagueDetails = true;
            ShowBusiness(null);
        }

        private void ReturnToSponsors()
        {
            if (advancing != null || DraftOpen)
                return;
            if (sponsorPage == SponsorPage.League)
            {
                publicityView?.Close();
                endorsementView?.Close();
                leagueBusiness.ResumeTab();
            }
            else if (sponsorPage == SponsorPage.Cup)
                ShowBusiness(businessFixture, returning: true);
            else
                OpenBusiness(null);
        }

        // A match can remain open behind the draw, a sponsor receipt and its ledger.
        // Resolve the final front window after input so a handoff never reveals the lineup.
        private void RefreshPreparationCover()
        {
            var page = fpsPregame != null ? fpsPregame : pregame != null ? pregame.gameObject : null;
            if (page != null && (!page.activeInHierarchy ||
                !(businessFixture != null || fpsPlayoffSponsors?.IsOpen == true || cupView?.IsOpen == true ||
                  mailbox != null && mailbox.isActiveAndEnabled || finance?.IsOpen == true)))
                page = null;
            if (ReferenceEquals(page, coveredPreparation))
                return;

            restorePreparation?.Invoke();
            restorePreparation = null;
            coveredPreparation = page;
            if (page == null)
                return;
            if (!page.TryGetComponent<CanvasGroup>(out var group))
                group = page.AddComponent<CanvasGroup>();
            float alpha = group.alpha;
            bool interactable = group.interactable, blocksRaycasts = group.blocksRaycasts;
            group.alpha = 0;
            group.interactable = group.blocksRaycasts = false;
            restorePreparation = () =>
            {
                if (group == null)
                    return;
                group.alpha = alpha;
                group.interactable = interactable;
                group.blocksRaycasts = blocksRaycasts;
            };
        }

        private void RefreshSponsorTab(Text caption, string activeTab)
        {
            caption.text = sponsorPage switch
            {
                SponsorPage.Cup when businessFixture != null || businessSourceMail != null =>
                    LegacyTitleGameSettings.Localize("杯赛赞助", "Cup sponsors"),
                SponsorPage.League => LegacyTitleGameSettings.Localize("联赛赞助", "League sponsors"),
                _ => LegacyTitleGameSettings.Localize("赞助商", "Sponsors")
            };
            caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = 12;
            caption.resizeTextMaxSize = caption.fontSize;
            LegacyOpeningBusinessView.AlignBusinessTab(caption.transform.parent.parent, activeTab);
            businessNav.SetSelected(businessFixture == null);
        }

        private void OpenBusinessFromCupMail(LegacyOpeningCupSponsors.Reminder reminder, int offerId)
        {
            if (advancing != null || DraftOpen)
                return;
            businessSourceMail = reminder;
            ShowBusiness(null, offerId);
        }

        private void ShowBusiness(LegacyOpeningLeague.PlayerFixture fixture,
            int mailOffer = 0, bool returning = false)
        {
            if (advancing != null || DraftOpen)
                return;

            if (fixture == null && !returning)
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

            leagueBusiness?.Close();
            publicityView?.Close();
            endorsementView?.Close();
            if (business == null)
            {
                business = new LegacyOpeningBusinessView(transform, funds.font,
                    OnBusinessChanged, ExitBusiness, OpenLeagueSponsors);
                business.RewardRequested += OpenCupStatementMail;
                business.ClaimReward = ClaimCupStatement;
                business.CupLedgerRequested += OpenCupStatementLedger;
                business.ContractPaymentRequested += payment =>
                {
                    OpenLeagueSponsors(false);
                    leagueBusiness.ReviewContractPayment(payment);
                };
                business.RenewalScheduleRequested += start =>
                {
                    OpenLeagueSponsors(false);
                    leagueBusiness.ReviewRenewals(start);
                };
                business.BindBusinessTabs(funds.font, OpenPublicity, OpenEndorsements);
            }
            businessFixture = fixture;
            sponsorPage = SponsorPage.Cup;
            businessNav.SetSelected(fixture == null);
            if (returning && fixture != null)
                business.ResumeCup(league, currentDate, fixture);
            else
                business.Show(league, currentDate, fixture);
            if (mailOffer != 0)
                business.CompareMailOffer(businessSourceMail, mailOffer);
            else if (fixture == null && !returning)
                StartBusinessTutorial();
        }

        private void OpenLeagueSponsors(bool reviewPending)
        {
            businessFixture = null;
            sponsorPage = SponsorPage.League;
            business?.Close();
            publicityView?.Close();
            endorsementView?.Close();
            if (leagueBusiness == null)
            {
                leagueBusiness = new LegacyOpeningLeagueSponsorView(transform, funds.font,
                    OnClubMailSettlement, OpenCupSponsorBusiness, ExitBusiness);
                leagueBusiness.PaymentMailRequested += notice => OpenLeaguePaymentMail(notice);
                leagueBusiness.OfferMailRequested += OpenLeagueOfferMail;
                leagueBusiness.TeamResultRequested += season => OpenLeaguePaymentMail(null, season);
                leagueBusiness.LedgerRequested += OpenLeaguePaymentLedger;
                leagueBusiness.BindBusinessTabs(funds.font, OpenPublicity, OpenEndorsements);
            }
            if (resumeLeagueDetails)
            {
                resumeLeagueDetails = false;
                leagueBusiness.ResumeTab();
            }
            else
            {
                leagueBusiness.Show(league, currentDate);
                CheckpointChanged?.Invoke(currentDate);
            }
            if (reviewPending)
                leagueBusiness.ReviewFirstUnclaimed();
        }

        private bool ClaimCupStatement(LegacyOpeningCupRewards.Award award)
        {
            if (advancing != null || DraftOpen || !business.IsOpen || businessFixture != null ||
                !league.CupRewards.TryClaimOn(award, currentDate))
                return false;
            OnClubMailSettlement();
            return true;
        }

        private void OpenCupStatementMail(LegacyOpeningCupRewards.Award award)
        {
            if (advancing != null || DraftOpen || !business.IsOpen || businessFixture != null ||
                league.CupRewards.ForEdition(award.CupId, award.Day) != award ||
                !LegacyOpeningCupRewards.InMailbox(award, currentDate))
                return;
            var resume = CupStatementReturn(award);
            CloseBusiness();
            OpenMailboxForDay(false, reward: award, returnToPayment: resume);
        }

        private bool OpenCupStatementLedger(LegacyOpeningCupRewards.Award award, LegacyOpeningFinanceLedger.Kind kind)
        {
            if (!business.IsOpen || businessFixture != null || !OpenCupLedger(award, kind, CupStatementReturn(award)))
                return false;
            CloseBusiness();
            return true;
        }

        private bool OpenCupMailLedger(LegacyOpeningCupRewards.Award award, LegacyOpeningFinanceLedger.Kind kind, Action resume)
        {
            bool opened = OpenCupLedger(award, kind, () =>
            {
                email.SetSelected(true);
                resume();
            });
            if (!opened)
                email.SetSelected(true);
            return opened;
        }

        private bool OpenCupLedger(LegacyOpeningCupRewards.Award award, LegacyOpeningFinanceLedger.Kind kind, Action resume)
        {
            if (advancing != null || DraftOpen || finance?.IsOpen == true || !award.IsClaimed ||
                league.CupRewards.ForEdition(award.CupId, award.Day) != award)
                return false;
            OpenFinance();
            if (finance?.IsOpen != true)
                return false;
            if (finance.LocateCupPayment(award, kind, resume))
                return true;
            finance.Close();
            return false;
        }

        private Action CupStatementReturn(LegacyOpeningCupRewards.Award award)
        {
            var origin = businessSourceMail;
            return () =>
            {
                email.SetSelected(false);
                businessSourceMail = origin;
                ShowBusiness(null, returning: true);
                business.ShowStatement(award);
            };
        }

        private void OpenLeaguePaymentMail(LegacyOpeningLeagueSponsors.Notice? notice,
            LegacyOpeningLeagueResultMail.TeamSeason teamResult = null)
        {
            if (advancing != null || DraftOpen || !leagueBusiness.IsOpen)
                return;
            var resume = LeaguePaymentReturn();
            CloseBusiness();
            OpenMailboxForDay(false, sponsor: notice, teamResult: teamResult, returnToPayment: resume);
        }

        private void OpenLeagueOfferMail(LegacyOpeningLeagueSponsors.Notice notice, int key)
        {
            if (advancing != null || DraftOpen || !leagueBusiness.IsOpen)
                return;
            var resume = LeaguePaymentReturn(() => leagueBusiness.ResumeOffer(mailbox.DraftOfferKey(notice)));
            CloseBusiness();
            OpenMailboxForDay(false, sponsor: notice, returnToPayment: resume);
            mailbox.FocusDraftOffer(notice, key);
        }

        private Action LeaguePaymentReturn(Action resume = null)
        {
            var origin = businessSourceMail;
            var returnFromLeague = returnToCampaign;
            return () =>
            {
                email.SetSelected(false);
                businessNav.SetSelected(true);
                businessSourceMail = origin;
                returnToCampaign = returnFromLeague;
                sponsorPage = SponsorPage.League;
                if (resume != null)
                    resume();
                else
                    leagueBusiness.ResumePayment();
            };
        }

        private bool OpenSponsorMailLedger(LegacyOpeningLeagueSponsors.Entry payment, Action resume) =>
            payment.paid && OpenMailLedger(back => finance.LocatePayment(payment, back), resume);

        private bool OpenTeamPrizeLedger(LegacyOpeningLeagueResultMail.TeamSeason season, Action resume) =>
            !season.Pending && season.Data.prize > 0 &&
            OpenMailLedger(back => finance.LocateTeamPrize(season, back), resume);

        private bool OpenMailLedger(Func<Action, bool> locate, Action resume)
        {
            if (advancing != null || DraftOpen || finance?.IsOpen == true ||
                !mailbox.isActiveAndEnabled)
                return false;
            OpenFinance();
            if (finance?.IsOpen != true)
                return false;
            if (locate(() =>
                {
                    email.SetSelected(true);
                    resume();
                }))
                return true;
            finance.Close();
            email.SetSelected(true);
            return false;
        }

        private void OpenLeaguePaymentLedger(LegacyOpeningLeagueSponsors.Entry payment)
        {
            if (!leagueBusiness.IsOpen || finance?.IsOpen == true || !payment.paid)
                return;
            OpenFinance();
            if (finance?.IsOpen != true)
                return;
            if (finance.LocatePayment(payment, LeaguePaymentReturn()))
                CloseBusiness();
            else
            {
                finance.Close();
                leagueBusiness.PaymentNotFound();
            }
        }

        private void OpenPublicity()
        {
            if (ResumeCampaignFromSponsors())
                return;
            endorsementView?.Close();
            business?.Close();
            leagueBusiness?.Close();
            EnsurePublicityView();
            publicityView.AllowNavigation = businessFixture == null;
            publicityView.Show(league, currentDate);
            RefreshSponsorTab(publicityView.SponsorCaption, "1 (2)");
        }

        private void EnsurePublicityView()
        {
            if (publicityView != null)
                return;
            publicityView = new LegacyOpeningPublicityView(transform, funds.font, OnBusinessChanged,
                ReturnToSponsors, OpenEndorsements, ExitBusiness);
            publicityView.SponsorsRequested += campaign =>
            {
                if (advancing != null || DraftOpen || businessFixture != null || !publicityView.IsOpen ||
                    !league.Publicity.History.Contains(campaign))
                    return;
                returnToCampaign = CampaignReturn(campaign);
                if (sponsorPage == SponsorPage.League)
                    resumeLeagueDetails = true;
                OpenLeagueSponsors(false);
            };
            publicityView.ReportRequested += campaign =>
            {
                if (advancing != null || DraftOpen || businessFixture != null || !publicityView.IsOpen ||
                    !league.Publicity.Visible(currentDate).Contains(campaign))
                    return;
                var resume = CampaignReturn(campaign);
                CloseBusiness();
                OpenMailboxForDay(false, campaign: campaign, returnToPayment: resume);
            };
            publicityView.LedgerRequested += campaign =>
            {
                if (advancing != null || DraftOpen || businessFixture != null || !publicityView.IsOpen ||
                    finance?.IsOpen == true || !league.Publicity.History.Contains(campaign))
                    return false;
                OpenFinance();
                if (finance?.IsOpen != true)
                    return false;
                if (!finance.LocateCampaign(campaign, CampaignReturn(campaign)))
                {
                    finance.Close();
                    return false;
                }
                CloseBusiness();
                return true;
            };
        }

        private bool ResumeCampaignFromSponsors()
        {
            if (returnToCampaign == null || leagueBusiness?.IsOpen != true)
                return false;
            var resume = returnToCampaign;
            returnToCampaign = null;
            leagueBusiness.Close();
            resume();
            return true;
        }

        private Action CaptureSponsorSource()
        {
            var origin = businessSourceMail;
            var fixture = businessFixture;
            var page = sponsorPage;
            bool resumeLeague = resumeLeagueDetails;
            return () =>
            {
                businessSourceMail = origin;
                businessFixture = fixture;
                sponsorPage = page;
                resumeLeagueDetails = resumeLeague;
            };
        }

        private Action CampaignReturn(LegacyOpeningPublicity.Campaign campaign)
        {
            var restoreSource = CaptureSponsorSource();
            return () =>
            {
                email.SetSelected(false);
                if (!league.Publicity.History.Contains(campaign))
                    return;
                restoreSource();
                OpenPublicity();
                publicityView.ResumeHistory(campaign);
            };
        }

        private void BindEndorsementPayments()
        {
            mailbox.EndorsementPaymentsRequested += report =>
                ShowEndorsementPayments(report, mailbox.RestoreEndorsementSource, mailbox.FocusedEndorsementPayment);
            mailbox.EndorsementLedgerRequested += (report, resume) =>
            {
                if (advancing != null || DraftOpen || finance?.IsOpen == true || report.Pending ||
                    !league.Endorsements.Visible(currentDate).Contains(report))
                    return false;
                OpenFinance();
                if (finance?.IsOpen != true)
                    return false;
                if (finance.LocateEndorsement(report, () =>
                    {
                        email.SetSelected(true);
                        resume();
                    }))
                    return true;
                finance.Close();
                email.SetSelected(true);
                return false;
            };
            mailbox.RepeatEndorsementRequested += (report, index, resume) =>
            {
                if (advancing != null || DraftOpen || finance?.IsOpen == true)
                    return false;
                mailbox.RestoreEndorsementSource?.Invoke();
                OpenEndorsements();
                if (!endorsementView.RepeatFromReport(report, index, started =>
                    {
                        if (started) return;
                        CloseBusiness();
                        email.SetSelected(true);
                        resume();
                    }))
                {
                    CloseBusiness();
                    return false;
                }
                mailbox.gameObject.SetActive(false);
                email.SetSelected(false);
                return true;
            };
        }

        private void ShowEndorsementPayments(LegacyOpeningEndorsements.Receipt report, Action restoreSource,
            LegacyOpeningEndorsements.Payment? original = null)
        {
            if (advancing != null || DraftOpen || !league.Endorsements.Visible(currentDate).Contains(report))
                return;
            mailbox.gameObject.SetActive(false);
            email.SetSelected(false);
            restoreSource?.Invoke();
            OpenEndorsements();
            endorsementView.LocatePayments(report, original);
        }

        private void OpenEndorsements()
        {
            returnToCampaign = null;
            business?.Close();
            leagueBusiness?.Close();
            publicityView?.Close();
            if (endorsementView == null)
            {
                endorsementView = new LegacyOpeningEndorsementView(transform, funds.font, OnBusinessChanged,
                    ReturnToSponsors, OpenPublicity, ExitBusiness, OpenEndorserProfile);
                endorsementView.ContractRequested += OpenEndorserContract;
                endorsementView.ReportRequested += payment =>
                {
                    var report = payment.Report;
                    if (advancing != null || DraftOpen || !endorsementView.IsOpen ||
                        !league.Endorsements.Visible(currentDate).Contains(report))
                        return;
                    var restoreSource = CaptureSponsorSource();
                    Action backToCup = null;
                    if (businessFixture != null)
                        backToCup = () =>
                        {
                            email.SetSelected(false);
                            restoreSource();
                            ReturnToSponsors();
                        };
                    CloseBusiness();
                    OpenMailboxForDay(false, endorsement: report,
                        returnToPayment: () => ShowEndorsementPayments(report, restoreSource, payment),
                        returnToCupSponsors: backToCup);
                    mailbox.RestoreEndorsementSource = restoreSource;
                    mailbox.FocusEndorsementPayment(payment);
                };
            }
            endorsementView.Show(league, currentDate);
            RefreshSponsorTab(endorsementView.SponsorCaption, "1 (1)");
        }

        private void OpenEndorserProfile(LegacyOpeningLeague.LeagueMember player)
        {
            if (advancing != null || DraftOpen || !league.AllPlayerMembers.Contains(player))
                return;
            endorsementView.SuspendAssignment();
            OpenRosterPanel(() => roster.ShowEndorser(player));
        }

        private void OnBusinessChanged()
        {
            RefreshSponsorCount();
            fpsCup?.RefreshSponsors();
            pregame?.RefreshCupSponsors();
            RefreshBalance();
            CheckpointChanged?.Invoke(currentDate);
        }

        private void ExitBusiness()
        {
            if (ResumeCampaignFromSponsors())
                return;
            var reminder = businessSourceMail;
            CloseBusiness();
            if (reminder == null)
                return;
            mailbox.ReturnToCupSponsorMail(reminder);
            email.SetSelected(mailbox.gameObject.activeSelf);
        }

        private void CloseBusiness()
        {
            returnToCampaign = null;
            resumeLeagueDetails = false;
            businessFixture = null;
            sponsorPage = SponsorPage.Default;
            businessSourceMail = null;
            CancelPanelTutorial(LegacyManagerTutorial.Sequence.Business);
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
            bool fromMatchReport = mailbox != null && mailbox.ReturnToCupSponsors != null;
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            if (!fromMatchReport)
            {
                CloseFpsPregame();
                pregame?.Close();
            }
            email.SetSelected(false);
            if (finance == null)
            {
                finance = new LegacyOpeningFinanceView(transform, funds.font);
                finance.RepeatRequested += campaign =>
                {
                    if (advancing != null || DraftOpen || !finance.IsOpen)
                        return;
                    EnsurePublicityView();
                    publicityView.RepeatFromLedger(league, currentDate, campaign,
                        posted => finance.ShowCampaignCharge(league, FundsColor(league), currentDate, posted));
                };
                finance.RepeatEndorsementRequested += (report, index) =>
                {
                    if (advancing != null || DraftOpen || !finance.IsOpen ||
                        league.Endorsements.FreeSlot(currentDate) < 0 ||
                        league.Endorsements.RepeatProduct(report, index, currentDate) == null)
                        return;
                    // Preserve the return to the original letter, even after visiting a player's contract.
                    finance.Close();
                    OpenEndorsements();
                    void ResumeReceipt(bool _)
                    {
                        CloseBusiness();
                        finance.ResumeTransactions(league, FundsColor(league), currentDate);
                    }
                    if (!endorsementView.RepeatFromReport(report, index, ResumeReceipt))
                        ResumeReceipt(false);
                };
                finance.BillRequested += (payroll, maintenance) =>
                {
                    if (advancing != null || DraftOpen || !finance.IsOpen ||
                        (payroll != null && !league.Payroll.VisibleStatements(currentDate).Contains(payroll)) ||
                        (maintenance != null && !league.FacilityMaintenance.Visible(currentDate).Contains(maintenance)))
                        return;
                    OpenMailboxForDay(false, bill: maintenance, payroll: payroll, returnToPayment: () =>
                    {
                        email.SetSelected(false);
                        finance.ResumeCurrent(league, FundsColor(league), currentDate);
                    });
                };
                finance.TeamResultRequested += season =>
                {
                    if (advancing != null || DraftOpen || !finance.IsOpen ||
                        !league.LeagueResultMail.VisibleTeamSeasons(currentDate).Contains(season))
                        return;
                    OpenMailboxForDay(false, teamResult: season, returnToPayment: () =>
                    {
                        email.SetSelected(false);
                        finance.ResumeTransactions(league, FundsColor(league), currentDate);
                    });
                };
                finance.SponsorCollected += () =>
                {
                    finance.UpdateFunds(league, FundsColor(league), currentDate);
                    OnClubMailSettlement();
                };
            }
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
            if (facility == null)
            {
                facility = new LegacyOpeningFacilityView(transform, funds.font, CloseFacility, PlaceConstructionOrder, OpenHealth);
                facility.BillRequested += bill => OpenMailboxForDay(false, bill);
            }
            constructionNav.SetSelected(true);
            facility.Show(league, currentDate);
            if (CanShowPanelTutorial(LegacyManagerTutorial.Sequence.Facility))
                ShowPanelTutorial(LegacyManagerTutorial.Sequence.Facility, "Manager Facility Tutorial", facility.TutorialSteps());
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
            CancelPanelTutorial(LegacyManagerTutorial.Sequence.Facility);
            health?.Close();
            if (facility != null)
            {
                facility.Close();
                constructionNav.SetSelected(false);
            }
        }

        private void CloseRosterFromBack()
        {
            if (rosterContractMember.HasValue)
                return;
            bool showMail = returnToRetirementMail;
            if (returnToTeamHome)
            {
                CloseRosterPanel();
                teamHome.RefreshAfterProfile();
                return;
            }
            CloseRoster();
            endorsementView?.ResumeAssignment();
            if (showMail && mailbox != null)
            {
                mailbox.gameObject.SetActive(true);
                email.SetSelected(true);
            }
        }

        private void CloseRoster()
        {
            teamHome?.Close();
            CloseRosterPanel();
        }

        private void CloseRosterPanel()
        {
            returnToRetirementMail = false;
            if (roster != null && roster.ProfileOnly)
            {
                LegacyOpeningCareerMenu.ReleaseInstance(roster.gameObject);
                roster = null;
            }
            returnToTeamHome = false;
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
            schedule ??= new LegacyOpeningScheduleView(transform, date.font, ShowMobaResult, OpenCup,
                ShowSavedFpsResult, OpenArchivedGame);
            schedule.OnCupDay = edition => CupBrowser.ShowEdition(league, currentDate, edition);
            schedule.OnWorldCup = (day, id) => CupBrowser.ShowWorldEdition(league, day, id);
            var due = league.GetDuePlayerFixture(currentDate, isFixtureFinished);
            bool fps = league.GameType == LegacyOpeningConfig.Game.FPS;
            string action = due == null ? null : FixtureEntryRequirement() ??
                (!fps && DraftAtHome ? DraftCaption : LegacyTitleGameSettings.Localize("赛前准备", "Pregame"));
            schedule.SetFixtureEntry(due != null && (fps || CanEnterMobaFixture(due)) ? due : null, action,
                fps ? EnterFpsFixture : EnterMobaFixture);
            schedule.Show(league, currentDate);
            schedule.ShowTutorial(() => FinishManagerTutorial(LegacyManagerTutorial.Sequence.Calendar));
        }

        private LegacyOpeningCupView CupBrowser => cupView ??= new LegacyOpeningCupView(transform, date.font,
            () => CheckpointChanged?.Invoke(currentDate))
        {
            OpenReward = award => OpenMailboxForDay(false, reward: award, returnToPayment: () =>
            {
                email.SetSelected(false);
                cupView.ResumeSettlement();
            }),
            OpenLedger = OpenCupLedger,
            OpenReport = game => ShowSavedFpsResult(game),
            OpenMobaReport = game => ShowMobaResultPage(game, nowPlaying: false, readOnly: true)
        };

        private void OpenCup()
        {
            if (advancing != null || DraftOpen || cupView?.IsOpen == true)
                return;
            schedule?.Close();
            if (league.CupRegistration.Visible(currentDate).FirstOrDefault(mail => !mail.IsConfirmed) is { } pending)
            {
                OpenMailboxForDay(false, registration: pending);
                return;
            }
            CupBrowser.Show(league, currentDate);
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
                () => CheckpointChanged?.Invoke(currentDate), CloseScouting, OpenRecruitment)
            {
                ListingRequested = OpenScoutedListing,
                RivalReportRequested = (analyst, id) =>
                {
                    if (advancing != null || DraftOpen || recruitment?.IsOpen == true)
                        return;
                    OpenRecruitment();
                    recruitment.ShowRivalReport(analyst, id);
                },
                ProspectRequested = prospect =>
                {
                    if (advancing != null || DraftOpen || recruitment?.IsOpen == true)
                        return;
                    OpenRecruitment();
                    recruitment.ShowProspect(prospect);
                }
            };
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
                pregame.ContractChanged += OnClubMailSettlement;
                pregame.PlayerReleased += ReopenAfterPregameRelease;
                pregame.CupDetailsRequested += ShowPregameCupDetails;
                pregame.PreparationChanged += () => CheckpointChanged?.Invoke(currentDate);
                pregame.ReportRequested += game =>
                    ShowMobaResultPage(game, nowPlaying: false, readOnly: true);
                pregame.Closed += () =>
                {
                    continueButton.gameObject.SetActive(true);
                    pregameNav.SetSelected(false);
                };
            }
            return pregame;
        }

        private void RefreshSponsorCount() =>
            businessNav?.SetUnreadCount(league.CupSponsors.AvailableOfferCount);

        private void UpdateUnread()
        {
            RefreshContinueAction();
            email.SetUnreadCount(league.UnreadMailCount);
            RefreshSponsorCount();
            RefreshAppearanceDialogue();
        }
    }
}
