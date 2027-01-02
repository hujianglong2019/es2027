using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using GameText = ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine.UI;
using Game = ESportsClub.Club.LegacyOpeningConfig.Game;
using Finance = ESportsClub.Club.LegacyOpeningConfig.Finance;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview : MonoBehaviour
    {
        [SerializeField] private LegacyCreateClubForm form;
        [SerializeField] private LegacyLeagueSelectionView leagueSelectionPrefab;
        [SerializeField] private LegacyTeamInitView teamInitPrefab;
        [SerializeField] private LegacyOpeningSettingsView settingsPrefab;
        [SerializeField] private LegacyOpeningPlayerEditView playerEditPrefab;
        [SerializeField] private LegacyOpeningStaffEditView staffEditPrefab;
        [SerializeField] private LegacyOpeningHomeView homePrefab;
        [SerializeField] private LegacyOpeningFacility facilityPrefab;
        [SerializeField] private Camera facilityCamera;
        [SerializeField] private GameObject menu;
        [SerializeField] private Button reopen;
        [SerializeField] private Text status;

        private LegacyLeagueSelectionView leagueSelection;
        private LegacyTeamInitView teamInit;
        private LegacyOpeningSettingsView settings;
        private LegacyOpeningPlayerEditView playerEdit;
        private LegacyOpeningStaffEditView staffEdit;
        private LegacyOpeningLeague league;
        private LegacyOpeningHomeView home;
        private RectTransform managerMargins;
        private LegacyOpeningFacility facility;
        private LegacyOpeningClubBackdrop backdrop;
        private int visibleBaseLevel;
        private LegacyOpeningSave save;
        private LegacyOpeningCareerLibrary careerLibrary;
        private LegacyOpeningTitleSaves managerSaveDialog;
        private Action returnFromManagerSave;
        private LegacyOpeningCareerMenu careerMenu;
        private LegacyPlayerCareerView playerCareer;
        private LegacyOpeningMobaMatchRunner matchRunner;
        private bool hasMatchRunnerOverride;
        private bool useOriginalEntry, loadingProfile;
        private GameObject titleSettings;
        private bool closeRequested;

        public void SetMobaMatchRunner(LegacyOpeningMobaMatchRunner runner)
        {
            hasMatchRunnerOverride = true;
            matchRunner = runner;
            home?.SetMobaMatchRunner(runner);
        }

        private void Awake()
        {
            leagueSelection = Instantiate(leagueSelectionPrefab, transform);
            leagueSelection.name = leagueSelectionPrefab.name;
            leagueSelection.gameObject.SetActive(false);
            teamInit = Instantiate(teamInitPrefab, transform);
            teamInit.name = teamInitPrefab.name;
            teamInit.gameObject.SetActive(false);
            settings = Instantiate(settingsPrefab, transform);
            settings.name = settingsPrefab.name;
            settings.gameObject.SetActive(false);
            playerEdit = Instantiate(playerEditPrefab, transform);
            playerEdit.name = playerEditPrefab.name;
            playerEdit.gameObject.SetActive(false);
            staffEdit = Instantiate(staffEditPrefab, transform);
            staffEdit.name = staffEditPrefab.name;
            staffEdit.gameObject.SetActive(false);
            form.Confirmed += OpenLeagueSelection;
            form.Cancelled += CloseForm;
            leagueSelection.Back += ReturnToForm;
            leagueSelection.Confirmed += OpenTeamInit;
            teamInit.Back += ReturnToLeagueSelection;
            teamInit.Confirmed += EnterClubHome;
            teamInit.EditPlayer += OpenPlayerEditor;
            teamInit.EditStaff += OpenStaffEditor;
            settings.Confirmed += ConfirmClubSettings;
            playerEdit.Closed += ClosePlayerEditor;
            staffEdit.Closed += CloseStaffEditor;
            reopen.onClick.AddListener(ReopenForm);
            if (Application.platform == RuntimePlatform.WindowsPlayer)
                Application.wantsToQuit += QueueWindowClose;
        }

        // Unity 6000.3.30f1 can crash during teardown inside the Windows close callback.
        // Let the window message return, then quit from the normal player loop.
        private bool QueueWindowClose()
        {
            closeRequested = true;
            return false;
        }

        private void QuitPlayer(int exitCode)
        {
            Application.wantsToQuit -= QueueWindowClose;
            Application.Quit(exitCode);
        }

        private void OnDestroy()
        {
            Application.wantsToQuit -= QueueWindowClose;
            if (useOriginalEntry)
                LegacyTitleSettingsView.SetTitleAudioActive(false);
            if (facility != null && league != null)
                league.Construction.LevelsChanged -= RefreshFacilityRooms;
            form.Confirmed -= OpenLeagueSelection;
            form.Cancelled -= CloseForm;
            if (leagueSelection != null)
            {
                leagueSelection.Back -= ReturnToForm;
                leagueSelection.Confirmed -= OpenTeamInit;
            }
            if (teamInit != null)
            {
                teamInit.Back -= ReturnToLeagueSelection;
                teamInit.Confirmed -= EnterClubHome;
                teamInit.EditPlayer -= OpenPlayerEditor;
                teamInit.EditStaff -= OpenStaffEditor;
            }
            if (settings != null)
                settings.Confirmed -= ConfirmClubSettings;
            if (playerEdit != null)
                playerEdit.Closed -= ClosePlayerEditor;
            if (staffEdit != null)
                staffEdit.Closed -= CloseStaffEditor;
            reopen.onClick.RemoveListener(ReopenForm);
        }

        private void Start()
        {
            if (Application.isEditor)
                return; // Editor validation starts with a fresh opening and tests checkpoints in its own directory.
            BeginOriginalEntry(LegacyLocalProfile.SaveDirectory);
        }

        private void BeginOriginalEntry(string directory)
        {
            useOriginalEntry = true;
            LegacyTitleSettingsView.ApplyStored();
            form.gameObject.SetActive(false);
            menu.SetActive(false);
            status.transform.parent.gameObject.SetActive(false);
            LegacyStartupSequence.Show(transform, () =>
            {
                EnableCareerMenu(directory);
                careerMenu.ShowTitle();
            });
        }

        private void LateUpdate()
        {
            bool visible = facilityCamera != null && facility != null && facility.isActiveAndEnabled &&
                home != null && home.isActiveAndEnabled;
            if (visible && backdrop == null && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                if (!facilityCamera.TryGetComponent(out backdrop))
                    backdrop = facilityCamera.gameObject.AddComponent<LegacyOpeningClubBackdrop>();
            }
            if (backdrop != null)
            {
                backdrop.BlurBackground = visible && home.BlurFacility;
                if (backdrop.enabled != visible)
                    backdrop.enabled = visible;
            }
        }

        private void OnDisable()
        {
            if (backdrop != null)
                backdrop.enabled = false;
        }

        private void Update()
        {
            if (savingProfile)
                return;
            if (closeRequested)
            {
                QuitPlayer(0);
                return;
            }
            if (loadingProfile)
                return;
            playerCareer?.AdvancePlayerFrame(Time.unscaledDeltaTime);
            if (playerCareer != null && Input.GetKeyDown(KeyCode.Return))
                playerCareer.ConfirmPreparationFromKeyboard();
            if (Input.GetKeyDown(KeyCode.Escape))
                HandleEscape();
        }

        private void HandleEscape()
        {
            if (savingProfile || loadingProfile || closeRequested)
                return;
            if (titleSettings != null && titleSettings.activeInHierarchy)
            {
                // The uGUI dropdown receives the same Cancel event. Let it dismiss
                // its list without also dismissing the underlying settings page.
                if (!titleSettings.GetComponentsInChildren<Dropdown>().Any(dropdown =>
                        dropdown.transform.Find("Dropdown List") != null))
                    titleSettings.GetComponent<LegacyTitleSettingsView>().Cancel();
                return;
            }
            if (managerSaveDialog?.TryCancelFromKeyboard() == true ||
                careerMenu?.TryCancelFromKeyboard() == true)
                return;
            if (home != null && home.PauseOpen && settings.isActiveAndEnabled)
            {
                settings.CloseWithoutApplying();
                return;
            }
            if (home != null && home.TogglePauseFromKeyboard())
                return;
            playerCareer?.ExitPracticeMatch();
        }

        internal void EnableCareerMenu(string directory)
        {
            careerLibrary = new LegacyOpeningCareerLibrary(directory);
            careerMenu = new LegacyOpeningCareerMenu(transform, status.font, ReopenForm, LoadCareer, OpenPlayerCareer,
                OpenTitleSettings, () => playerCareer.LatestTitleSave(),
                () => OpenFromStoryTitle(playerCareer.ContinueFromTitle),
                () => playerCareer.LoadFromTitle(careerMenu.Root, OpenFromStoryTitle, careerMenu.OriginalStories()));
            careerMenu.BindFileManagement(ReadCareerEntries, DeleteCareerSlot, BrowseCareerDirectory);
            careerMenu.BindOriginalCopies(careerLibrary.OriginalCopies);
            careerMenu.BindManagerImport(ImportManagerCopy);
            careerMenu.BindStoryImport((path, identity) =>
                OpenFromStoryTitle(() => playerCareer.ImportStoryCopy(path, identity)));
            if (useOriginalEntry)
                careerMenu.BindLatestRecovery(ReadLatestRecovery);
            playerCareer = new LegacyPlayerCareerView(transform, status.font, directory, PlayerCareerUnlocked, () => ShowCareerMenu());
            playerCareer.BindTitle(useOriginalEntry ? open => StartCoroutine(LoadPlayerProfile(open)) : null,
                useOriginalEntry ? () => careerMenu.ShowTitle() : null, careerMenu.RefreshStorySaves);
            CloseForm();
        }

        private void OpenTitleSettings()
        {
            if (titleSettings == null)
                titleSettings = LegacyTitleSettingsView.Show(transform, status.font, () =>
                {
                    titleSettings = null;
                    careerMenu?.RefreshLanguage();
                });
        }

        private void OpenFromStoryTitle(Action open)
        {
            SetTitleAudio(false);
            careerMenu.Hide();
            open();
        }

        private void OpenPlayerCareer() => OpenFromStoryTitle(playerCareer.Show);

        private bool PlayerCareerUnlocked()
        {
            try
            {
                return careerLibrary.CanStartStory();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }

        private void ImportManagerCopy(string path, string fingerprint)
        {
            bool Resume(Action<float> progress)
            {
                try
                {
                    string fileName = careerLibrary.ImportManager(path, fingerprint);
                    return RestoreCareer(fileName, progress);
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
                    or InvalidOperationException or ArgumentException or NotSupportedException or OverflowException
                    or IndexOutOfRangeException or KeyNotFoundException)
                {
                    ShowCareerMenu(LegacyTitleGameSettings.English
                        ? "Cannot resume this copy. Check the original file and the destination slot."
                        : "无法接续此副本，请检查原文件和目标存档。");
                    return false;
                }
            }
            if (useOriginalEntry)
                StartCoroutine(LoadManager(Resume));
            else
                Resume(null);
        }

        private void LoadCareer(string fileName)
        {
            if (useOriginalEntry)
                StartCoroutine(LoadManager(progress => RestoreCareer(fileName, progress)));
            else
                RestoreCareer(fileName, null);
        }

        private bool RestoreCareer(string fileName, Action<float> progress, bool fromPause = false)
        {
            try
            {
                var store = careerLibrary.Open(fileName);
                var checkpoint = store.Load() ?? throw new InvalidDataException("Career slot no longer exists.");
                var source = LegacyOpeningCareerLibrary.IsRecoveryFile(fileName)
                    ? careerLibrary.Open(LegacyOpeningCareerLibrary.SourceFileFor(fileName)) : store;
                if (source != store && !source.PrepareOverwrite())
                    throw new InvalidDataException("The original source slot no longer exists.");
                progress?.Invoke(.3f);
                var resumed = checkpoint.Restore();
                progress?.Invoke(.7f);
                var draft = LegacyOpeningMobaDraft.RestoreCompleted(resumed.League, resumed.Day, checkpoint.draft);
                ReleaseHome();
                league = resumed.League;
                SetTitleAudio(false);
                form.gameObject.SetActive(false);
                careerMenu.Hide();
                OpenHome(resumed.Day);
                if (draft != null)
                {
                    home.OpenDraft(draft);
                    if (checkpoint.draftAtHome)
                        home.ParkDraft();
                }
                else
                    home.ResumeMobaPreparation(checkpoint.mobaPreparation);
                ActivateSaveSlot(source, checkpoint.saveName, source == store ? null : store);
                return true;
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or
                InvalidOperationException or ArgumentException)
            {
                Debug.LogWarning($"Career slot could not be resumed: {error.Message}");
                if (fromPause && home != null)
                {
                    var message = GameText.Localize("无法读取该存档。", "Could not read this save.");
                    if (managerSaveDialog?.ShowFileError(message) != true)
                        ShowStatus(message);
                    return false;
                }
                ReleaseHome();
                ShowCareerMenu(GameText.Localize("无法读取该存档。可以选择其他存档。", "Could not read this save. Choose another one."));
                return false;
            }
        }

        private bool BeginProfileLoad()
        {
            if (loadingProfile)
                return false;
            loadingProfile = true;
            // The loading art absorbs clicks. Clear the selection so Submit cannot activate a hidden button.
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
            return true;
        }

        private IEnumerator LoadManager(Func<Action<float>, bool> work)
        {
            if (!BeginProfileLoad())
                yield break;
            var overlay = LegacyOpeningScheduleView.Rect("Manager Profile Loading Layer", transform, Vector2.zero, Vector2.one);
            var finished = false;
            var loading = LegacyLoginLoading.Show(overlay, status.font, () => finished = true, LegacyTitleGameSettings.English);
            try
            {
                yield return null;
                if (!work(loading.ReportProgress))
                    yield break;
                overlay.SetAsLastSibling();
                loading.Complete();
                while (!finished)
                    yield return null;
            }
            finally
            {
                if (!finished)
                    loading.Cancel();
                Destroy(overlay.gameObject);
                loadingProfile = false;
            }
        }

        private IEnumerator LoadPlayerProfile(Action open)
        {
            if (!BeginProfileLoad())
                yield break;
            try
            {
                yield return LegacyPlayerCareerLoadPanel.Show(transform, open);
            }
            finally
            {
                loadingProfile = false;
            }
        }

        private void SetTitleAudio(bool active)
        {
            if (useOriginalEntry)
                LegacyTitleSettingsView.SetTitleAudioActive(active);
        }

        private void OnApplicationQuit()
        {
            if (home != null)
                SaveCheckpoint(home.CurrentDate);
        }

        private void SaveCheckpoint(DateTime day)
        {
            TrySaveRecovery(day);
        }

        private bool TrySaveCheckpoint(DateTime day)
        {
            if (save == null)
                return false;
            try
            {
                if (useOriginalEntry && LegacyOpeningCareerLibrary.IsAutomaticFile(save.FileName))
                {
                    var manual = PrepareCareerStore(LegacyOpeningCareerLibrary.ManualFileFor(save.FileName));
                    manual.WriteNamed(CaptureCurrentCareer(day), activeSaveName);
                    ActivateSaveSlot(manual, activeSaveName);
                }
                else
                    save.WriteNamed(CaptureCurrentCareer(day), activeSaveName);
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Opening checkpoint could not be saved: {error.Message}");
                ShowStatus(GameText.Localize("生涯存档写入失败，请检查目录权限和其他游戏实例。", "Could not save the career. Check folder permissions and other running copies of the game."));
                return false;
            }
        }

        private LegacyOpeningSave.Checkpoint CaptureCurrentCareer(DateTime day)
        {
            var checkpoint = league.CaptureCheckpoint(day);
            home.CaptureMobaProgress(checkpoint);
            return checkpoint;
        }

        private void ShowManagerSaveDialog(bool saving, Action onReturn = null)
        {
            if (home == null || !home.CanLeaveCareer || loadingProfile)
            {
                onReturn?.Invoke();
                return;
            }
            managerSaveDialog ??= new LegacyOpeningTitleSaves(transform, status.font, "Manager Local Save Panel",
                "Manager Save Slot", "Load Manager Career", "Close Manager Save Panel", () =>
                {
                    var resume = returnFromManagerSave;
                    returnFromManagerSave = null;
                    resume?.Invoke();
                });
            managerSaveDialog.SaveWithProgress = SaveWithProgress;
            returnFromManagerSave = onReturn;
            managerSaveDialog.Show(ReadManagerSlots(), ReadManagerSlots, BrowseCareerDirectory, confirmLoad: true,
                newSlot: saving ? name => SaveManagerSlot(null, name) : null, suggestedName: DefaultSaveName());
        }

        private string DefaultSaveName() => $"{DateTime.Now:yyyy-MM-dd} {league.PlayerClub.Name}";

        private IReadOnlyList<LegacyOpeningTitleSaves.Slot> ReadManagerSlots() =>
            ReadCareerEntries().Select(entry => new LegacyOpeningTitleSaves.Slot(entry.DisplayName,
                entry.Day, entry.ModifiedAtUtc, entry.Available ? () => LoadManagerSlot(entry) : null,
                save?.FileName != entry.FileName ? () => DeleteCareerSlot(entry) : null,
                entry.Automatic ? null : () => SaveManagerSlot(entry, entry.DisplayName), entry.Automatic,
                pendingTacticsGame: entry.PendingTacticsGame, card: entry)).ToArray();

        private IReadOnlyList<LegacyOpeningCareerLibrary.Entry> ReadCareerEntries()
        {
            try
            {
                return careerLibrary.Entries();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                ReportCareerFileError(error, GameText.Localize("无法读取本地存档目录。", "Could not read the local save folder."));
                return Array.Empty<LegacyOpeningCareerLibrary.Entry>();
            }
        }

        private bool SaveManagerSlot(LegacyOpeningCareerLibrary.Entry entry, string name)
        {
            if (home == null || !home.CanLeaveCareer || loadingProfile)
                return false;
            try
            {
                var target = entry == null ? careerLibrary.NewSlot() :
                    save?.FileName == entry.FileName ? save : careerLibrary.Open(entry.FileName);
                if (entry != null && target != save)
                    target.PrepareOverwrite();
                name = string.IsNullOrWhiteSpace(name) ? DefaultSaveName() : name;
                target.WriteNamed(CaptureCurrentCareer(home.CurrentDate), name, entry?.ModifiedAtUtc);
                ActivateSaveSlot(target, name);
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return ReportCareerFileError(error, GameText.Localize("无法保存。请刷新列表后重试。", "Could not save. Reopen the list or save under a new name."));
            }
        }

        private void LoadManagerSlot(LegacyOpeningCareerLibrary.Entry entry)
        {
            if (home == null || !home.CanLeaveCareer || loadingProfile)
                return;
            StartCoroutine(LoadManager(progress => RestoreCareer(entry.FileName, progress, fromPause: true)));
        }

        private bool DeleteCareerSlot(LegacyOpeningCareerLibrary.Entry entry)
        {
            if (save?.FileName == entry.FileName)
                return false;
            try
            {
                careerLibrary.Delete(entry);
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return ReportCareerFileError(error, GameText.Localize("无法删除该存档。", "Could not delete this save."));
            }
        }

        private void BrowseCareerDirectory()
        {
            try
            {
                careerLibrary.OpenDirectory();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
            {
                ReportCareerFileError(error, GameText.Localize("无法打开存档目录。", "Could not open the save folder."));
            }
        }

        private bool ReportCareerFileError(Exception error, string message)
        {
            Debug.LogWarning($"Manager save file operation failed: {error.Message}");
            if (managerSaveDialog?.ShowFileError(message) != true && careerMenu?.ShowSaveError(message) != true)
                ShowStatus(message);
            return false;
        }

        private void OpenLeagueSelection(LegacyCreateClubForm.Request request)
        {
            if (!LegacyOpeningConfig.SupportsManagerOpening((Game)request.GameType, request.Nation, request.Division))
            {
                ShowStatus(GameText.Localize("所选国家或地区没有此项目的联赛。", "No league for this game is available in the selected country or region."));
                return;
            }
            if (!Enum.IsDefined(typeof(Finance), request.FinanceLevel))
            {
                ShowStatus(GameText.Localize("请选择初始财政。", "Select the starting finances."));
                return;
            }

            if (useOriginalEntry)
                StartCoroutine(LoadManager(progress => InitializeLeague(request, progress)));
            else
                InitializeLeague(request, null);
        }

#if UNITY_EDITOR
        // Keep the full opening flow reproducible, including the randomly generated roster.
        public int? ValidationSeed { private get; set; }
#endif
        private bool InitializeLeague(LegacyCreateClubForm.Request request, Action<float> progress)
        {
            SetTitleAudio(false);
            var config = LegacyOpeningConfig.Load(request.Nation, (Game)request.GameType, 2, (Finance)request.FinanceLevel);
            progress?.Invoke(.45f);
            var club = new LegacyOpeningLeague.ClubIdentity(request.Name, request.Nickname,
                request.BadgeFigure, request.Nation, request.Region);
            int NewSeed()
            {
#if UNITY_EDITOR
                if (ValidationSeed is int seed) return seed;
#endif
                return Guid.NewGuid().GetHashCode();
            }
            league = new LegacyOpeningLeague(config, club, NewSeed(), NewSeed());
            league.ManagerTutorial.SetEnabled(useOriginalEntry && request.Tutorial);
            progress?.Invoke(.85f);
            form.gameObject.SetActive(false);
            ShowLeagueSelection();
            return true;
        }

        private void ShowLeagueSelection()
        {
            leagueSelection.gameObject.SetActive(true);
            leagueSelection.Show(league, form.BadgePalette);
            ShowStatus(GameText.Localize("请选择要加入的联赛。", "Select a league to join."));
        }

        private void OpenTeamInit(int leagueId)
        {
            league.SelectLeague(leagueId);
            teamInit.Show(league, leagueSelection.SelectedLeagueName, form.BadgePalette);
            teamInit.SetInputEnabled(false);
            settings.Show(league.Settings);
            leagueSelection.gameObject.SetActive(false);
            status.transform.parent.gameObject.SetActive(false);
        }

        private void ReturnToLeagueSelection()
        {
            league.BackToLeagueSelection();
            teamInit.gameObject.SetActive(false);
            ShowLeagueSelection();
        }

        private void ConfirmClubSettings()
        {
            if (home == null)
                teamInit.SetInputEnabled(true);
            else
                TrySaveRecovery(home.CurrentDate);
        }

        private void EnterClubHome()
        {
            if (league.Stage != LegacyOpeningLeague.OpeningStage.TeamSetup)
                return;

            league.ConfirmTeam();
            league.AdvanceAiReserveDeals(league.OpeningDate);
            teamInit.gameObject.SetActive(false);
            OpenHome(league.OpeningDate);
            TrySaveCheckpoint(home.CurrentDate);
        }

        private void OpenHome(DateTime day)
        {
            var reference = TryGetComponent<CanvasScaler>(out var scaler) ? scaler.referenceResolution : new Vector2(1920, 1080);
            managerMargins = CreateManagerMargins(reference * .5f);
            home = Instantiate(homePrefab, transform, false);
            // The manager HUD shares absolute 1920-wide coordinates with the match panels.
            // Expand the canvas at other aspect ratios but keep this frame and its top inset together.
            var frame = (RectTransform)home.transform;
            var offset = frame.anchoredPosition;
            var size = frame.sizeDelta;
            frame.anchorMin = frame.anchorMax = new Vector2(.5f, .5f);
            frame.sizeDelta = reference + size;
            frame.anchoredPosition = offset;
            if (hasMatchRunnerOverride)
                home.SetMobaMatchRunner(matchRunner);
            else
                home.EnableNativeMobaMatchRunner();
            home.leaveBankruptCareer = ReturnToCareerMenu;
            if (careerLibrary != null)
                home.SaveWorldTitle = SaveWorldTitle;
            home.Show(league, day);
            RefreshFacilityRooms();
            league.Construction.LevelsChanged += RefreshFacilityRooms;
            home.CheckpointChanged += SaveCheckpoint;
            if (careerLibrary != null)
                home.ManagerMatchCompleted += careerLibrary.UnlockStory;
            if (useOriginalEntry)
            {
                autoSaveSchedule = new LegacyAutoSaveSchedule();
                home.CalendarDayAdvanced += SaveOnCalendarAdvance;
                home.SavePreparationAs = resume => ShowManagerSaveDialog(true, resume);
                home.BindOriginalPause(() => SaveWithProgress(() => TrySaveCheckpoint(home.CurrentDate),
                    saved => { if (!saved) home.TogglePauseFromKeyboard(); }),
                    () => ShowManagerSaveDialog(true), () => ShowManagerSaveDialog(false),
                    ReturnToCareerMenu, OpenTitleSettings, () => settings.Show(league.Settings));
            }
            else if (careerMenu != null)
                home.AddCareerMenuButton(ReturnToCareerMenu);
        }

        private void ReturnToCareerMenu()
        {
            if (home == null || !home.CanLeaveCareer || !TrySaveRecovery(home.CurrentDate))
                return;
            LeaveManagerHome();
        }

        private void SaveWorldTitle(Action onFailure) =>
            SaveWithProgress(() => SaveManagerSlot(null, DefaultSaveName()), saved =>
            {
                if (saved)
                    LeaveManagerHome();
                else
                    onFailure();
            });

        private void LeaveManagerHome()
        {
            ReleaseHome();
            ShowCareerMenu();
            if (useOriginalEntry)
                careerMenu.ShowTitle();
        }

        private RectTransform CreateManagerMargins(Vector2 half)
        {
            // The world camera fills the window. Mask only the area outside the authored UI.
            var root = (RectTransform)new GameObject("Manager Margins", typeof(RectTransform)).transform;
            root.SetParent(transform, false);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            var x = Vector2.right * half.x;
            var y = Vector2.up * half.y;
            Cover("Left", Vector2.zero, new Vector2(.5f, 1), Vector2.zero, -x);
            Cover("Right", new Vector2(.5f, 0), Vector2.one, x, Vector2.zero);
            Cover("Bottom", Vector2.zero, new Vector2(1, .5f), Vector2.zero, -y);
            Cover("Top", new Vector2(0, .5f), Vector2.one, y, Vector2.zero);
            return root;

            void Cover(string edge, Vector2 min, Vector2 max, Vector2 start, Vector2 end)
            {
                var image = new GameObject(edge, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                var rect = image.rectTransform;
                rect.SetParent(root, false);
                rect.anchorMin = min;
                rect.anchorMax = max;
                rect.offsetMin = start;
                rect.offsetMax = end;
                image.color = Color.black;
            }
        }

        private void ReleaseHome()
        {
            returnFromManagerSave = null;
            managerSaveDialog?.Hide();
            if (facility != null && league != null)
            {
                league.Construction.LevelsChanged -= RefreshFacilityRooms;
                facility.gameObject.SetActive(false);
                Destroy(facility.gameObject);
            }
            if (home != null)
            {
                home.CheckpointChanged -= SaveCheckpoint;
                home.CalendarDayAdvanced -= SaveOnCalendarAdvance;
                home.gameObject.SetActive(false);
                Destroy(home.gameObject);
            }
            if (managerMargins != null)
            {
                managerMargins.gameObject.SetActive(false);
                Destroy(managerMargins.gameObject);
                managerMargins = null;
            }
            home = null;
            facility = null;
            visibleBaseLevel = 0;
            league = null;
            ActivateSaveSlot(null, null);
            autoSaveSchedule = null;
        }

        private void RefreshFacilityRooms()
        {
            var construction = league.Construction;
            int level = construction.GetLevel(LegacyOpeningFacilityCatalog.Home);
            if (facility == null || visibleBaseLevel != level)
            {
                var template = level == 1 ? facilityPrefab :
                    Resources.Load<LegacyOpeningFacility>($"Build/Facility/Levels/BuildLevel{level}");
                if (template == null)
                    throw new InvalidOperationException($"Missing the original facility view for level {level}.");
                if (facility != null)
                {
                    facility.gameObject.SetActive(false);
                    Destroy(facility.gameObject);
                }
                facility = Instantiate(template);
                facility.Show(facilityCamera, () => this == null || home == null || !home.isActiveAndEnabled || home.HasOpenPanel ||
                !RectTransformUtility.RectangleContainsScreenPoint((RectTransform)home.transform, Input.mousePosition), league);
                visibleBaseLevel = level;
            }
            facility.RefreshRooms(construction, level);
        }

        private void OpenPlayerEditor(int index)
        {
            playerEdit.Show(league, index);
            teamInit.SetInputEnabled(false);
        }

        private void ClosePlayerEditor()
        {
            teamInit.RefreshPlayerEdits();
            teamInit.SetInputEnabled(true);
        }

        private void OpenStaffEditor(LegacyOpeningStaff.Role role)
        {
            staffEdit.Show(league, role);
            teamInit.SetInputEnabled(false);
        }

        private void CloseStaffEditor()
        {
            teamInit.RefreshStaffEdits();
            teamInit.SetInputEnabled(true);
        }

        private void ReturnToForm()
        {
            league = null;
            leagueSelection.gameObject.SetActive(false);
            status.transform.parent.gameObject.SetActive(false);
            form.gameObject.SetActive(true);
        }

        private void CloseForm()
        {
            form.gameObject.SetActive(false);
            status.transform.parent.gameObject.SetActive(false);
            if (careerMenu != null)
            {
                save = null;
                ShowCareerMenu();
                return;
            }
            menu.SetActive(true);
            reopen.Select();
        }

        private void ReopenForm()
        {
            if (careerMenu != null)
            {
                careerMenu.Hide();
                ActivateSaveSlot(careerLibrary.NewSlot(), null);
                form.ResetNames();
            }
            menu.SetActive(false);
            form.gameObject.SetActive(true);
            form.Reopen();
        }

        private void ShowCareerMenu(string message = "")
        {
            SetTitleAudio(true);
            menu.SetActive(false);
            status.transform.parent.gameObject.SetActive(false);
            try
            {
                careerMenu.Show(careerLibrary.Entries(), message);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Career slots could not be listed: {error.Message}");
                careerMenu.Show(Array.Empty<LegacyOpeningCareerLibrary.Entry>(), GameText.Localize("无法读取本地存档目录。", "Could not read the local save folder."));
            }
        }

        private void ShowStatus(string message)
        {
            status.text = message;
            status.transform.parent.SetAsLastSibling();
            status.transform.parent.gameObject.SetActive(true);
        }
    }
}
