using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.IO;
using ESportsClub.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal enum LegacyFpsHistoryPage { Rounds, Fights, Purchases, Utility, Loadouts, Weapons, Bomb }

    internal sealed class LegacyOpeningFpsSpectatorView
    {
        private const int TeamSize = 5;
        private const float TickInterval = .25f;
        private static Dictionary<string, Sprite> atlas;
        private static readonly Color Defense = new Color32(50, 71, 143, 255);
        private static readonly Color Attack = new Color32(145, 48, 68, 255);

        private readonly LegacyFpsMatchSimulation simulation;
        private readonly LegacyFpsMatchInput input;
        private readonly LegacyOpeningFpsMatchResult archive;
        private readonly int mapNumber;
        private LegacyOpeningFpsReplayPlayback playback;
        private LegacyOpeningFpsReplayPlayback historyPlayback;
        private readonly List<(LegacyFpsRoundResult Result, string First, string Second, int? TacticId, LegacyFpsMatchFrame End)> history = new();
        private readonly Dictionary<int, List<(int Tick, LegacyFpsMatchEvent Kill)>> kills = new();
        private readonly List<(int Round, int Tick, LegacyFpsMatchEvent Event)> bombEvents = new();
        private readonly List<(int Round, int Tick, LegacyFpsMatchEvent Event)> utilityEvents = new();
        private int watchedThrow = -1;
        private LegacyFpsMatchEvent seekLanding;
        private Image landingMarker;
        // From = -1 means a pickup. Teams and lineup slots remain stable across side switches.
        private readonly List<(int Round, int Tick, int Side, int From, int To, string Weapon, bool TeamBuy)> gunEvents = new();
        private int watchedGunIndex = -1;
        private int watchedBombIndex = -1;
        private LegacyFpsMatchEvent lastWatchedKill;
        private int seekRoundTick;
        private GameObject historyPanel;
        private Transform historyStats;
        private bool receiptOpen;
        private LegacyFpsHistoryPage requestedHistory;
        private readonly Button backToHistory;
        private (LegacyFpsHistoryPage Origin, LegacyFpsHistoryPage Page, int Round, int Side, int Slot,
            LegacyFpsMatchEvent Fight) historyReturn;
        // The viewed loadout need not belong to the player pinned in its parent log.
        private (int Index, bool Personal, int ViewedSide, int ViewedSlot, int LogIndex) eventReturn;
        private Action leaveFeed;
        private readonly Button[] clipFights = new Button[2];
        private ReplayProgress historyStatus;
        private bool resumeAfterHistory;
        private readonly GameObject root;
        private readonly LegacyOpeningFpsSpectatorAudio audio;
        private readonly LegacyOpeningFpsMapEffects mapEffects;
        private readonly Text[] scores = new Text[2], sides = new Text[2];
        private readonly Graphic[] teamHeaders = new Graphic[2];
        private readonly Transform rosterHeader;
        private readonly IReadOnlyList<LegacyOpeningLeague.LeagueMember>[] liveMembers;
        private readonly RosterRow[,] rows = new RosterRow[2, TeamSize];
        private readonly Image[,] markers = new Image[2, TeamSize];
        private readonly PlayerToken[,] tokens = new PlayerToken[2, TeamSize];
        private readonly Text mainClock, playbackClock, speedLabel, roundMessage, bombAction;
        private readonly Image bombOnScoreboard, bombOnMap, bombProgress, selection;
        private readonly RectTransform map;
        private readonly Text focusName, focusStats, stackHint;
        private int mapAnchor = -1;
        private int rosterAnchor = -1;
        private bool highlightOnly;
        private LegacyFpsMatchFrame displayedFrame;
        private readonly Button play, speed, finish, tacticButton, previousRound, nextRound;
        private readonly Text nextPlan;
        private bool shopQueued, lastQueued;
        private int lastPlanRound;
        private LegacyFpsTacticCommand lastPlan;
        private readonly ScrollRect scroll;
        private readonly Vector2 logUpperEdge;
        private readonly TMP_Text logger;
        private const int LogPageSize = 28;
        private readonly List<string> messages = new();
        private readonly Button olderLog, newerLog;
        private readonly Text logPages;
        private int logPageFromEnd;
        private readonly string[] teamNames = new string[2], teamBadges = new string[2];
        private readonly Color[] badgeColors;
        private readonly Action<LegacyFpsMatchFrame> completed;
        private readonly Action close;
        private LegacyOpeningMobaFinishView finishTransition;
        private LegacyFpsMatchFrame settled;
        private float elapsed, finishElapsed;
        private int rate = 1, selectedSide = -1, selectedSlot = -1, lastReportedRound, seekRound;
        private int pinnedSide = -1, pinnedSlot = -1;
        private bool waitForPointerMotion;
        private bool paused, skipping, replayFailed;
        private bool slowMotion, hoveringSpeed;
        private int lastPresentationRound;
        private LegacyOpeningFpsRoundTacticsView tacticsPanel;
        private LegacyOpeningFpsRoundReviewView roundReview;
        private LegacyFpsMatchFrame pendingRoundReview;
        private float roundEndRemaining;
        private LegacyOpeningFpsRoundBackground roundBackground;
        private readonly Action<LegacyFpsMatchFrame> openRoundReview;
        private readonly List<LegacyFpsMatchFrame> currentFrames = new();
        private readonly List<int> roundEnds = new();
        private delegate void WatchClip(int round, int tick, int side, int slot, LegacyFpsMatchEvent landing = null,
            Action opened = null);
        private readonly WatchClip watchRound;
        private Action prepareRound;
        private Action<int, LegacyFpsBuyMode> editHistoricalBuy;
        private Action<int, int> editHistoryEquipment;
        private Action<LegacyFpsRoundResult, int> repeatUtility;
        private LegacyOpeningFpsSpectatorView instantReplay;
        private readonly RoundClip clip;
        private int clipIndex;

        private sealed class RoundClip
        {
            internal LegacyFpsMatchInput Input;
            internal LegacyFpsBattlefield Battlefield;
            internal IReadOnlyList<LegacyFpsMatchFrame> Frames;
            internal int Start, Side, Slot;
            internal LegacyFpsMatchEvent Landing;
            internal int NextRound;
            internal bool NextDefense;
            internal Action<Text> Reuse;
            internal Action<int, int> PinAndShowFights;
        }

        private bool IsReplay => archive != null;
        // Index, forward playback and rewind all need the same actual purchases as the live HUD.
        private LegacyOpeningFpsReplayPlayback ObserverPlayback() =>
            new(archive.Replay, archive.PlayerRounds, archive.OpponentRounds, recordPresetReceipts: true);
        private LegacyFpsBattlefield Battlefield => clip?.Battlefield ?? (IsReplay ? playback.Battlefield : simulation.Battlefield);
        private LegacyFpsMatchFrame CaptureFrame() => clip != null ? clip.Frames[clipIndex] :
            IsReplay ? playback.Capture() : simulation.Capture();

        internal LegacyOpeningFpsSpectatorView(Transform parent, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture,
            IReadOnlyList<LegacyOpeningLeague.LeagueMember> first, IReadOnlyList<LegacyOpeningLeague.LeagueMember> second,
            int seed, int mapId, Action<LegacyFpsMatchFrame> completed, Action close,
            LegacyOpeningFpsMatchResult archive = null, bool configureOpeningRound = false, bool? firstOnDefense = null)
            : this(parent, league, fixture, first, second, seed, mapId, completed, close, archive,
                configureOpeningRound, firstOnDefense, null)
        {
        }

        private LegacyOpeningFpsSpectatorView(Transform parent, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture,
            IReadOnlyList<LegacyOpeningLeague.LeagueMember> first, IReadOnlyList<LegacyOpeningLeague.LeagueMember> second,
            int seed, int mapId, Action<LegacyFpsMatchFrame> completed, Action close,
            LegacyOpeningFpsMatchResult archive, bool configureOpeningRound, bool? firstOnDefense, RoundClip clip)
        {
            this.completed = completed;
            this.close = close;
            this.archive = archive;
            mapNumber = archive?.GameNumber ?? (fixture.BestOf > 1 ? league.GetFpsGames(fixture).Count + 1 : 1);
            this.clip = clip;
            input = IsReplay ? archive.Replay.Input :
                clip?.Input ?? league.CreateFpsMatchInput(fixture, first, second, seed, mapId, firstOnDefense);
            if (IsReplay)
                playback = ObserverPlayback();
            else if (clip == null)
                simulation = new LegacyFpsMatchSimulation(input) { RecordPresetReceipts = true };
            root = LegacyOpeningFpsPresentation.Load("fps_spectator", parent);
            root.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            root.name = clip != null ? "FPS Instant Replay" : IsReplay ? "FPS Replay" : "FPS Spectator";
            var hud = root.transform;
            audio = new LegacyOpeningFpsSpectatorAudio(hud);
            map = CreateBattlefield(hud, Battlefield.TextureResourcePath);
            mapEffects = new LegacyOpeningFpsMapEffects(map, Battlefield);
            // CSGame uses the same green selection sprite behind both CT and T.
            selection = Token("Player Selection", map, Vector2.one * (PlayerToken.Diameter * 1.2f));
            selection.sprite = FpsSprite("fps_player_ct_effect");
            selection.color = new Color32(147, 255, 75, 255);
            selection.gameObject.SetActive(false);
            bombOnMap = Token("C4", map, new Vector2(20, 20));
            var score = hud.Find("GameScoreBoard");
            bombOnScoreboard = score.Find("bomb").GetComponent<Image>();
            bombOnMap.sprite = bombOnScoreboard.sprite;
            mainClock = LegacyOpeningFpsPresentation.Label(score, "txt_roundTime");
            // The English font needs a taller line box at 720p, even for a single line.
            bombAction = HistoryText(map, "FPS Bomb Action", "", 0, 0, 184, 36, 20);
            bombAction.resizeTextMinSize = 18;
            var outline = bombAction.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(1f, -1f);
            var track = Token("Progress", bombAction.transform, new Vector2(100, 8));
            track.rectTransform.anchoredPosition = new Vector2(0, -22);
            track.color = new Color32(14, 18, 22, 232);
            bombProgress = Overlay("Fill", track.transform);
            bombProgress.raycastTarget = false;
            bombProgress.rectTransform.pivot = new Vector2(0, .5f);
            bombProgress.rectTransform.offsetMin = Vector2.one;
            bombProgress.rectTransform.offsetMax = -Vector2.one;

            var headerBars = Enumerable.Range(0, hud.childCount).Select(hud.GetChild)
                .Where(item => item.name == "TeamSwitch")
                .OrderByDescending(item => ((RectTransform)item).anchoredPosition.y).ToArray();

            var firstTeam = IsReplay ? null : league.GetMatchTeam(fixture.Team1Id);
            var secondTeam = IsReplay ? null : league.GetMatchTeam(fixture.Team2Id);
            var liveTeams = new[] { firstTeam, secondTeam };
            liveMembers = new[] { first, second };
            badgeColors = league.IdentityEditConfig.Colors;
            rosterHeader = headerBars[0];
            for (int side = 0; side < 2; side++)
            {
                int teamSide = side;
                int teamNumber = side + 1;
                var snapshot = IsReplay ? (side == 0 ? archive.Replay.FirstTeam : archive.Replay.SecondTeam) : null;
                teamNames[side] = IsReplay ? snapshot.Name : liveTeams[side].Name;
                teamBadges[side] = IsReplay ? snapshot.BadgeFigure : liveTeams[side].BadgeFigure;
                score.Find($"clubicon{teamNumber}").GetComponent<LegacyClubBadgeView>().ShowFigure(teamBadges[side], badgeColors);
                LegacyOpeningFpsPresentation.Label(score, $"txt_team{teamNumber}").text = teamNames[side];
                scores[side] = LegacyOpeningFpsPresentation.Label(score, $"txt_team{teamNumber}Score");
                sides[side] = LegacyOpeningFpsPresentation.Label(score, $"txt_team{teamNumber}Side");
                // PlayerInfo is top-left anchored. Keep its header in that same coordinate
                // system so taller canvases cannot put the replay controls under player rows.
                var bar = (RectTransform)headerBars[side];
                var offset = bar.anchoredPosition + new Vector2(960, -540);
                bar.anchorMin = bar.anchorMax = Vector2.up;
                bar.anchoredPosition = offset;
                var teamHeader = bar.Find($"Bth_Team{teamNumber}").GetComponent<Button>();
                teamHeaders[side] = teamHeader.targetGraphic;
                LegacyOpeningFpsPresentation.Label(teamHeader.transform, "Text").text = teamNames[side];
                if (clip != null)
                {
                    // The displayed team name is a disabled label. Reuse the other button on this bar.
                    var fights = clipFights[side] = headerBars[side].Find($"Bth_Team{2 - side}").GetComponent<Button>();
                    fights.name = $"Pin and show fights {teamNumber}";
                    fights.enabled = fights.interactable = true;
                    var rect = (RectTransform)fights.transform;
                    rect.anchoredPosition = new Vector2(430, 0);
                    rect.sizeDelta = new Vector2(410, 44);
                    fights.onClick.AddListener(() =>
                    {
                        if (pinnedSide == teamSide)
                            clip.PinAndShowFights(pinnedSide, pinnedSlot);
                    });
                }

                var template = (RectTransform)hud.Find(side == 0 ? "PlayerInfo" : "PlayerInfo2");
                template.gameObject.SetActive(false);
                for (int slot = 0; slot < TeamSize; slot++)
                {
                    int playerSlot = slot;
                    var row = UnityEngine.Object.Instantiate(template, hud, false);
                    row.name = $"Player {teamNumber}-{slot + 1}";
                    row.anchoredPosition = template.anchoredPosition - Vector2.up * (slot * (template.rect.height + 5));
                    var starter = (side == 0 ? input.First : input.Second)[slot];
                    var portrait = IsReplay ? snapshot.Portraits[slot] : default;
                    var person = IsReplay ? default : liveMembers[side][slot].Draft.PlayerIdentity;
                    rows[side, slot] = new RosterRow(this, row, starter.Nickname,
                        IsReplay ? portrait.Figure : person.Figure, IsReplay ? portrait.CustomFigure : person.CustomFigure,
                        () => SelectPlayer(teamSide, playerSlot), () => OpenReceipt(teamSide, playerSlot));
                    BindFocus(row, teamSide, playerSlot);
                    if (input.Rules >= LegacyFpsRulesVersion.V11 && starter.Ak47CriticalBonus > 0)
                        rows[side, slot].Skills = new SkillStrip(this, row, starter);
                    row.gameObject.SetActive(true);
                    var marker = markers[side, slot] = Token(row.name, map, new Vector2(25, 25));
                    BindFocus(marker.transform, teamSide, playerSlot, isMarker: true);
                    var pick = marker.gameObject.AddComponent<Button>();
                    pick.targetGraphic = marker;
                    pick.transition = Selectable.Transition.None;
                    pick.navigation = new Navigation { mode = Navigation.Mode.None };
                    pick.onClick.AddListener(() => PickMarker(teamSide, playerSlot));
                    marker.color = Color.clear;
                    // Both teams use the same upright slot digits from UI/common.
                    var digit = side == 0
                        ? hud.Find($"Map Number {slot + 1}").GetComponent<Image>()
                        : UnityEngine.Object.Instantiate(tokens[0, slot].Number);
                    tokens[side, slot] = new PlayerToken(marker.transform, digit, input.Rules >= LegacyFpsRulesVersion.V7);
                }
            }

            // The objective can be surrounded by several player markers.
            bombAction.transform.SetAsLastSibling();
            // Keep one name visible at a time so clustered players remain selectable.
            focusName = HistoryText(map, "Player Name", "", 0, 0, 236, 26, 21);
            focusStats = HistoryText(map, "Player Status", "", 0, 0, 236, 24, 18);
            stackHint = HistoryText(map, "Stack Hint", "", 0, 0, 236, 28, 17);
            foreach (var label in new[] { focusName, focusStats, stackHint })
            {
                var border = label.gameObject.AddComponent<Outline>();
                border.effectColor = Color.black;
                border.effectDistance = new Vector2(1, -1);
                label.gameObject.SetActive(false);
            }

            var controller = hud.Find("GameController");
            play = controller.Find("Btn_Play").GetComponent<Button>();
            speed = controller.Find("Btn_PlaySpeed").GetComponent<Button>();
            speedLabel = LegacyOpeningFpsPresentation.Label(speed.transform, "Text");
            // The original X1 label is left-aligned beside the fast-forward arrows.
            speedLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            OnPointer(speed.transform, EventTriggerType.PointerEnter, () => { hoveringSpeed = true; RefreshSpeed(); });
            OnPointer(speed.transform, EventTriggerType.PointerExit, () => { hoveringSpeed = false; RefreshSpeed(); });
            playbackClock = LegacyOpeningFpsPresentation.Label(controller, "txt_timer");
            finish = hud.Find("Btn_Finish").GetComponent<Button>();
            roundMessage = LegacyOpeningFpsPresentation.Label(hud, "Tip/Tips/Panel/Text");
            var messageOutline = roundMessage.gameObject.AddComponent<Outline>();
            messageOutline.effectColor = Color.black;
            messageOutline.effectDistance = new Vector2(1, -1);
            foreach (var graphic in hud.Find("Tip").GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            var log = hud.Find("GameLogger/Scroll View");
            scroll = log.GetComponent<ScrollRect>();
            log.parent.GetComponent<Image>().raycastTarget = false;
            if (log.TryGetComponent(out Image backdrop))
                backdrop.raycastTarget = false;
            log.Find("Viewport").gameObject.AddComponent<LegacyFpsLogViewport>().Markers = markers;
            logUpperEdge = ((RectTransform)log).offsetMax;
            logger = log.Find("Viewport/Content/TextMeshPro Text").GetComponent<TMP_Text>();
            logger.spriteAsset = Resources.Load<TMP_SpriteAsset>("UI/Club/fps_log_icons");
            logger.richText = true;
            logger.parseCtrlCharacters = false;
            play.onClick.AddListener(() =>
            {
                if (clip != null && clipIndex == clip.Frames.Count - 1)
                    SeekClip(clip.Start, true);
                else if (IsReplay && CaptureFrame().WinnerSide.HasValue)
                    SeekReplay(1, rewind: true, resume: true);
                else
                    SetPaused(!paused);
            });
            speed.onClick.AddListener(() =>
            {
                rate = rate % 4 + 1;
                RefreshSpeed();
                if (rate != 1)
                    audio.Stop();
            });
            tacticButton = hud.Find("Btn_Setting").GetComponent<Button>();
            tacticButton.gameObject.SetActive(true);
            // Reuse the original logger viewport and button skin. Keep the full map log outside TMP.
            scroll.scrollSensitivity = 32;
            OnPointer(log, EventTriggerType.Scroll, ContinueLogAtEdge);
            OnPointer(log, EventTriggerType.EndDrag, ContinueLogAtEdge);
            Button LogButton(string key, string label, float x, int offset)
            {
                var button = UnityEngine.Object.Instantiate(tacticButton, log.parent, false);
                button.name = key;
                button.transform.Find("SettingDesc").gameObject.SetActive(false);
                var rect = (RectTransform)button.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
                rect.sizeDelta = new Vector2(138, 36);
                rect.anchoredPosition = new Vector2(x, -21);
                var caption = LegacyOpeningFpsPresentation.Label(rect, "Text");
                caption.rectTransform.sizeDelta = new Vector2(130, 32);
                LegacyOpeningFpsPresentation.FitCaption(caption, label, 20);
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(() => ChangeLogPage(offset));
                button.gameObject.SetActive(false);
                return button;
            }
            olderLog = LogButton("Older log", Localize("更早记录", "Older"), -133, 1);
            newerLog = LogButton("Newer log", Localize("较新记录", "Newer"), 133, -1);
            logPages = HistoryText(log.parent, "Log pages", "", 0, -21, 120, 34, 20);
            logPages.rectTransform.anchorMin = logPages.rectTransform.anchorMax = new Vector2(.5f, 1);
            logPages.gameObject.SetActive(false);
            if (clip != null)
            {
                tacticButton.transform.Find("SettingDesc").gameObject.SetActive(false);
                if (clip.NextRound > 0)
                {
                    var reuse = UnityEngine.Object.Instantiate(tacticButton, hud, false);
                    reuse.name = "Reuse round tactic";
                    ((RectTransform)reuse.transform).anchoredPosition += Vector2.left * 288;
                    var caption = LegacyOpeningFpsPresentation.Label(reuse.transform, "Text");
                    caption.rectTransform.sizeDelta = new Vector2(248, 54);
                    caption.supportRichText = false;
                    if (clip.Reuse != null)
                    {
                        string title = Localize($"第 {clip.NextRound} 回合沿用", $"Reuse in round {clip.NextRound}");
                        LegacyOpeningFpsPresentation.FitCaption(caption, title + "\n" + clip.Frames[0].FirstTactic, 21);
                        reuse.onClick.AddListener(() => clip.Reuse(caption));
                    }
                    else
                    {
                        string side = clip.NextDefense ? "CT" : "T";
                        reuse.interactable = false;
                        LegacyOpeningFpsPresentation.FitCaption(caption,
                            Localize($"第 {clip.NextRound} 回合 · {side}\n无法沿用该战术",
                                $"Round {clip.NextRound} · {side}\nTactic unavailable"), 21);
                    }
                }
                LegacyOpeningFpsPresentation.FitCaption(LegacyOpeningFpsPresentation.Label(tacticButton.transform, "Text"),
                    Localize("从头回看", "Restart round"), 24);
                tacticButton.onClick.AddListener(() => SeekClip(0, true));
                LegacyOpeningFpsPresentation.Label(finish.transform, "txt_timer").text = Localize("返回", "Back");
                finish.onClick.AddListener(close.Invoke);
                pinnedSide = clip.Side;
                pinnedSlot = clip.Slot;
                waitForPointerMotion = clip.Start > 0 || clip.Landing != null || pinnedSlot >= 0;
                RefreshClipPin();
                SeekClip(clip.Start, false);
                FocusPlayer(pinnedSide, pinnedSlot);
                if (clip.Landing != null)
                    ShowLanding(clip.Landing);
                return;
            }
            if (IsReplay)
            {
                tacticButton.transform.Find("SettingDesc").gameObject.SetActive(false);
                LegacyOpeningFpsPresentation.Label(tacticButton.transform, "Text").text = Localize("回合记录", "Round history");
                backToHistory = UnityEngine.Object.Instantiate(tacticButton, hud, false);
                backToHistory.name = "Back to history";
                ((RectTransform)backToHistory.transform).anchoredPosition += Vector2.left * 288;
                LegacyOpeningFpsPresentation.Label(backToHistory.transform, "Text").rectTransform.sizeDelta =
                    new Vector2(248, 52);
                backToHistory.onClick.AddListener(() => BeginHistory(restoreFeed: true));
                backToHistory.gameObject.SetActive(false);
                tacticButton.onClick.AddListener(OpenHistory);
                previousRound = controller.Find("Btn_LastRound").GetComponent<Button>();
                nextRound = controller.Find("Btn_NextRound").GetComponent<Button>();
                previousRound.gameObject.SetActive(true);
                nextRound.gameObject.SetActive(true);
                var previous = (RectTransform)previousRound.transform;
                previous.anchoredPosition = new Vector2(-42, previous.anchoredPosition.y);
                previousRound.onClick.AddListener(() => SeekReplay(Math.Max(1, CaptureFrame().Round - 1), rewind: true));
                nextRound.onClick.AddListener(() => SeekReplay(CaptureFrame().Round + 1, rewind: false));
                LegacyOpeningFpsPresentation.Label(finish.transform, "txt_timer").text = Localize("退出回放", "Exit replay");
                finish.onClick.AddListener(() => close());
            }
            else
            {
                // Reserve the shop for this map only. Only confirmed orders enter the replay.
                nextPlan = LegacyOpeningFpsPresentation.Label(tacticButton.transform, "SettingDesc");
                nextPlan.raycastTarget = false;
                nextPlan.alignment = TextAnchor.MiddleCenter;
                nextPlan.color = new Color32(255, 219, 143, 255);
                nextPlan.gameObject.SetActive(false);
                watchRound = (round, tick, side, slot, landing, opened) => PrepareClip(round, tick, side, slot, landing, ready =>
                {
                    void Return()
                    {
                        instantReplay.root.name = "Closed instant replay";
                        instantReplay.Dispose();
                        instantReplay = null;
                        root.SetActive(true);
                    }
                    ready.PinAndShowFights = (team, player) =>
                    {
                        Return();
                        PinAndShowFights(team, player);
                    };
                    var record = history[round - 1];
                    if (simulation.CanSetNextRoundPlan)
                    {
                        ready.NextRound = simulation.NextRound;
                        ready.NextDefense = simulation.IsNextRoundDefense(0);
                        if (record.TacticId is int id && simulation.CanReuseFirstTeamTactic(record.Result, id))
                            ready.Reuse = feedback => ReuseTactic(id, feedback, Return);
                    }
                    instantReplay = new LegacyOpeningFpsSpectatorView(parent, league, fixture, first, second,
                        seed, mapId, null, Return, null, false, null, ready);
                    opened?.Invoke();
                    audio.Stop();
                    root.SetActive(false);
                });
                var settingLabel = LegacyOpeningFpsPresentation.Label(tacticButton.transform, "Text");
                settingLabel.resizeTextForBestFit = true;
                settingLabel.resizeTextMinSize = 13;
                settingLabel.resizeTextMaxSize = Math.Max(16, settingLabel.fontSize);
                void ShowQueue()
                {
                    settingLabel.text = shopQueued ? Localize("已预约采购", "Buy queued") : Localize("战术暂停", "Tactical pause");
                    RefreshPlanHint();
                }

                void SetControls(bool enabled)
                {
                    play.interactable = speed.interactable = finish.interactable = enabled;
                    tacticButton.interactable = enabled && simulation.CanSetNextRoundPlan;
                }

                void OpenTactics(Action<bool> closed, bool fromReview, bool openingRound = false)
                {
                    audio.StopActionSounds();
                    tacticsPanel = new LegacyOpeningFpsRoundTacticsView(hud, league, firstTeam, secondTeam, simulation,
                        fromReview, confirmed =>
                        {
                            if (confirmed && !fromReview && !openingRound)
                            {
                                shopQueued = tacticsPanel.ShopQueued;
                                ShowQueue();
                            }
                            tacticsPanel = null;
                            closed(confirmed);
                        }, openingRound: openingRound);
                    if (!fromReview && !openingRound && !simulation.CanEditNextRoundEquipment)
                        tacticsPanel.EnableShopQueue(shopQueued);
                }

                openRoundReview = frame =>
                {
                    RememberRound(frame);
                    roundEnds.Add(simulation.ElapsedTicks);
                    void Continue()
                    {
                        roundReview.Dispose();
                        roundReview = null;
                        editHistoricalBuy = null;
                        editHistoryEquipment = null;
                        repeatUtility = null;
                        CloseRoundBackground();
                        mapEffects.Clear();
                        if (frame.WinnerSide.HasValue)
                            Finish(frame);
                        else
                            SetControls(true);
                    }

                    SetControls(false);
                    audio.StopActionSounds();
                    roundBackground = LegacyOpeningFpsRoundBackground.Capture(hud);
                    var reviewShop = new LegacyOpeningFpsBuyWeaponView.ShopSelection();
                    void EditPlan(bool fromSettings = false)
                    {
                        roundReview.SetVisible(false);
                        OpenTactics(confirmed =>
                        {
                            if (confirmed)
                                Continue();
                            else
                                roundReview.SetVisible(true);
                        }, fromReview: true);
                        tacticsPanel.RestoreReviewShop(firstTeam, reviewShop, fromSettings);
                    }

                    editHistoricalBuy = (number, preset) =>
                    {
                        if (historyPanel == null || !simulation.CanEditNextRoundEquipment)
                            return;
                        CloseHistory();
                        EditPlan();
                        tacticsPanel.PreviewPreset(number, preset);
                    };
                    repeatUtility = (round, slot) =>
                    {
                        if (historyPanel == null || !simulation.CanEditNextRoundEquipment ||
                            instantReplay != null || prepareRound != null || round.StartingUtility(0, slot).Total == 0)
                            return;
                        CloseHistory();
                        EditPlan();
                        tacticsPanel.OpenShop(firstTeam, previousUtility: (round, slot));
                    };
                    editHistoryEquipment = (owner, itemId) =>
                    {
                        if (historyPanel == null || !simulation.CanEditNextRoundEquipment ||
                            instantReplay != null || prepareRound != null)
                            return;
                        if (simulation.NextRoundResetsEconomy && LegacyFpsEquipmentDraft.Item(itemId).Slot <= 1)
                            return;
                        CloseHistory();
                        EditPlan();
                        tacticsPanel.OpenShop(firstTeam, owner, itemId);
                    };
                    roundReview = new LegacyOpeningFpsRoundReviewView(hud, league, liveTeams, liveMembers, frame,
                        simulation, FpsSprite, () => EditPlan(fromSettings: true), Continue, OpenHistory,
                        number => watchRound(number, 0, pinnedSide, pinnedSlot));
                    if (shopQueued)
                    {
                        shopQueued = false;
                        ShowQueue();
                        if (!frame.WinnerSide.HasValue && simulation.CanEditNextRoundEquipment)
                        {
                            EditPlan();
                            tacticsPanel.OpenShop(firstTeam);
                        }
                    }
                };

                ShowQueue();
                tacticButton.onClick.AddListener(() =>
                {
                    if (tacticsPanel != null || roundReview != null || skipping || !simulation.CanSetNextRoundPlan)
                        return;
                    SetControls(false);
                    OpenTactics(confirmed =>
                    {
                        SetControls(true);
                        if (!confirmed || simulation.GetPendingNextRoundPlan(0) is not { } plan)
                            return;
                        string side = LegacyOpeningFpsPresentation.SideName(plan.IsDefense);
                        string buy = LegacyOpeningFpsRoundTacticsView.BuyPlanLabel(plan.BuyMode);
                        string label = Localize($"已安排第 {plan.Round} 回合", $"Scheduled round {plan.Round}");
                        string tactic = LegacyOpeningFpsRoundTacticsView.TacticLabel(simulation.GetNextRoundTactic(0).Name,
                            !plan.TacticId.HasValue);
                        Log(plan.Round - 1, $"{label} · {side} · {tactic} · {buy}");
                        logPageFromEnd = 0;
                        RefreshLogger();
                    }, fromReview: false);
                });
                finish.onClick.AddListener(() =>
                {
                    if (skipping || tacticsPanel != null || roundReview != null)
                        return;
                    skipping = true;
                    audio.Stop();
                    mapEffects.Clear();
                    finishTransition = LegacyOpeningMobaFinishView.OpenFps(hud, mainClock.font, league, fixture, first, second, seed);
                    finishTransition.ShowFpsProgress(0, simulation.Capture());
                    play.interactable = speed.interactable = finish.interactable = tacticButton.interactable = false;
                });
                if (configureOpeningRound)
                {
                    SetControls(false);
                    OpenTactics(_ => SetControls(true), fromReview: false, openingRound: true);
                }
            }
            Render(CaptureFrame());
        }

        internal void PreviewOpeningTactic(int tacticId) => tacticsPanel?.PreviewOpeningTactic(tacticId);

        internal LegacyOpeningFpsReplay CaptureReplay(LegacyOpeningLeague.LeagueTeam first, LegacyOpeningLeague.LeagueTeam second) =>
            LegacyOpeningFpsReplay.Capture(input, first, second, simulation.TacticCommands, simulation.ElapsedTicks);

        // UILoadingMatch has a reusable matchup and progress board. Replay work is measured in
        // simulation ticks, so none of the original timed loading animation delays the viewer.
        private sealed class ReplayProgress
        {
            internal readonly RectTransform Board;
            private readonly Slider bar;
            private readonly Text status, context;

            internal ReplayProgress(LegacyOpeningFpsSpectatorView viewer, RectTransform parent, Action cancel = null)
            {
                var source = Resources.Load<GameObject>("UI/Club/match_loading").transform;
                Board = UnityEngine.Object.Instantiate((RectTransform)source.Find("GameBoard"), parent, false);
                Board.name = "Progress";
                Board.anchorMin = Board.anchorMax = Vector2.one * .5f;
                Board.anchoredPosition = Vector2.zero;
                Board.sizeDelta = new Vector2(1920, Board.sizeDelta.y);
                Board.localScale = Vector3.one * Mathf.Min(1f, parent.rect.width / 1920f, parent.rect.height / 620f);

                Text Caption(Transform node, string key, string value)
                {
                    var label = LegacyOpeningFpsPresentation.Label(node, key);
                    label.font = viewer.mainClock.font;
                    label.supportRichText = false;
                    LegacyOpeningFpsPresentation.FitCaption(label, value, label.fontSize);
                    return label;
                }

                Caption(Board, "txt_vs", "VS");
                status = Caption(Board, "txt_loading", "");
                string map = LegacyOpeningFpsResearch.MapName(viewer.input.MapId);
                context = Caption(Board, "txt_hintInfo", Localize($"第 {viewer.mapNumber} 图 · {map}",
                    $"Map {viewer.mapNumber} · {map}"));
                for (int side = 0; side < 2; side++)
                {
                    int number = side + 1;
                    Caption(Board, $"txt_team{number}", viewer.teamNames[side]);
                    LegacyClubBadgeView.BindOriginal(Board.Find($"clubicon{number}"))
                        .ShowFigure(viewer.teamBadges[side], viewer.badgeColors);
                    var lineup = Board.Find($"players_team{number}");
                    var players = side == 0 ? viewer.input.First : viewer.input.Second;
                    var snapshot = side == 0 ? viewer.archive?.Replay.FirstTeam : viewer.archive?.Replay.SecondTeam;
                    for (int slot = 0; slot < TeamSize; slot++)
                    {
                        var head = lineup.GetChild(slot).Find("Head");
                        var face = LegacyRosterFaceView.Bind(head);
                        if (snapshot != null)
                            face.Show(snapshot.Portraits[slot].Figure, snapshot.Portraits[slot].CustomFigure);
                        else
                        {
                            var person = viewer.liveMembers[side][slot].Draft.PlayerIdentity;
                            face.Show(person.Figure, person.CustomFigure ?? "");
                        }
                        LegacyOpeningMatchLoading.FitMemberName(Caption(head, "name", players[slot].Nickname), false);
                    }
                }
                foreach (var graphic in Board.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                bar = Board.Find("progress").GetComponent<Slider>();
                bar.transition = Selectable.Transition.None;
                bar.interactable = false;
                bar.SetValueWithoutNotify(0);
                if (cancel == null)
                    return;

                var backdrop = parent.GetComponent<Image>();
                backdrop.sprite = source.Find("img_bg").GetComponent<Image>().sprite;
                backdrop.color = new Color(0, 0, 0, .82f);
                var button = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("UI/Club/fps_tactic_comparison")
                    .transform.Find("Btn_Finish").GetComponent<Button>(), parent, false);
                button.name = "Return";
                var area = (RectTransform)button.transform;
                area.anchorMin = area.anchorMax = Vector2.one * .5f;
                area.localScale = Board.localScale;
                area.anchoredPosition = Vector2.down * (252 * Board.localScale.y);
                Caption(area, "Text", Localize("取消载入并返回", "Cancel and return"));
                button.onClick.AddListener(cancel.Invoke);
            }

            internal void Show(int tick, int total, int round = 0)
            {
                bar.SetValueWithoutNotify((float)tick / total);
                int percent = (int)(100L * tick / total);
                status.text = round > 0 ? Localize($"正在回看第 {round} 回合 {percent}%", $"Loading round {round} · {percent}%")
                    : Localize($"正在核对录像 {percent}%", $"Checking replay {percent}%");
            }

            internal void Failed()
            {
                status.text = Localize("载入失败", "Loading failed");
                context.text = Localize("无法还原该回合，比赛进度未变。", "Could not replay this round. Match progress is unchanged.");
            }
        }

        private void PrepareClip(int round, int tick, int side, int slot, LegacyFpsMatchEvent landing, Action<RoundClip> open)
        {
            if (roundReview == null || instantReplay != null || prepareRound != null || round < 1 || round > roundEnds.Count)
                return;
            void Show(IReadOnlyList<LegacyFpsMatchFrame> frames) => open(new RoundClip
            {
                Input = input, Battlefield = Battlefield, Frames = frames,
                Start = (landing == null ? EventStartTick(tick) : tick) - 1, Side = side, Slot = slot, Landing = landing
            });

            // Only retain the current round. A live match is not a finished recording.
            if (round == roundEnds.Count)
            {
                Show(currentFrames);
                return;
            }

            var shade = Overlay("Prepare round", root.transform);
            shade.color = new Color32(10, 16, 29, 244);
            var controls = (historyPanel ?? root).GetComponent<CanvasGroup>();
            controls.interactable = false;
            shade.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            ReplayProgress progress = null;
            ReplayProgress Loading() => progress ??= new ReplayProgress(this, shade.rectTransform, Cancel);
            void Cancel()
            {
                prepareRound = null;
                controls.interactable = true;
                shade.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(shade.gameObject);
            }
            int start = round == 1 ? 0 : roundEnds[round - 2];
            int end = roundEnds[round - 1];
            var frames = new List<LegacyFpsMatchFrame>(end - start);
            LegacyFpsMatchSimulation replay = null;
            int command = 0;
            prepareRound = () =>
            {
                try
                {
                    replay ??= new LegacyFpsMatchSimulation(input) { RecordPresetReceipts = true };
                    // Never consume a pending order at the end boundary, even when recorded on that tick.
                    for (int step = 0; step < 128 && replay.ElapsedTicks < end; step++)
                    {
                        LegacyOpeningFpsReplayPlayback.ApplyCommands(replay, simulation.TacticCommands, ref command);
                        int before = replay.ElapsedTicks;
                        replay.AdvanceTick();
                        if (replay.ElapsedTicks > start)
                            frames.Add(replay.Capture());
                        if (replay.ElapsedTicks == before || replay.Rounds.Count >= round && replay.ElapsedTicks != end)
                            throw new InvalidDataException("FPS round ended early.");
                    }
                    if (replay.ElapsedTicks < end)
                    {
                        Loading().Show(replay.ElapsedTicks, end, round);
                        return;
                    }
                    var expected = history[round - 1];
                    var last = frames[frames.Count - 1];
                    if (frames[0].Round != round || frames[0].RoundTick != 1 || last.LastRound?.Round != round ||
                        last.FirstScore != expected.Result.FirstScore || last.SecondScore != expected.Result.SecondScore ||
                        last.FirstOnDefense != expected.Result.FirstOnDefense || last.LastRound.Reason != expected.Result.Reason ||
                        last.FirstTactic != expected.First || last.SecondTactic != expected.Second ||
                        replay.CurrentFirstTeamTacticId != expected.TacticId || !MatchesRoundEvents(round, frames))
                        throw new InvalidDataException("FPS round playback differs from the live result.");
                }
                catch (Exception error) when (error is InvalidDataException or InvalidOperationException or ArgumentException)
                {
                    prepareRound = null;
                    Loading().Failed();
                    return;
                }
                Cancel();
                Show(frames);
            };
            prepareRound();
        }

        private bool MatchesRoundEvents(int round, List<LegacyFpsMatchFrame> frames)
        {
            kills.TryGetValue(round, out var fights);
            var bombs = bombEvents.Where(e => e.Round == round).ToArray();
            var landings = utilityEvents.Where(e => e.Round == round).ToArray();
            int killIndex = 0, bombIndex = 0, throwIndex = 0;
            foreach (var frame in frames)
            foreach (var entry in frame.Events)
            {
                if (entry.Kind == LegacyFpsMatchEventKind.Kill)
                {
                    if (fights == null || killIndex >= fights.Count)
                        return false;
                    var (tick, kill) = fights[killIndex++];
                    if (tick != frame.RoundTick || entry.Side != kill.Side || entry.Slot != kill.Slot ||
                        entry.TargetSide != kill.TargetSide || entry.TargetSlot != kill.TargetSlot ||
                        entry.WeaponName != kill.WeaponName || entry.HeadshotKill != kill.HeadshotKill)
                        return false;
                }
                else if (entry.Kind == LegacyFpsMatchEventKind.UtilityLanded)
                {
                    if (throwIndex >= landings.Length)
                        return false;
                    var (_, tick, expected) = landings[throwIndex++];
                    if (tick != frame.RoundTick || !SameThrow(entry, expected))
                        return false;
                }
                else if (entry.IsBombEvent)
                {
                    if (bombIndex >= bombs.Length)
                        return false;
                    var (_, tick, bomb) = bombs[bombIndex++];
                    if (tick != frame.RoundTick || entry.Kind != bomb.Kind || entry.Side != bomb.Side ||
                        entry.Slot != bomb.Slot || entry.X != bomb.X || entry.Y != bomb.Y)
                        return false;
                }
            }
            return killIndex == (fights?.Count ?? 0) && bombIndex == bombs.Length && throwIndex == landings.Length &&
                frames.SelectMany(GunMovements).SequenceEqual(gunEvents.Where(item => item.Round == round));
        }

        private void SeekClip(int index, bool resume)
        {
            audio.Stop();
            mapEffects.Clear();
            elapsed = 0;
            messages.Clear();
            lastReportedRound = clip.Frames[0].Round - 1;
            clipIndex = index;
            for (int i = 0; i <= clipIndex; i++)
                Record(clip.Frames[i]);
            RefreshLogger();
            Render(clip.Frames[clipIndex]);
            SetPaused(!resume);
        }

        private void AdvanceClip(float delta)
        {
            if (!paused || clipIndex == clip.Frames.Count - 1)
                mapEffects.Advance(delta);
            if (paused)
                return;
            elapsed += delta * rate;
            int ticks = Math.Min(12, (int)(elapsed / TickInterval));
            if (ticks == 0)
            {
                AdvancePlayers(delta);
                return;
            }
            elapsed -= ticks * TickInterval;
            bool changed = false;
            for (int i = 0; i < ticks && clipIndex + 1 < clip.Frames.Count; i++)
                changed |= Record(clip.Frames[++clipIndex], presentEffects: true);
            if (changed)
                RefreshLogger();
            RenderFrame(clip.Frames[clipIndex], clipIndex > 0 ? clip.Frames[clipIndex - 1] : null);
            AdvancePlayers(delta);
            if (clipIndex == clip.Frames.Count - 1)
                SetPaused(true);
        }

#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
        internal LegacyFpsMatchFrame DisplayedRound => instantReplay?.DisplayedRound ?? displayedFrame;
        internal bool ReviewingRound => roundReview != null;
#endif

        private void RefreshSpeed()
        {
            string label = slowMotion ? $"X0.{rate}" : $"X{rate}";
            if (hoveringSpeed && !paused)
                label += slowMotion ? Localize("  L 恢复", "  L Restore") : Localize("  L 慢放", "  L Slow");
            speedLabel.text = label;
        }

        internal bool TryPlaybackShortcut(KeyCode key)
        {
            if (instantReplay != null)
                return instantReplay.TryPlaybackShortcut(key);
            if (key != KeyCode.L || paused || skipping || replayFailed || seekRound != 0 ||
                receiptOpen || historyPanel != null || prepareRound != null || tacticsPanel != null ||
                roundReview != null || pendingRoundReview != null || !speed.isActiveAndEnabled || !speed.IsInteractable())
                return false;
            var events = EventSystem.current;
            if (events == null)
                return false;
            var focus = events.currentSelectedGameObject;
            if (focus != null && (focus.GetComponentInParent<InputField>() != null ||
                focus.GetComponentInParent<TMP_InputField>() != null))
                return false;

            // A frontmost dialog can cover the controller without disabling the match HUD.
            var rect = (RectTransform)speed.transform;
            var pointer = new PointerEventData(events)
            {
                position = RectTransformUtility.WorldToScreenPoint(speed.GetComponentInParent<Canvas>().worldCamera,
                    rect.TransformPoint(rect.rect.center))
            };
            var hits = new List<RaycastResult>();
            events.RaycastAll(pointer, hits);
            if (hits.Count == 0 || ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) != speed.gameObject)
                return false;
            slowMotion = !slowMotion;
            RefreshSpeed();
            return true;
        }

        internal void Advance(float delta)
        {
            if (receiptOpen)
                return;
            if (instantReplay != null)
            {
                instantReplay.Advance(delta);
                return;
            }
            if (prepareRound != null)
            {
                prepareRound();
                return;
            }
            if (Input.GetKeyDown(KeyCode.L))
                TryPlaybackShortcut(KeyCode.L);
            // SimFPS's CSLogManager toggles a 1/10 clock independently of the speed selector.
            // Scale only the playing spectator, leaving dialogs, intermissions and settlement on real time.
            if (slowMotion && !skipping && roundReview == null && pendingRoundReview == null)
                delta *= .1f;
            if (clip != null)
            {
                AdvanceClip(delta);
                return;
            }
            if (historyPanel != null)
            {
                if (historyPlayback != null)
                    AdvanceHistory();
                return;
            }
            if (!paused && tacticsPanel == null && !replayFailed)
                mapEffects.Advance(delta);
            if (tacticsPanel != null || replayFailed)
                return;
            if (roundReview != null)
            {
                roundReview.Advance(delta);
                return;
            }
            if (IsReplay && seekRound != 0)
            {
                AdvanceReplaySeek();
                return;
            }
            if (pendingRoundReview != null)
            {
                // CSGameManager.GameSim waits one second at every live round end.
                // The speed selector changes tick spacing, not this pause or the review countdown.
                if (paused)
                    return;
                AdvancePlayers(delta);
                roundEndRemaining -= delta;
                if (roundEndRemaining > 0)
                    return;
                var pending = pendingRoundReview;
                pendingRoundReview = null;
                openRoundReview(pending);
                return;
            }
            if (mapEffects.HoldingRound)
                return;
            if (paused && !skipping)
                return;
            if (skipping)
            {
                finishElapsed += delta;
                finishTransition.ShowFpsProgress(finishElapsed, settled ?? simulation.Capture());
                if (finishElapsed < 1f || settled != null && finishElapsed < 1.5f)
                    return;
                if (settled != null)
                {
                    Finish(settled);
                    return;
                }
            }
            elapsed += delta * rate;
            int ticks = skipping ? 192 : Math.Min(12, (int)(elapsed / TickInterval));
            if (ticks == 0)
            {
                AdvancePlayers(delta);
                return;
            }
            elapsed = skipping ? 0 : elapsed - ticks * TickInterval;
            LegacyFpsMatchFrame frame = displayedFrame, previous = null;
            bool logChanged = false;
            for (int i = 0; i < ticks; i++)
            {
                if (!Step())
                    return;
                previous = frame;
                frame = CaptureFrame();
                logChanged |= Record(frame, presentEffects: !skipping);
                if (frame.WinnerSide.HasValue || mapEffects.HoldingRound || !IsReplay && !skipping && frame.LastRound?.Round == frame.Round)
                    break;
            }
            if (logChanged)
                RefreshLogger();
            RenderFrame(frame, skipping ? null : previous);
            if (!skipping)
                AdvancePlayers(delta);
            if (!IsReplay && !skipping && frame.LastRound?.Round == frame.Round)
            {
                elapsed = 0;
                // Let the winning shot or C4 animation finish on the battlefield. Play remains
                // available to freeze the result, inspect a player and resume the same review.
                pendingRoundReview = frame;
                roundEndRemaining = 1f;
                speed.interactable = finish.interactable = tacticButton.interactable = false;
                return;
            }
            if (!frame.WinnerSide.HasValue)
                return;
            if (IsReplay)
            {
                SetPaused(true);
                return;
            }
            if (skipping)
            {
                settled = frame;
                finishTransition.ShowFpsProgress(finishElapsed, frame);
                if (finishElapsed < 1.5f)
                    return;
            }
            Finish(frame);
        }

        private bool Step()
        {
            if (!IsReplay)
            {
                simulation.AdvanceTick();
                return true;
            }
            try
            {
                playback.AdvanceTick();
                return true;
            }
            catch (InvalidDataException exception)
            {
                FailReplay(exception);
                return false;
            }
        }

        private void FailReplay(InvalidDataException exception)
        {
            replayFailed = true;
            audio.Stop();
            mapEffects.Clear();
            SetPaused(true);
            previousRound.interactable = nextRound.interactable = play.interactable =
                speed.interactable = tacticButton.interactable = false;
            backToHistory.gameObject.SetActive(false);
            roundMessage.transform.parent.gameObject.SetActive(true);
            roundMessage.text = Localize("录像与当前模拟版本不一致", "Replay and simulation versions do not match.");
            Debug.LogWarning(exception.Message);
        }

        private void RememberRound(LegacyFpsMatchFrame frame) =>
            history.Add((frame.LastRound, frame.FirstTactic, frame.SecondTactic, simulation?.CurrentFirstTeamTacticId, frame));

        internal void OpenPlayerHistory(LegacyOpeningFpsScorecard.Player player, LegacyFpsHistoryPage page)
        {
            if (!IsReplay || !CanFocusPlayer() || seekRound != 0 ||
                (player.Side == 0 ? input.First : input.Second)[player.Slot].MemberId != player.MemberId)
                return;
            SetPaused(true);
            SelectPlayer(player.Side, player.Slot);
            requestedHistory = page;
            OpenHistory();
        }

        private void OpenHistory() => BeginHistory(restoreFeed: false);

        private void BeginHistory(bool restoreFeed)
        {
            if (historyPanel != null || seekRound != 0 || replayFailed)
                return;
            waitForPointerMotion = false;
            if (restoreFeed)
                requestedHistory = historyReturn.Origin;
            resumeAfterHistory = IsReplay && !paused;
            if (IsReplay)
                SetPaused(true);
            var shade = Overlay("FPS Round History", root.transform);
            shade.color = new Color32(10, 16, 29, 244);
            shade.raycastTarget = true;
            historyPanel = shade.gameObject;
            historyPanel.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            root.GetComponent<CanvasGroup>().interactable = false;
            var panel = Token("Rounds", shade.transform, new Vector2(1440, 900));
            panel.color = new Color32(20, 29, 45, 255);
            historyStats = Resources.Load<GameObject>("UI/Club/fps_result").transform.Find("Common/Statistics");
            var size = ((RectTransform)root.transform).rect.size;
            if (size.x > 0 && size.y > 0)
                panel.transform.localScale = Vector3.one * Mathf.Min(1f, size.x / 1480, size.y / 940);
            HistoryText(panel.transform, "Title", Localize("回合记录", "Round history"), -105, 404, 154, 52, 27);
            if (requestedHistory == LegacyFpsHistoryPage.Purchases)
                HistoryButton(panel.transform, "Return", Localize("返回战报", "Back to report"), 580, 402, close);
            else if (requestedHistory is LegacyFpsHistoryPage.Fights or LegacyFpsHistoryPage.Utility)
                HistoryButton(panel.transform, "Return", Localize("返回资料", "Back to profile"), 580, 402, close);
            else
                HistoryButton(panel.transform, "Return", IsReplay ? Localize("返回", "Back") :
                    Localize("返回回合结算", "Back to round review"), 580, 402, () => CloseHistory());
            if (IsReplay && (historyPlayback != null || history.Count == 0))
            {
                // Build a checked index without seeking the visible replay or touching its event log.
                historyPlayback ??= ObserverPlayback();
                AdvanceHistory();
                return;
            }
            // The shortcut is only offered after the full map index has been built.
            ShowIndexedHistory(restoreFeed);
        }

        private void ShowIndexedHistory(bool restoreFeed = false)
        {
            int round = restoreFeed ? historyReturn.Round : CaptureFrame().Round;
            ShowHistoryPage((round - 1) / HistoryPageSize);
            var page = historyPanel.transform.Find("Rounds/Page");
            if (restoreFeed)
            {
                var source = historyReturn;
                if (source.Page == LegacyFpsHistoryPage.Purchases)
                    ShowSpending(page, (round - 1) / EventsPerPage, source.Side, source.Slot, round);
                else if (source.Page == LegacyFpsHistoryPage.Fights)
                {
                    // The viewer can follow either name without losing the original player's list.
                    if (source.Side >= 0)
                        PinHistoryPlayer(source.Side, source.Slot);
                    lastWatchedKill = source.Fight;
                    ShowKills(page, source.Side < 0 ? history[round - 1].Result : null);
                }
                else if (source.Page == LegacyFpsHistoryPage.Rounds)
                    ShowRoundPicker(page, round);
                else
                {
                    PinHistoryPlayer(source.Side, source.Slot);
                    var log = eventReturn;
                    switch (source.Page)
                    {
                        case LegacyFpsHistoryPage.Utility:
                            ShowThrows(page, log.Personal, log.Index);
                            break;
                        case LegacyFpsHistoryPage.Loadouts:
                            ShowUtilityLoadouts(page, log.ViewedSide, log.ViewedSlot, log.Index, log.Personal, log.LogIndex);
                            break;
                        case LegacyFpsHistoryPage.Weapons:
                            ShowGunEvents(page, log.Personal, log.Index);
                            break;
                        case LegacyFpsHistoryPage.Bomb:
                            ShowBombEvents(page, log.Index);
                            break;
                    }
                }
            }
            else if (pinnedSide >= 0)
            {
                if (requestedHistory == LegacyFpsHistoryPage.Purchases)
                    ShowSpending(page, 0, pinnedSide, pinnedSlot);
                else if (requestedHistory == LegacyFpsHistoryPage.Fights)
                    ShowKills(page, null);
                else if (requestedHistory == LegacyFpsHistoryPage.Utility)
                    ShowThrows(page, personal: true);
            }
        }

        private void AdvanceHistory()
        {
            try
            {
                for (int step = 0; step < 192 && historyPlayback.ElapsedTicks < archive.Replay.FinishedTick; step++)
                {
                    historyPlayback.AdvanceTick();
                    // Visible seeks can revisit any tick. Index only the independent playback.
                    if (historyPlayback.HasHistoryEvent || historyPlayback.CompletedRounds > history.Count)
                    {
                        var frame = historyPlayback.Capture();
                        RememberEvents(frame);
                        if (historyPlayback.CompletedRounds > history.Count)
                            RememberRound(frame);
                    }
                }
                if (historyPlayback.ElapsedTicks < archive.Replay.FinishedTick)
                {
                    historyStatus ??= new ReplayProgress(this, (RectTransform)historyPanel.transform.Find("Rounds"));
                    historyStatus.Show(historyPlayback.ElapsedTicks, archive.Replay.FinishedTick);
                    return;
                }
                if (history.Count != archive.PlayerRounds + archive.OpponentRounds)
                    throw new InvalidDataException("The recorded round count differs from the final score.");
                historyPlayback = null;
                if (historyStatus != null)
                {
                    historyStatus.Board.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(historyStatus.Board.gameObject);
                    historyStatus = null;
                }
                ShowIndexedHistory();
            }
            catch (InvalidDataException exception)
            {
                historyPlayback = null;
                history.Clear();
                kills.Clear();
                bombEvents.Clear();
                utilityEvents.Clear();
                gunEvents.Clear();
                CloseHistory();
                FailReplay(exception);
            }
        }

        private void CloseHistory(int target = 0, int roundTick = 0)
        {
            requestedHistory = LegacyFpsHistoryPage.Rounds;
            leaveFeed = null;
            historyPanel.SetActive(false);
            historyPanel.name = "Closed history";
            UnityEngine.Object.Destroy(historyPanel);
            historyPanel = null;
            historyStats = null;
            historyStatus = null;
            root.GetComponent<CanvasGroup>().interactable = true;
            if (target > 0)
            {
                waitForPointerMotion = roundTick > 0 || pinnedSlot >= 0;
                SeekReplay(target, rewind: target <= CaptureFrame().Round, roundTick: roundTick);
            }
            else if (resumeAfterHistory)
                SetPaused(false);
        }

        private void ReuseTactic(int id, Text feedback, Action returnFromClip = null)
        {
            var pending = simulation.GetPendingNextRoundPlan(0);
            if (pending?.TacticId != id && !simulation.TrySetNextRoundPlan(0, id,
                pending?.BuyMode ?? LegacyFpsBuyMode.Auto, pending?.Equipment))
            {
                feedback.text = Localize("未能沿用战术，原安排不变", "Could not reuse tactic. Plan unchanged.");
                return;
            }
            returnFromClip?.Invoke();
            if (historyPanel != null)
                CloseHistory();
            roundReview.SetVisible(true);
        }

        private static IEnumerable<(int Round, int Tick, int Side, int From, int To, string Weapon, bool TeamBuy)>
            GunMovements(LegacyFpsMatchFrame frame)
        {
            foreach (var entry in frame.Events)
            {
                if (entry.Kind == LegacyFpsMatchEventKind.WeaponPickedUp)
                    yield return (frame.Round, frame.RoundTick, entry.Side, -1, entry.Slot, entry.WeaponName, false);
                else if (entry.Kind == LegacyFpsMatchEventKind.WeaponTransferred)
                    yield return (frame.Round, frame.RoundTick, entry.Side, entry.Slot, entry.TargetSlot, entry.WeaponName, false);
                else if (entry.Kind == LegacyFpsMatchEventKind.TacticApplied &&
                    frame.RoundReceipt(entry.Side) is { Mode: LegacyFpsBuyMode.Custom } receipt)
                {
                    foreach (var order in receipt.Orders)
                    {
                        if (order.to < 0 || order.from == order.to)
                            continue;
                        var item = LegacyFpsEquipmentDraft.Item(order.itemId);
                        if (item.Slot <= 1)
                            yield return (frame.Round, frame.RoundTick, entry.Side, order.from, order.to, item.name, order.purchase);
                    }
                }
            }
        }

        private void RememberEvents(LegacyFpsMatchFrame frame)
        {
            if (frame.Events.Count == 0)
                return;
            gunEvents.AddRange(GunMovements(frame));
            foreach (var entry in frame.Events)
            {
                if (entry.IsBombEvent)
                    bombEvents.Add((frame.Round, frame.RoundTick, entry));
                else if (entry.Kind == LegacyFpsMatchEventKind.UtilityLanded)
                    utilityEvents.Add((frame.Round, frame.RoundTick, entry));
                if (entry.Kind != LegacyFpsMatchEventKind.Kill)
                    continue;
                if (!kills.TryGetValue(frame.Round, out var list))
                    kills.Add(frame.Round, list = new List<(int, LegacyFpsMatchEvent)>());
                list.Add((frame.RoundTick, entry));
            }
        }

        // Use the match clock (230 ticks per 115 seconds), independent of viewing speed.
        private static string EventClock(int tick) => $"{tick / 120:00}:{tick / 2 % 60:00}";
        private static string ThrowClock(int tick) => EventClock(tick) + (tick % 2 == 1 ? ".5" : ".0");

        private string BombSite(LegacyFpsMatchEvent entry)
        {
            var tile = new Vector2Int(entry.X, entry.Y);
            if (Battlefield.GetBombSites(true).Contains(tile))
                return Localize("A 点", "Site A");
            return Battlefield.GetBombSites(false).Contains(tile) ? Localize("B 点", "Site B") : "—";
        }

        private static string BombEventName(LegacyFpsMatchEventKind kind) => kind switch
        {
            LegacyFpsMatchEventKind.BombPlantStarted => Localize("开始安包", "Plant started"),
            LegacyFpsMatchEventKind.BombPlanted => Localize("安包成功", "Bomb planted"),
            LegacyFpsMatchEventKind.BombDefuseStarted => Localize("开始拆包", "Defuse started"),
            LegacyFpsMatchEventKind.BombDefused => Localize("拆包成功", "Bomb defused"),
            LegacyFpsMatchEventKind.BombExploded => Localize("炸弹已爆炸", "Bomb exploded"),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        private const int EventsPerPage = 10;

        private Transform OpenEventFeed(Transform page, string name, string title, int count, int index, Action<int> change)
        {
            page.gameObject.SetActive(false);
            var detail = Overlay(name, page.parent);
            detail.color = Color.clear;
            detail.raycastTarget = false;
            var table = detail.transform;
            if (name != "Round picker")
                AddHistoryHeader(table, 285);
            void LeaveFeed()
            {
                leaveFeed = null;
                detail.name = "Closed feed";
                detail.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(detail.gameObject);
                page.gameObject.SetActive(true);
            }
            leaveFeed = LeaveFeed;
            HistoryButton(table, "Rounds", Localize("回合列表", "Round list"), -580, 402, LeaveFeed);
            HistoryText(table, "Round", title, 0, 342, 900, 44, 28);
            if (count > EventsPerPage)
            {
                void ChangePage(int next)
                {
                    LeaveFeed();
                    change(next);
                }
                int pages = (count + EventsPerPage - 1) / EventsPerPage;
                HistoryButton(table, "Previous", Localize("上一页", "Previous"), -580, -395,
                    () => ChangePage(index - 1)).interactable = index > 0;
                HistoryButton(table, "Next", Localize("下一页", "Next"), 580, -395,
                    () => ChangePage(index + 1)).interactable = index + 1 < pages;
                HistoryText(table, "Pages", $"{index + 1} / {pages}", 310, 402, 240);
            }
            return table;
        }

        private static int EventStartTick(int tick) => Math.Max(1, tick - 8);

        private void WatchEvent(int round, int tick, int side, int slot, LegacyFpsMatchEvent landing = null)
        {
            if (!IsReplay)
            {
                watchRound(round, tick, side, slot, landing);
                return;
            }
            mapAnchor = -1;
            pinnedSide = side;
            pinnedSlot = slot;
            FocusPlayer(side, slot);
            CloseHistory(round, landing == null ? EventStartTick(tick) : tick);
            seekLanding = landing;
        }

        private void RememberEventLog(LegacyFpsHistoryPage page, int round, int index, bool personal = false,
            int viewedSide = -1, int viewedSlot = -1, int logIndex = -1)
        {
            // Live clips keep the existing panel underneath and have their own close action.
            if (!IsReplay)
                return;
            eventReturn = (index, personal, viewedSide, viewedSlot, logIndex);
            RememberFeed(page, round, pinnedSide, pinnedSlot);
        }

        // Store data only. The history canvas is destroyed when the replay seeks.
        private void RememberFeed(LegacyFpsHistoryPage page, int round, int side = -1, int slot = -1,
            LegacyFpsMatchEvent fight = null)
        {
            historyReturn = (requestedHistory, page, round, side, slot, fight);
            var (name, text) = page switch
            {
                LegacyFpsHistoryPage.Purchases => ("Back to spending", Localize("返回花费", "Back to spending")),
                LegacyFpsHistoryPage.Fights => ("Back to fights", Localize("返回交火", "Back to fights")),
                LegacyFpsHistoryPage.Utility => ("Back to utility log", Localize("返回投掷记录", "Back to utility log")),
                LegacyFpsHistoryPage.Loadouts => ("Back to loadouts", Localize("返回携带与投掷", "Back to loadouts")),
                LegacyFpsHistoryPage.Weapons => ("Back to weapons", Localize("返回枪械记录", "Back to weapons")),
                LegacyFpsHistoryPage.Bomb => ("Back to C4", Localize("返回 C4 记录", "Back to C4 events")),
                _ => ("Back to rounds", Localize("返回选局", "Back to rounds"))
            };
            backToHistory.name = name;
            LegacyOpeningFpsPresentation.FitCaption(LegacyOpeningFpsPresentation.Label(backToHistory.transform, "Text"),
                Localize($"{text} · 第 {round} 回合", $"{text} · R{round}"), 21);
            backToHistory.gameObject.SetActive(true);
        }

        private void OpenSpending(Transform page, int anchor)
        {
            int index = (anchor - 1) / EventsPerPage;
            if (pinnedSide >= 0)
                ShowSpending(page, index, pinnedSide, pinnedSlot);
            else
                ShowHistoryRoster(page, LegacyFpsHistoryPage.Purchases, anchor, -1, -1,
                    (side, slot) => ShowSpending(page, index, side, slot));
        }

        private void ShowSpending(Transform page, int index, int side, int slot, int watched = 0)
        {
            int player = side * TeamSize + slot;
            var final = history[history.Count - 1].End.Players[player];
            var title = Localize($"{final.Nickname} · 本图累计花费 ${final.TotalSpend}",
                $"{final.Nickname} · Spent on this map ${final.TotalSpend}");
            var table = OpenEventFeed(page, "Spending", title, history.Count, index,
                next => ShowSpending(page, next, side, slot, watched));
            HistoryButton(table, "Choose player", Localize("切换选手", "Switch player"), -320, 402,
                () => ShowHistoryRoster(table, LegacyFpsHistoryPage.Purchases,
                    Math.Min((index + 1) * EventsPerPage, history.Count), side, slot, (team, number) =>
                    {
                        leaveFeed();
                        ShowSpending(page, index, team, number, watched);
                    }));
            HistoryText(table, "Team slot", $"#{slot + 1} · {teamNames[side]}", 80, 402, 198, 50, 21)
                .color = new Color32(255, 210, 104, 255);
            HistoryText(table, "Round side", Localize("回合 / 阵营", "Round / Side"), -607, 285, 158);
            HistoryText(table, "Spend", Localize("本回合花费", "Round spend"), -445, 285, 153);
            HistoryText(table, "Total", Localize("累计花费", "Total spent"), -279, 285, 166);
            HistoryText(table, "After buy", Localize("采购后余额", "After buying"), -106, 285, 168);
            HistoryText(table, "Balance", Localize("局末余额", "End cash"), 74, 285, 170);
            bool hasReceipts = history.Any(item => item.End.RoundReceipt(side) != null);
            HistoryText(table, "Orders", hasReceipts ? Localize("采购方案 / 明细", "Buy plan / orders") :
                Localize("无采购明细", "No receipts"), 297, 285, 246);
            string hint = hasReceipts
                ? Localize("花费按付款人统计。点击采购方案查开局装备与代购。横线表示无明细。",
                    "Spending counts the buyer's payments. Select a buy plan to see gear and gifts. A dash means no receipt.")
                : Localize("这支队伍没有逐项采购记录。可回看开局查看装备，横线表示无数据。",
                    "No itemized purchases for this team. Watch a round start to see equipment. A dash means unavailable.");
            HistoryText(table, "Hint", hint, 0, -395, 890, 58, 22);

            // The ledger selection is local. A live clip may follow the recipient of a
            // gift without moving the match pin or changing any pending orders.
            var highlights = new List<(Image Row, int Round, Color32 Normal)>();
            void Highlight(int round)
            {
                watched = round;
                foreach (var row in highlights)
                    row.Row.color = row.Round == round ? new Color32(43, 94, 130, 255) : row.Normal;
            }

            void Watch(int round, int follow)
            {
                int team = follow < 0 ? -1 : side;
                if (!IsReplay)
                {
                    Highlight(round);
                    watchRound(round, 0, team, follow);
                    return;
                }
                RememberFeed(LegacyFpsHistoryPage.Purchases, round, side, slot);
                PinHistoryPlayer(team, follow);
                CloseHistory(round);
            }

            for (int i = index * EventsPerPage; i < Math.Min(history.Count, (index + 1) * EventsPerPage); i++)
            {
                // End cash includes kills and settlement. Only the actual receipt knows post-buy cash.
                var frame = history[i].End;
                var stats = frame.Players[player];
                var receipt = frame.RoundReceipt(side);
                var line = HistoryRow(table, $"Round {frame.Round}", 53);
                line.rectTransform.anchoredPosition = new Vector2(0, 228 - 59 * (i % EventsPerPage));
                highlights.Add((line, frame.Round, HistoryTint(i)));
                string faction = (side == 0) == frame.FirstOnDefense ? "CT" : "T";
                HistoryText(line.transform, "Side", $"{frame.Round} · {faction}", -607, 0, 158);
                HistoryText(line.transform, "Spend", $"${stats.RoundSpend}", -445, 0, 153);
                HistoryText(line.transform, "Total", $"${stats.TotalSpend}", -279, 0, 166);
                HistoryText(line.transform, "After buy", receipt == null ? "—" : $"${receipt.Wallet(slot).Money}", -106, 0, 168);
                HistoryText(line.transform, "Balance", $"${stats.Money}", 74, 0, 170);
                if (receipt != null)
                    HistoryButton(line.transform, "Receipt", LegacyOpeningFpsRoundTacticsView.PurchaseLabel(receipt.Mode),
                        297, 0, () => LegacyOpeningFpsBuyWeaponView.ShowReceipt(historyPanel.transform, receipt,
                            ReceiptNames(side), slot, null, null, follow => Watch(frame.Round, follow)), 236, 46);
                else
                    HistoryText(line.transform, "Preset", "—", 297, 0, 236);
                HistoryButton(line.transform, "Watch", Localize("回看开局", "Watch start"), 566, 0,
                    () => Watch(frame.Round, slot), 220, 46);
            }
            Highlight(watched);
        }

        private static bool SameThrow(LegacyFpsMatchEvent entry, LegacyFpsMatchEvent expected) =>
            entry.Kind == LegacyFpsMatchEventKind.UtilityLanded && entry.Utility == expected.Utility &&
            entry.Side == expected.Side && entry.Slot == expected.Slot && entry.X == expected.X && entry.Y == expected.Y &&
            entry.TargetX == expected.TargetX && entry.TargetY == expected.TargetY;

        private static LegacyFpsEquipmentItem UtilityItem(LegacyFpsMatchEvent entry) =>
            LegacyFpsEquipmentDraft.UtilityItem(entry.Utility);

        // A paused annotation, not a simulated flight path or an extra particle/sound event.
        private void ShowLanding(LegacyFpsMatchEvent entry)
        {
            if (!displayedFrame.Events.Any(actual => SameThrow(actual, entry)))
                return;
            mapEffects.ShowUtility(entry, preview: true);
            if (landingMarker == null)
            {
                landingMarker = Token("Utility landing", map, new Vector2(40, 40));
                landingMarker.sprite = FpsSprite("fps_player_ct_effect");
                landingMarker.color = new Color32(255, 210, 75, 255);
                var link = Token("From", landingMarker.transform, Vector2.one);
                link.color = new Color32(255, 210, 75, 190);
                Token("Item", landingMarker.transform, new Vector2(26, 26));
                var caption = HistoryText(landingMarker.transform, "Landing time", "", 0, 0, 230, 28, 20);
                var outline = caption.gameObject.AddComponent<Outline>();
                outline.effectColor = Color.black;
                outline.effectDistance = new Vector2(1, -1);
            }
            landingMarker.gameObject.SetActive(true);
            Position(landingMarker, entry.TargetX, entry.TargetY);
            var item = UtilityItem(entry);
            landingMarker.transform.Find("Item").GetComponent<Image>().sprite = FpsSprite(item.name);
            var label = LegacyOpeningFpsPresentation.Label(landingMarker.transform, "Landing time");
            label.text = $"{LegacyOpeningFpsBuyWeaponView.ItemLabel(item)} · {ThrowClock(displayedFrame.RoundTick)}";
            var position = landingMarker.rectTransform.anchoredPosition;
            var limit = (map.rect.size - label.rectTransform.sizeDelta) * .5f;
            float offset = position.y >= focusName.rectTransform.anchoredPosition.y ? 34 : -34;
            if (Mathf.Abs(position.y + offset) > limit.y)
                offset = -offset;
            label.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(position.x, -limit.x, limit.x) - position.x, offset);
            var line = (RectTransform)landingMarker.transform.Find("From");
            var delta = Vector2.Scale(new Vector2((entry.X - entry.TargetX) / (float)Battlefield.Width,
                (entry.Y - entry.TargetY) / (float)Battlefield.Height), map.rect.size);
            line.anchoredPosition = delta * .5f;
            line.sizeDelta = new Vector2(Mathf.Max(0, delta.magnitude - 36), 2);
            line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }

        private static int EquipmentPage(List<int> entries, int watched, Func<int, int> round, int current)
        {
            int focus = entries.IndexOf(watched);
            if (focus < 0 || round(watched) != current)
                focus = entries.FindIndex(i => round(i) >= current);
            return Math.Max(0, focus < 0 ? entries.Count - 1 : focus) / EventsPerPage;
        }

        private Transform OpenEquipmentFeed(Transform page, string name, string title, int count, int index,
            bool personal, Action<Transform, bool, int> show)
        {
            if (personal)
                title += " · " + (pinnedSide == 0 ? input.First : input.Second)[pinnedSlot].Nickname;
            var table = OpenEventFeed(page, name, title, count, index, next => show(page, personal, next));
            if (pinnedSide >= 0)
                HistoryButton(table, "Filter", personal ? Localize("全部选手", "All players") :
                    Localize("仅固定选手", "Pinned player only"), -317, 402, () =>
                {
                    leaveFeed();
                    show(page, !personal, -1);
                }, 256);
            HistoryText(table, "Time", Localize("回合 / 已用时间", "Round / Elapsed"), -600, 285, 184);
            return table;
        }

        private void ShowThrows(Transform page, bool personal = false, int index = -1)
        {
            var entries = Enumerable.Range(0, utilityEvents.Count).Where(i => !personal ||
                utilityEvents[i].Event.Side == pinnedSide && utilityEvents[i].Event.Slot == pinnedSlot).ToList();
            int current = CaptureFrame().Round;
            if (index < 0)
                index = EquipmentPage(entries, watchedThrow, i => utilityEvents[i].Round, current);
            var table = OpenEquipmentFeed(page, "Utility Feed", Localize("投掷记录", "Utility log"),
                entries.Count, index, personal, ShowThrows);
            if (history.Count > 0 && input.Rules >= LegacyFpsRulesVersion.V3)
                UtilityButton(table, "Loadouts", Localize("携带与投掷", "Carried vs. thrown"), -580, 342, () =>
                {
                    leaveFeed();
                    ShowUtilityLoadouts(page, Math.Max(0, pinnedSide), Math.Max(0, pinnedSlot),
                        (current - 1) / EventsPerPage, personal, index);
                });
            HistoryText(table, "Thrower", Localize("阵营 / 投掷者", "Side / Thrower"), -360, 285, 282);
            HistoryText(table, "Item", Localize("投掷物", "Utility"), -98, 285, 224);
            HistoryText(table, "Location", Localize("投掷点 → 落点", "From → To"), 166, 285, 286);
            bool canOrder = !IsReplay && simulation.CanEditNextRoundEquipment;
            if (canOrder)
                HistoryText(table, "Next round", Localize($"第 {simulation.NextRound} 回合", $"Round {simulation.NextRound}"),
                    586, 285, 208);
            if (entries.Count == 0)
                HistoryText(table, "Empty", Localize("暂无投掷记录", "No throws recorded."), 0, 0, 980, 54);

            var rowsOnPage = new List<(Image Row, int Index, Color Normal)>();
            void Highlight()
            {
                foreach (var row in rowsOnPage)
                    row.Row.color = row.Index == watchedThrow ? new Color32(43, 94, 130, 255) : row.Normal;
            }
            for (int i = 0; i < EventsPerPage && index * EventsPerPage + i < entries.Count; i++)
            {
                int eventIndex = entries[index * EventsPerPage + i];
                var (number, tick, entry) = utilityEvents[eventIndex];
                var line = HistoryRow(table, $"Event {i + 1}", 56);
                line.rectTransform.anchoredPosition = new Vector2(0, 230 - i * 62);
                rowsOnPage.Add((line, eventIndex, HistoryTint(i)));
                var row = line.transform;
                var item = UtilityItem(entry);
                string name = (entry.Side == 0 ? input.First : input.Second)[entry.Slot].Nickname;
                bool ct = (entry.Side == 0) == history[number - 1].Result.FirstOnDefense;
                void Watch(bool exact)
                {
                    RememberEventLog(LegacyFpsHistoryPage.Utility, number, index, personal);
                    watchedThrow = eventIndex;
                    Highlight();
                    lastWatchedKill = null;
                    WatchEvent(number, tick, entry.Side, entry.Slot, exact ? entry : null);
                }
                HistoryText(row, "Time", $"{number} / {ThrowClock(tick)}", -600, 0, 184);
                HistoryButton(row, "Watch", $"{(ct ? "CT" : "T")} #{entry.Slot + 1} · {name}", -360, 0, () => Watch(false), 282, 46)
                    .targetGraphic.color = ct ? Defense : Attack;
                var icon = Token("Icon", row, new Vector2(42, 42));
                icon.rectTransform.anchoredPosition = new Vector2(-178, 0);
                icon.sprite = FpsSprite(item.name);
                HistoryText(row, "Item", LegacyOpeningFpsBuyWeaponView.ItemLabel(item), -70, 0, 166, 44);
                HistoryText(row, "Location", $"({entry.X}, {entry.Y}) → ({entry.TargetX}, {entry.TargetY})", 166, 0, 286);
                HistoryButton(row, "Locate", Localize("看落点", "Locate"), 395, 0, () => Watch(true), 150, 46);
                if (canOrder && entry.Side == 0)
                    HistoryButton(row, "Restock", Localize("下局补购", "Restock"), 586, 0,
                        () => editHistoryEquipment?.Invoke(entry.Slot, item.id), 208, 46);
            }
            Highlight();
            string hint = Localize("点姓名从最多 4 秒前回看，点“看落点”暂停在落地时刻。",
                "Click a name to start up to 4 seconds earlier. Locate pauses at the landing.");
            if (canOrder)
                hint += Localize("\n下局可给投掷者分配库存或补购一枚，确认清单后改用自定义采购。",
                    "\nUse a spare or buy one for the thrower. Confirming switches to custom buying.");
            HistoryText(table, "Hint", hint, 0, -395, 900, 58, 22);
        }

        private static void UtilityButton(Transform parent, string key, string caption, float x, float y, Action click)
        {
            var template = Resources.Load<GameObject>("UI/Club/fps_round_tactics").transform.Find("Btn_Back");
            var rect = (RectTransform)UnityEngine.Object.Instantiate(template, parent, false);
            rect.name = key;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(224, 46);
            rect.anchoredPosition = new Vector2(x, y);
            var button = rect.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(click.Invoke);
            var label = LegacyOpeningFpsPresentation.Label(rect, "Text");
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(8, 1);
            label.rectTransform.offsetMax = new Vector2(-8, -1);
            LegacyOpeningFpsPresentation.FitCaption(label, caption, 22);
            rect.gameObject.SetActive(true);
        }

        private void ShowUtilityLoadouts(Transform page, int side, int slot, int index, bool personal, int logIndex)
        {
            void Watch(int round, int tick, LegacyFpsMatchEvent landing = null)
            {
                RememberEventLog(LegacyFpsHistoryPage.Loadouts, round, index, personal, side, slot, logIndex);
                WatchEvent(round, tick, side, slot, landing);
            }
            // Browsing is local to this table. Keep the original pin and log page until a replay is requested.
            void Browse(int team, int player, int next) => ShowUtilityLoadouts(page, team, player, next, personal, logIndex);
            void Select(int team, int player)
            {
                leaveFeed();
                Browse(team, player, index);
            }
            string name = (side == 0 ? input.First : input.Second)[slot].Nickname;
            string metric = Localize("开局携带 / 实际投出", "Carried at start / Thrown");
            var table = OpenEventFeed(page, "Utility Loadouts", $"{metric} · {teamNames[side]} · #{slot + 1} {name}",
                history.Count, index, next => Browse(side, slot, next));
            HistoryButton(table, "Log", Localize("返回投掷记录", "Back to utility log"), -317, 402, () =>
            {
                leaveFeed();
                ShowThrows(page, personal, logIndex);
            }, 256);
            HistoryButton(table, "Switch team", Localize("切换战队", "Switch team"), 80, 402,
                () => Select(1 - side, slot), 190);
            UtilityButton(table, "Previous player", Localize("上一位", "Previous player"), -580, 342,
                () => Select(side, (slot + TeamSize - 1) % TeamSize));
            UtilityButton(table, "Next player", Localize("下一位", "Next player"), 580, 342,
                () => Select(side, (slot + 1) % TeamSize));
            HistoryText(table, "Side", Localize("回合 / 阵营", "Round / Side"), -594, 285, 200);
            bool canRepeat = side == 0 && !IsReplay && simulation.CanEditNextRoundEquipment;
            if (canRepeat)
                HistoryText(table, "Next round", Localize($"第 {simulation.NextRound} 回合", $"Round {simulation.NextRound}"),
                    578, 285, 224);
            void Header(LegacyFpsUtility type, float x)
            {
                var item = LegacyFpsEquipmentDraft.UtilityItem(type);
                var icon = Token(type + " icon", table, new Vector2(38, 38));
                icon.rectTransform.anchoredPosition = new Vector2(x - 105, 285);
                icon.sprite = FpsSprite(item.name);
                HistoryText(table, type.ToString(), LegacyOpeningFpsBuyWeaponView.ItemLabel(item), x + 15, 285, 195);
            }
            Header(LegacyFpsUtility.Flashbang, -330);
            Header(LegacyFpsUtility.Grenade, -18);
            Header(LegacyFpsUtility.Smoke, 294);
            var throws = utilityEvents.Where(e => e.Event.Side == side && e.Event.Slot == slot)
                .ToLookup(e => (e.Round, e.Event.Utility));
            for (int i = index * EventsPerPage; i < Math.Min(history.Count, (index + 1) * EventsPerPage); i++)
            {
                var round = history[i].Result;
                int number = round.Round;
                var start = round.StartingUtility(side, slot);
                var line = HistoryRow(table, $"Round {number}", 56);
                line.rectTransform.anchoredPosition = new Vector2(0, 230 - (i % EventsPerPage) * 62);
                line.color = HistoryTint(i);
                bool ct = (side == 0) == round.FirstOnDefense;
                HistoryButton(line.transform, "Watch", $"{number} / {(ct ? "CT" : "T")}", -594, 0,
                    () => Watch(number, 1), 192, 46).targetGraphic.color = ct ? Defense : Attack;
                void Cell(LegacyFpsUtility type, int carried, float x)
                {
                    var used = throws[(number, type)];
                    int count = used.Count();
                    string value = $"{carried} / {count}";
                    if (count == 0)
                        HistoryText(line.transform, type.ToString(), value, x, 0, 200);
                    else
                    {
                        var first = used.First();
                        HistoryButton(line.transform, type.ToString(), value, x, 0,
                            () => Watch(number, first.Tick, first.Event), 200, 46);
                    }
                }
                Cell(LegacyFpsUtility.Flashbang, start.Flashbangs, -330);
                Cell(LegacyFpsUtility.Grenade, start.Grenades, -18);
                Cell(LegacyFpsUtility.Smoke, start.Smokes, 294);
                if (canRepeat && start.Total > 0)
                    UtilityButton(line.transform, "Repeat", Localize("按开局补齐", "Match starting utility"), 578, 0,
                        () => repeatUtility?.Invoke(round, slot));
            }
            string hint = Localize("数量含队友代购和保留装备。点回合看开局，点高亮数字看首次落点。",
                "Counts include gifts and retained gear. Select a round for its start or a highlighted count for the first landing.");
            if (canRepeat)
                hint += Localize("\n按开局补齐只预览缺少的投掷物，采用清单后改用自定义采购。",
                    "\nPreview missing utility first. Accepting the orders switches to custom buying.");
            HistoryText(table, "Hint", hint, 0, -395, 900, 58, 22);
        }

        private void ShowGunEvents(Transform page, bool personal = false, int index = -1)
        {
            var entries = Enumerable.Range(0, gunEvents.Count).Where(i => !personal ||
                gunEvents[i].Side == pinnedSide && (gunEvents[i].From == pinnedSlot || gunEvents[i].To == pinnedSlot)).ToList();
            int current = CaptureFrame().Round;
            if (index < 0)
                index = EquipmentPage(entries, watchedGunIndex, i => gunEvents[i].Round, current);
            var table = OpenEquipmentFeed(page, "Gun Feed", Localize("捡枪与交枪", "Weapon pickups and handoffs"),
                entries.Count, index, personal, ShowGunEvents);
            HistoryText(table, "Action", Localize("阵营 / 事件", "Side / Event"), -426, 285, 158);
            HistoryText(table, "Weapon", Localize("枪械", "Weapon"), -238, 285, 212);
            HistoryText(table, "From", Localize("交枪人 / 付款人", "Giver / Buyer"), 12, 285, 250);
            HistoryText(table, "To", Localize("获得者", "Recipient"), 284, 285, 250);
            if (entries.Count == 0)
                HistoryText(table, "Empty", Localize("暂无捡枪或交枪记录", "No pickups or handoffs recorded."),
                    0, 0, 980, 54);

            // Look up carried stock by its actual round-end owner. Never rebuild inventory from the log.
            bool canEdit = !IsReplay && simulation.CanEditNextRoundEquipment;
            var draft = canEdit && !simulation.NextRoundResetsEconomy ? simulation.CreateNextRoundEquipmentDraft(0) : null;
            var highlights = new List<(Image Row, int Index, Color Normal)>();
            void RefreshSelection()
            {
                foreach (var item in highlights)
                    item.Row.color = item.Index == watchedGunIndex ? new Color32(43, 94, 130, 255) : item.Normal;
            }
            if (canEdit)
                HistoryText(table, "Next round", Localize($"第 {simulation.NextRound} 回合", $"Round {simulation.NextRound}"), 558, 285, 250);
            for (int i = 0; i < EventsPerPage && index * EventsPerPage + i < entries.Count; i++)
            {
                int eventIndex = entries[index * EventsPerPage + i];
                var (number, tick, side, from, to, weapon, bought) = gunEvents[eventIndex];
                var line = HistoryRow(table, $"Event {i + 1}", 56);
                line.rectTransform.anchoredPosition = new Vector2(0, 230 - i * 62);
                var row = line.transform;
                highlights.Add((line, eventIndex, HistoryTint(i)));
                HistoryText(row, "Time", $"{number} / {EventClock(tick)}", -600, 0, 184);
                bool ct = (side == 0) == history[number - 1].Result.FirstOnDefense;
                string action = from < 0 ? Localize("捡枪", "Pickup") :
                    bought ? Localize("代购", "Team buy") : Localize("交枪", "Handoff");
                HistoryText(row, "Action", (ct ? "CT · " : "T · ") + action, -426, 0, 158, 44)
                    .color = ct ? new Color32(90, 197, 255, 255) : new Color32(255, 137, 114, 255);
                var icon = Token("Weapon icon", row, new Vector2(94, 40));
                icon.rectTransform.anchoredPosition = new Vector2(-292, 0);
                icon.sprite = FpsSprite(weapon);
                HistoryText(row, "Weapon", weapon, -186, 0, 114, 46, 20);
                void Watch(string key, int slot, float x)
                {
                    var player = (side == 0 ? input.First : input.Second)[slot];
                    HistoryButton(row, key, $"{slot + 1} · {player.Nickname}", x, 0, () =>
                    {
                        RememberEventLog(LegacyFpsHistoryPage.Weapons, number, index, personal);
                    watchedGunIndex = eventIndex;
                        RefreshSelection();
                        lastWatchedKill = null;
                        WatchEvent(number, tick, side, slot);
                    }, 252, 46);
                }
                if (from >= 0)
                    Watch("From", from, 12);
                else
                    HistoryText(row, "From", "—", 12, 0, 252);
                Watch("To", to, 284);
                if (!canEdit || side != 0 || number != current)
                    continue;
                int id = LegacyFpsEquipmentDraft.Id(weapon);
                if (draft != null && draft.Orders.Any(order => !order.purchase && order.from == to && order.itemId == id))
                    HistoryButton(row, "Assign", Localize("分配保留枪械", "Assign carried gun"), 558, 0,
                        () => editHistoryEquipment?.Invoke(to, id), 242, 46);
                else
                    HistoryText(row, "Unavailable", draft == null ? Localize("经济重置", "Economy reset") :
                        Localize("未保留", "Not carried over"), 558, 0, 242);
            }
            RefreshSelection();
            string hint = Localize("点姓名回看，最多提前 4 秒暂停。", "Click a name to watch from up to 4 seconds earlier.");
            if (canEdit)
                hint += Localize("\n仅可分配本回合我方保留的枪械，采用清单后改为自定义采购。",
                    "\nAssign only guns our team kept this round. Accepting the orders switches to custom buying.");
            HistoryText(table, "Hint", hint, 0, -395, 900, 58, 22);
        }

        private void ShowBombEvents(Transform page, int index)
        {
            var table = OpenEventFeed(page, "C4 Feed", Localize("C4 记录", "C4 events"), bombEvents.Count, index,
                next => ShowBombEvents(page, next));
            HistoryText(table, "Time", Localize("回合 / 已用时间", "Round / Elapsed"), -573, 285, 220);
            HistoryText(table, "Site", Localize("包点", "Site"), -355, 285, 164);
            HistoryText(table, "Action", Localize("事件", "Event"), -126, 285, 266);
            HistoryText(table, "Player", Localize("选手", "Player"), 228, 285, 406);
            for (int i = 0; i < EventsPerPage && index * EventsPerPage + i < bombEvents.Count; i++)
            {
                int eventIndex = index * EventsPerPage + i;
                var (number, tick, entry) = bombEvents[eventIndex];
                var line = HistoryRow(table, $"Event {i + 1}", 56);
                line.rectTransform.anchoredPosition = new Vector2(0, 230 - i * 62);
                line.color = eventIndex == watchedBombIndex ? new Color32(43, 94, 130, 255) :
                    HistoryTint(i);
                HistoryText(line.transform, "Time", $"{number} / {EventClock(tick)}", -573, 0, 220);
                var icon = Token("Bomb", line.transform, new Vector2(40, 40));
                icon.rectTransform.anchoredPosition = new Vector2(-409, 0);
                icon.sprite = bombOnScoreboard.sprite;
                HistoryText(line.transform, "Site", BombSite(entry), -330, 0, 110);
                HistoryText(line.transform, "Action", BombEventName(entry.Kind), -126, 0, 266);
                // The simulation carries a slot on explosions, but the blast has no acting player.
                bool explosion = entry.Kind == LegacyFpsMatchEventKind.BombExploded;
                if (explosion)
                    HistoryText(line.transform, "Player", "—", 228, 0, 406);
                else
                {
                    bool ct = (entry.Side == 0) == history[number - 1].Result.FirstOnDefense;
                    var actor = (entry.Side == 0 ? input.First : input.Second)[entry.Slot];
                    var label = HistoryText(line.transform, "Player", (ct ? "CT · " : "T · ") + actor.Nickname, 228, 0, 406, 48);
                    label.color = ct ? new Color32(90, 197, 255, 255) : new Color32(255, 137, 114, 255);
                }
                HistoryButton(line.transform, "Watch", Localize("回看", "Watch"), 575, 0, () =>
                {
                    RememberEventLog(LegacyFpsHistoryPage.Bomb, number, index);
                    watchedBombIndex = eventIndex;
                    lastWatchedKill = null;
                    WatchEvent(number, tick, explosion ? -1 : entry.Side, explosion ? -1 : entry.Slot);
                }, 200, 44);
            }
            HistoryText(table, "Hint", Localize("回看安拆包时固定选手，回看爆炸时取消固定。最多提前 4 秒暂停，按播放继续。",
                "Watch pins the player or clears the pin for explosions. Replay pauses up to 4 game seconds early. Press Play to resume."),
                0, -395, 900, 58, 22);
        }

        private void RefreshClipPin()
        {
            if (clip == null)
                return;
            for (int side = 0; side < clipFights.Length; side++)
            {
                var button = clipFights[side];
                button.gameObject.SetActive(pinnedSide == side);
                if (pinnedSide != side)
                    continue;
                string name = (side == 0 ? input.First : input.Second)[pinnedSlot].Nickname;
                var label = LegacyOpeningFpsPresentation.Label(button.transform, "Text");
                label.supportRichText = false;
                label.color = Color.white;
                LegacyOpeningFpsPresentation.FitCaption(label,
                    Localize($"固定到实况并查交火 · {name}", $"Pin in live match & view fights · {name}"), 20);
            }
        }

        private void RefreshFightButton(Transform page)
        {
            var button = page.Find("Player fights").GetComponent<Button>();
            button.interactable = pinnedSide >= 0;
            string name = pinnedSide < 0 ? null : (pinnedSide == 0 ? input.First : input.Second)[pinnedSlot].Nickname;
            LegacyOpeningFpsPresentation.Label(button.transform, "Text").text = pinnedSide < 0
                ? Localize("尚未固定选手", "No player pinned")
                : Localize($"查看交火 · {name}", $"Fights · {name}");
        }

        // Only an explicit pin changes the live selection. Back from a clip keeps the source feed intact.
        private void PinHistoryPlayer(int side, int slot)
        {
            if (pinnedSide != side || pinnedSlot != slot)
                lastWatchedKill = null;
            mapAnchor = -1;
            pinnedSide = side;
            pinnedSlot = slot;
            FocusPlayer(side, slot);
            if (historyPanel != null)
                RefreshFightButton(historyPanel.transform.Find("Rounds/Page"));
        }

        private void PinAndShowFights(int side, int slot, int anchor = 1)
        {
            PinHistoryPlayer(side, slot);
            if (historyPanel == null)
                OpenHistory();
            leaveFeed?.Invoke();
            ShowKills(historyPanel.transform.Find("Rounds/Page"), null, anchor: anchor);
        }

        private void ChooseFighter(Transform source, int anchor) =>
            ShowHistoryRoster(source, LegacyFpsHistoryPage.Fights, anchor, pinnedSide, pinnedSlot,
                (side, slot) => PinAndShowFights(side, slot, anchor));

        private void ShowHistoryRoster(Transform source, LegacyFpsHistoryPage purpose, int anchor,
            int selectedSide, int selectedSlot, Action<int, int> choose)
        {
            source.gameObject.SetActive(false);
            string rosterName = purpose switch
            {
                LegacyFpsHistoryPage.Purchases => "Spending roster",
                LegacyFpsHistoryPage.Rounds => "Round roster",
                _ => "Fight roster"
            };
            var picker = Overlay(rosterName, source.parent);
            picker.color = Color.clear;
            picker.raycastTarget = false;
            var panel = picker.transform;
            void Back()
            {
                picker.name = "Closed roster";
                picker.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(picker.gameObject);
                source.gameObject.SetActive(true);
            }
            HistoryButton(panel, "Cancel", Localize("取消", "Cancel"), -580, 402, Back);
            // Use the map's settled lineup and factions at the requested round, even
            // if the visible replay is still paused before the side switch.
            var frame = history[anchor - 1].End;
            string prompt = purpose switch
            {
                LegacyFpsHistoryPage.Purchases => Localize($"第 {frame.Round} 回合结算 · 选择选手查看本图逐回合花费和开局装备",
                    $"After round {frame.Round} · Select a player to review spending and starting gear by round"),
                LegacyFpsHistoryPage.Rounds => Localize($"第 {frame.Round} 回合结算 · 选择回看时跟随的选手",
                    $"After round {frame.Round} · Choose a player to follow at round start"),
                _ when IsReplay => Localize($"第 {frame.Round} 回合结算 · 选择录像中跟随的选手，查看本图击杀和阵亡记录",
                    $"After round {frame.Round} · Follow a player in the replay and review their kills and deaths"),
                _ => Localize($"第 {frame.Round} 回合结束 · 点选手固定到实况，查看本图击杀和阵亡记录",
                    $"After round {frame.Round} · Pin a player in the live match to see their kills and deaths on this map")
            };
            HistoryText(panel, "Round", prompt, 0, 308, 1320, 54, 26);

            // Use the original two team buttons and the same player cards as the live HUD.
            var header = (RectTransform)UnityEngine.Object.Instantiate(rosterHeader, panel, false);
            header.name = "TeamSwitch";
            header.anchorMin = header.anchorMax = Vector2.one * .5f;
            header.anchoredPosition = new Vector2(0, 220);
            var tabs = new Button[2];
            var lists = new GameObject[2];
            void ShowTeam(int selected)
            {
                for (int i = 0; i < 2; i++)
                {
                    tabs[i].interactable = i != selected;
                    tabs[i].transform.Find("selected").gameObject.SetActive(i == selected);
                    lists[i].SetActive(i == selected);
                }
            }
            for (int side = 0; side < 2; side++)
            {
                int team = side;
                var tab = tabs[team] = header.Find($"Bth_Team{team + 1}").GetComponent<Button>();
                tab.gameObject.SetActive(true);
                tab.enabled = true;
                tab.transition = Selectable.Transition.None;
                var highlight = UnityEngine.Object.Instantiate(root.transform.Find("PlayerInfo/selected"), tab.transform, false);
                highlight.name = "selected";
                highlight.GetComponent<Image>().raycastTarget = false;
                bool defense = (team == 0) == frame.FirstOnDefense;
                tab.targetGraphic.color = defense ? Defense : Attack;
                var rect = (RectTransform)tab.transform;
                rect.anchoredPosition = new Vector2(220 + 435 * team, 0);
                rect.sizeDelta = new Vector2(420, 44);
                var label = LegacyOpeningFpsPresentation.Label(tab.transform, "Text");
                label.supportRichText = false;
                label.color = Color.white;
                LegacyOpeningFpsPresentation.FitCaption(label, (defense ? "CT · " : "T · ") + teamNames[team], 22);
                tab.onClick.AddListener(() => ShowTeam(team));
                var list = Overlay($"Team {team + 1}", panel);
                lists[team] = list.gameObject;
                list.color = Color.clear;
                list.raycastTarget = false;
                var template = (RectTransform)root.transform.Find(team == 0 ? "PlayerInfo" : "PlayerInfo2");
                foreach (var player in frame.Players.Where(p => p.Side == team))
                {
                    int slot = player.Slot;
                    var card = UnityEngine.Object.Instantiate(template, list.transform, false);
                    card.name = $"Player {slot + 1}";
                    card.anchorMin = card.anchorMax = new Vector2(.5f, .5f);
                    card.anchoredPosition = new Vector2(0, 130 - slot * (card.rect.height + 12));
                    // A report can be reopened long after a transfer. Use the recorded lineup.
                    var portrait = IsReplay ? (team == 0 ? archive.Replay.FirstTeam : archive.Replay.SecondTeam).Portraits[slot] : default;
                    var identity = IsReplay ? default : liveMembers[team][slot].Draft.PlayerIdentity;
                    var row = new RosterRow(this, card, player.Nickname,
                        IsReplay ? portrait.Figure : identity.Figure, IsReplay ? portrait.CustomFigure : identity.CustomFigure, () =>
                        {
                            Back();
                            choose(team, slot);
                        });
                    row.Show(player, defense);
                    row.Select(team == selectedSide && slot == selectedSlot);
                    card.gameObject.SetActive(true);
                }
            }
            ShowTeam(Math.Max(0, selectedSide));
        }

        private void ShowKills(Transform page, LegacyFpsRoundResult round, int index = -1, int anchor = 1,
            bool fromMvp = false)
        {
            bool personal = round == null;
            int focusTeam = pinnedSide, focusSlot = pinnedSlot;
            var entries = new List<(LegacyFpsRoundResult Round, int Tick, LegacyFpsMatchEvent Kill)>();
            // Team and slot stay stable across the side switch. Names and CT/T do not identify a player.
            foreach (var record in history)
            {
                if ((!personal && record.Result.Round != round.Round) ||
                    !kills.TryGetValue(record.Result.Round, out var events))
                    continue;
                foreach (var (tick, kill) in events)
                    if (!personal || (kill.Side == focusTeam && kill.Slot == focusSlot) ||
                        (kill.TargetSide == focusTeam && kill.TargetSlot == focusSlot))
                        entries.Add((record.Result, tick, kill));
            }
            string title;
            if (personal)
            {
                var player = (focusTeam == 0 ? input.First : input.Second)[focusSlot];
                int scored = entries.Count(e => e.Kill.Side == focusTeam && e.Kill.Slot == focusSlot);
                int lost = entries.Count(e => e.Kill.TargetSide == focusTeam && e.Kill.TargetSlot == focusSlot);
                title = Localize($"{player.Nickname} · 击杀 {scored} · 阵亡 {lost}",
                    $"{player.Nickname} · Kills {scored} · Deaths {lost}");
            }
            else
                title = Localize($"第 {round.Round} 回合 · 击杀详情", $"Round {round.Round} · Kill feed");
            if (index < 0)
            {
                int watched = entries.FindIndex(e => ReferenceEquals(e.Kill, lastWatchedKill));
                if (watched < 0 && personal && (IsReplay || fromMvp))
                {
                    watched = entries.FindIndex(e => e.Round.Round >= anchor);
                    if (watched < 0)
                        watched = entries.Count - 1;
                }
                index = Math.Max(0, watched) / EventsPerPage;
            }
            var table = OpenEventFeed(page, "Kill Feed", title, entries.Count, index, next => ShowKills(page, round, next, anchor));
            if (personal)
                HistoryButton(table, "Choose player", Localize("切换选手", "Switch player"), -320, 402,
                    () => ChooseFighter(table, IsReplay && entries.Count > 0 ? entries[index * EventsPerPage].Round.Round : anchor));
            HistoryText(table, "Time", personal ? Localize("回合 / 已用时间", "Round / Elapsed") :
                Localize("已用时间", "Elapsed"), -614, 285, 150);
            HistoryText(table, "Killer", Localize("击杀者", "Killer"), -382, 285, 300);
            HistoryText(table, "Weapon", Localize("武器", "Weapon"), -48, 285, 320);
            HistoryText(table, "Victim", Localize("阵亡者", "Victim"), 300, 285, 310);
            if (entries.Count == 0)
                HistoryText(table, "Empty", Localize("没有该选手的击杀或阵亡记录", "No kills or deaths recorded for this player."),
                    0, 0, 980, 54);
            var highlights = new List<(Image Row, LegacyFpsMatchEvent Kill, Color32 Normal)>();
            void RefreshSelection()
            {
                foreach (var item in highlights)
                    item.Row.color = ReferenceEquals(item.Kill, lastWatchedKill)
                        ? new Color32(43, 94, 130, 255) : item.Normal;
            }
            for (int i = 0; i < EventsPerPage && index * EventsPerPage + i < entries.Count; i++)
            {
                var (result, tick, kill) = entries[index * EventsPerPage + i];
                int number = result.Round;
                var line = HistoryRow(table, $"Kill {i + 1}", 56);
                line.rectTransform.anchoredPosition = new Vector2(0, 230 - i * 62);
                highlights.Add((line, kill, HistoryTint(i)));
                HistoryText(line.transform, "Time", personal ? $"{number} / {EventClock(tick)}" : EventClock(tick), -614, 0, 150);
                void Watch(int side, int slot)
                {
                    if (IsReplay)
                        RememberFeed(LegacyFpsHistoryPage.Fights, number, personal ? focusTeam : -1,
                            personal ? focusSlot : -1, kill);
                    lastWatchedKill = kill;
                    RefreshSelection();
                    WatchEvent(number, tick, side, slot);
                }
                void Player(string key, int side, int slot, float x)
                {
                    bool ct = (side == 0) == result.FirstOnDefense;
                    var starter = (side == 0 ? input.First : input.Second)[slot];
                    var label = HistoryText(line.transform, key, (ct ? "CT · " : "T · ") + starter.Nickname, x, 0, 310, 48);
                    label.color = ct ? new Color32(90, 197, 255, 255) : new Color32(255, 137, 114, 255);
                    label.raycastTarget = true;
                    var watch = label.gameObject.AddComponent<Button>();
                    watch.targetGraphic = label;
                    watch.onClick.AddListener(() => Watch(side, slot));
                }
                Player("Killer", kill.Side, kill.Slot, -382);
                Player("Victim", kill.TargetSide, kill.TargetSlot, 300);
                var weapon = Token("Weapon icon", line.transform, new Vector2(92, 40));
                weapon.rectTransform.anchoredPosition = new Vector2(-168, 0);
                weapon.sprite = FpsSprite(kill.WeaponName);
                HistoryText(line.transform, "Weapon", kill.WeaponName, -26, 0, 176, 42);
                if (kill.HeadshotKill)
                {
                    var headshot = Token("Headshot", line.transform, new Vector2(42, 42));
                    headshot.rectTransform.anchoredPosition = new Vector2(98, 0);
                    headshot.sprite = FpsSprite("HeadBoom");
                }
                HistoryButton(line.transform, "Watch", Localize("回看交火", "Watch fight"), 575, 0,
                    () => Watch(personal ? focusTeam : kill.Side, personal ? focusSlot : kill.Slot), 200, 44);
            }
            RefreshSelection();
            string hint = personal ? Localize("回看交火跟随固定选手，点昵称可换人。最多提前 4 秒暂停，按播放继续。",
                "Watch fight follows the pinned player. Click a name to switch. Playback pauses up to 4 game seconds before the kill. Press Play to resume.") :
                Localize("点昵称跟随该选手，点“回看交火”跟随击杀者。最多提前 4 秒暂停，按播放继续。",
                    "Click a name to follow that player or Watch fight to follow the killer. Playback pauses up to 4 game seconds before the kill. Press Play to resume.");
            if (personal && !IsReplay)
                hint = Localize("回看交火跟随固定选手，点昵称只切换回看视角。最多提前 4 秒暂停，按播放继续。",
                    "Watch fight follows the pinned player. Names change only the replay view. Press Play to start up to 4 game seconds before the kill.");
            HistoryText(table, "Hint", hint, 0, -395, entries.Count > EventsPerPage ? 900 : 1360, 58, 22);
        }

        // Use the round-end scoreboard's two winner rows. Split at each real side
        // switch and keep absolute numbers across regulation and repeated overtimes.
        private void ShowRoundPicker(Transform page, int anchor)
        {
            int side = pinnedSide, slot = pinnedSlot;
            int watched = anchor;
            string mapName = LegacyOpeningFpsResearch.MapName(input.MapId);
            string StageName(int stage) => stage == 0 ? Localize("常规时间", "Regulation") :
                Localize($"加时 {stage}", $"Overtime {stage}");

            void Stage(int stage)
            {
                int first = history.FindIndex(item => item.Result.Overtime == stage) + 1;
                int last = history.FindLastIndex(item => item.Result.Overtime == stage) + 1;
                string title = Localize($"第 {mapNumber} 图 · {mapName}", $"Map {mapNumber} · {mapName}");
                var table = OpenEventFeed(page, "Round picker", $"{title} · {StageName(stage)}", 0, 0, null);
                var following = HistoryText(table, "Following", "", 0, 285, 1280, 48, 24);
                Button clear = null;
                clear = HistoryButton(table, "Clear", Localize("取消跟随", "Stop following"), 302, 402,
                    () => Follow(-1, -1));
                void Follow(int team, int player)
                {
                    side = team;
                    slot = player;
                    clear.interactable = side >= 0;
                    if (side < 0)
                        following.text = Localize("全场视角", "Full map");
                    else
                    {
                        string name = (side == 0 ? input.First : input.Second)[slot].Nickname;
                        following.text = Localize("跟随", "Following") + $" · {teamNames[side]} · #{slot + 1} {name}";
                    }
                }
                Follow(side, slot);
                HistoryButton(table, "Choose player", Localize("选择选手", "Choose player"), -320, 402,
                    () => ShowHistoryRoster(table, LegacyFpsHistoryPage.Rounds, Mathf.Clamp(watched, first, last),
                        side, slot, Follow));

                void Watch(int number)
                {
                    if (IsReplay)
                    {
                        RememberFeed(LegacyFpsHistoryPage.Rounds, number);
                        PinHistoryPlayer(side, slot);
                        CloseHistory(number);
                        return;
                    }
                    // Keep the previous highlight if the viewer cancels while this round is loading.
                    watchRound(number, 0, side, slot, opened: () =>
                    {
                        if (watched >= first && watched <= last)
                            table.Find($"Round {watched}").GetComponent<Image>().color = new Color32(59, 103, 158, 255);
                        watched = number;
                        table.Find($"Round {number}").GetComponent<Image>().color = new Color32(43, 134, 124, 255);
                    });
                }

                int half = (stage == 0 ? LegacyFpsMatchSimulation.RegulationRounds : LegacyFpsMatchSimulation.OvertimeRounds) / 2;
                for (int part = 0; part < 2; part++)
                {
                    int start = first + part * half;
                    float y = 92 - part * 282;
                    string heading = part == 0 ? Localize("上半场", "First half") : Localize("下半场", "Second half");
                    if (start > last)
                    {
                        HistoryText(table, "Pending", Localize("下半场暂无已结束回合", "No completed rounds in the second half"),
                            0, y, 1000, 48);
                        break;
                    }
                    int end = Math.Min(last, start + half - 1);
                    string range = start == end ? Localize($"第 {start} 回合", $"Round {start}") : $"{start}–{end}";
                    HistoryText(table, $"Half {part + 1}", $"{heading} · {range}", 0, y + 116, 1100, 42, 25);
                    for (int team = 0; team < 2; team++)
                    {
                        bool defense = (team == 0) == history[start - 1].Result.FirstOnDefense;
                        var label = HistoryText(table, $"Half {part + 1} team {team + 1}",
                            (defense ? "CT · " : "T · ") + teamNames[team], -520, y + (team == 0 ? 52 : -52), 310, 48, 22);
                        label.color = defense ? new Color32(90, 197, 255, 255) : new Color32(255, 137, 114, 255);
                    }
                    for (int i = start; i <= end; i++)
                    {
                        var round = history[i - 1].Result;
                        float step = 1020f / half;
                        var button = HistoryButton(table, $"Round {i}", $"{i}\n{round.FirstScore}–{round.SecondScore}",
                            -342 + (i - start + .5f) * step, y, () => Watch(round.Round), step - 5, 162);
                        if (i == watched)
                            button.image.color = new Color32(43, 134, 124, 255);
                        var caption = LegacyOpeningFpsPresentation.Label(button.transform, "Text");
                        caption.rectTransform.sizeDelta = new Vector2(step - 8, 54);
                        caption.resizeTextMaxSize = caption.fontSize = 19;
                        var icon = Token("Winner", button.transform, new Vector2(42, 42));
                        icon.sprite = FpsSprite(LegacyOpeningFpsRoundReviewView.WinSprite(round));
                        icon.rectTransform.anchoredPosition = new Vector2(0, round.WinnerSide == 0 ? 52 : -52);
                    }
                }
                void Move(int target)
                {
                    leaveFeed();
                    Stage(target);
                }
                if (stage > 0)
                    HistoryButton(table, "Previous stage", Localize("返回", "Back to ") + StageName(stage - 1),
                        -580, -395, () => Move(stage - 1));
                if (last < history.Count)
                    HistoryButton(table, "Next stage", Localize("查看", "View ") + StageName(stage + 1),
                        580, -395, () => Move(stage + 1));
                HistoryText(table, "Hint", Localize("图标标出胜方。点击回合号或比分，暂停在该回合开局。",
                    "Icons mark the winner. Select a round or score to pause at its start."), 0, -395, 900, 54, 22);
            }
            Stage(history[anchor - 1].Result.Overtime);
        }

        private void AddHistoryHeader(Transform table, float y)
        {
            var header = Token("Statistics header", table, new Vector2(1392, 52));
            header.rectTransform.anchoredPosition = new Vector2(0, y);
            var source = historyStats.Find("dk").GetComponent<Image>();
            header.sprite = source.sprite;
            header.color = source.color;
            header.preserveAspect = false;
        }

        // Use the HUD's match-time badges even if a club has since been renamed.
        private void HistoryTeams(Transform table)
        {
            AddHistoryHeader(table, 337);
            for (int i = 0; i < 2; i++)
            {
                float centre = i == 0 ? -9 : 287;
                var original = root.transform.Find($"GameScoreBoard/clubicon{i + 1}");
                var badge = (RectTransform)UnityEngine.Object.Instantiate(original, table, false);
                badge.name = $"Club {i + 1}";
                badge.anchorMin = badge.anchorMax = badge.pivot = Vector2.one * .5f;
                badge.anchoredPosition = new Vector2(centre - 116, 337);
                badge.localScale = Vector3.one * (42f / badge.rect.height);
                foreach (var graphic in badge.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                HistoryText(table, i == 0 ? "First" : "Second", teamNames[i], centre + 23, 337, 230);
            }
        }

        private static Color32 HistoryTint(int index) => new Color32(83, 88, 110, (byte)(index % 2 == 0 ? 82 : 46));

        private Image HistoryRow(Transform table, string key, float height)
        {
            var image = Token(key, table, new Vector2(1392, height));
            var source = historyStats.Find("team1/player1").GetComponent<Image>();
            image.sprite = source.sprite;
            image.preserveAspect = false;
            image.type = source.type;
            return image;
        }

        private const int HistoryPageSize = 8;

        private void ShowHistoryPage(int page, bool plans = false)
        {
            var panel = historyPanel.transform.Find("Rounds");
            var old = panel.Find("Page");
            if (old != null)
            {
                old.name = "Closed";
                old.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(old.gameObject);
            }
            var body = Overlay("Page", panel);
            body.color = Color.clear;
            body.raycastTarget = false;
            var table = body.transform;
            int pages = (history.Count + HistoryPageSize - 1) / HistoryPageSize;
            var commands = IsReplay ? archive.Replay.Commands : simulation.TacticCommands;
            // Older replays can contain explicit orders even before automatic plans were tracked.
            bool automaticPlans = input.Rules >= LegacyFpsRulesVersion.V12;
            int current = CaptureFrame().Round;
            int anchor = (current - 1) / HistoryPageSize == page ? current : page * HistoryPageSize + 1;
            HistoryButton(table, "Choose player", Localize("选择选手", "Choose player"), -622, 402,
                () => ChooseFighter(table, anchor), 146);
            HistoryButton(table, "Player fights", "", -436, 402, () => ShowKills(table, null, anchor: anchor), 202);
            HistoryButton(table, "Player spending", Localize("个人花费", "Spending"), -255, 402,
                () => OpenSpending(table, anchor), 140);
            RefreshFightButton(table);
            HistoryTeams(table);
            HistoryText(table, "Round", Localize("回合", "Round"), -622, 337, 144);
            HistoryText(table, "Score", Localize("比分", "Score"), -483, 337, 120);
            HistoryText(table, "Winner", Localize("胜方 / 原因", "Winner / reason"), -284, 337, 254);
            HistoryText(table, "MVP", "MVP", 563, 337, 250);
            int firstEvent = bombEvents.FindIndex(item => item.Round >= current);
            int focus = watchedBombIndex >= 0 && bombEvents[watchedBombIndex].Round == current
                ? watchedBombIndex : firstEvent >= 0 ? firstEvent : bombEvents.Count - 1;
            HistoryButton(table, "C4", bombEvents.Count == 0 ? Localize("暂无 C4 记录", "No C4 events") :
                Localize("C4 记录", "C4 events"), 48, 402, () => ShowBombEvents(table, focus / EventsPerPage), 136)
                .interactable = bombEvents.Count > 0;
            HistoryButton(table, "Weapons", Localize("捡枪与交枪", "Weapon log"), 209, 402,
                () => ShowGunEvents(table), 166);
            bool tracksThrows = input.Rules >= LegacyFpsRulesVersion.V3;
            HistoryButton(table, "Utility", tracksThrows ? Localize("投掷记录", "Utility log") :
                Localize("无投掷数据", "No utility data"), 380, 402, () => ShowThrows(table), 156).interactable = tracksThrows;
            bool canReuse = !IsReplay && simulation.CanSetNextRoundPlan;
            var feedback = HistoryText(table, "Pages", "", 0, -411, 920, 36, 22);
            bool hasChoice = false;
            for (int i = page * HistoryPageSize; i < Math.Min(history.Count, (page + 1) * HistoryPageSize); i++)
            {
                var (round, first, second, tacticId, _) = history[i];
                var row = HistoryRow(table, $"Round {round.Round}", 74);
                row.rectTransform.anchoredPosition = new Vector2(0, 270 - 80 * (i % HistoryPageSize));
                row.color = round.Round == current ? new Color32(43, 94, 130, 255) :
                    HistoryTint(i);
                int number = round.Round;
                string stage = round.Overtime == 0 ? "" : Localize($"加时 {round.Overtime} · ", $"OT{round.Overtime} · ");
                bool eligible = canReuse && tacticId.HasValue && simulation.CanReuseFirstTeamTactic(round, tacticId.Value);
                hasChoice |= eligible;
                HistoryText(row.transform, "Number", stage + number, -622, eligible ? 18 : 0, 140);
                if (eligible)
                    HistoryButton(row.transform, "Reuse", Localize("沿用战术", "Reuse tactic"), -622, -16,
                        () => ReuseTactic(tacticId.Value, feedback), 134, 34);
                bool hasKills = kills.ContainsKey(number);
                HistoryText(row.transform, "Score", $"{round.FirstScore}–{round.SecondScore}", -483, hasKills ? 18 : 0, 120);
                if (hasKills)
                    HistoryButton(row.transform, "Kills", Localize("击杀详情", "Kill feed"), -483, -16,
                        () => ShowKills(table, round), 126, 34);
                string reason = round.Reason switch
                {
                    LegacyFpsRoundReason.BombDefused => Localize("拆包", "Defusal"),
                    LegacyFpsRoundReason.BombExploded => Localize("爆炸", "Explosion"),
                    LegacyFpsRoundReason.TimeExpired => Localize("时间耗尽", "Time expired"),
                    _ => Localize("全歼", "Elimination")
                };
                var winner = Token("Win reason", row.transform, new Vector2(46, 46));
                winner.sprite = FpsSprite(LegacyOpeningFpsRoundReviewView.WinSprite(round));
                winner.rectTransform.anchoredPosition = new Vector2(-390, 0);
                HistoryText(row.transform, "Winner", teamNames[round.WinnerSide], -256, 16, 200);
                HistoryText(row.transform, "Reason", reason, IsReplay ? -256 : -305, -16, IsReplay ? 200 : 106, 30, 20);
                if (!IsReplay)
                    HistoryButton(row.transform, "Watch", Localize("回看", "Watch"), -205, -16,
                        () => watchRound(number, 0, pinnedSide, pinnedSlot), 86, 34);
                void Team(int side, string key, float x, bool defense, string tactic, float equipment)
                {
                    if (plans)
                    {
                        // A frozen round can be edited several times at the same tick. Only the last
                        // order for this team applies. The route name comes from the played frame.
                        var command = commands.LastOrDefault(item => item.Side == side && item.Round == number);
                        if (!automaticPlans && command == null)
                        {
                            HistoryText(row.transform, key, string.IsNullOrEmpty(tactic) ? "—" : tactic, x, 17, 282, 32, 20);
                            HistoryText(row.transform, key + " buy", Localize("采购未记录", "Buy not recorded"), x, -17, 282, 32, 20);
                            return;
                        }
                        var mode = command?.BuyMode ?? LegacyFpsBuyMode.Auto;
                        string route = LegacyOpeningFpsRoundTacticsView.TacticLabel(tactic, command?.TacticId == null);
                        HistoryText(row.transform, key, route, x, 17, 282, 32, 20);
                        string buy = LegacyOpeningFpsRoundTacticsView.BuyPlanLabel(mode);
                        if (side == 0 && canReuse && mode != LegacyFpsBuyMode.Custom)
                        {
                            // Presets are independent of the old faction. Never replay another
                            // round's inventory or charge a buyer before the new plan is confirmed.
                            HistoryButton(row.transform, "Preview buy", Localize("预览 · ", "Preview · ") + buy,
                                x, -17, () => editHistoricalBuy?.Invoke(number, mode), 266, 34);
                        }
                        else
                            HistoryText(row.transform, key + " buy", buy, x, -17, 282, 32, 20);
                        return;
                    }
                    HistoryText(row.transform, key, string.IsNullOrEmpty(tactic) ? "—" : tactic, x, 16, 282);
                    string value = equipment.ToString("F0", CultureInfo.InvariantCulture);
                    HistoryText(row.transform, key + " gear", (defense ? "CT" : "T") + " · $" + value, x, -16, 282, 30, 20);
                }
                Team(0, "First", -9, round.FirstOnDefense, first, round.FirstStartingEquipment);
                Team(1, "Second", 287, !round.FirstOnDefense, second, round.SecondStartingEquipment);
                var winners = round.WinnerSide == 0 ? input.First : input.Second;
                string mvp = round.MvpSlot < 0 ? "—" : winners[round.MvpSlot].Nickname;
                var name = HistoryText(row.transform, "MVP", mvp, 563, 16, 248);
                if (round.MvpSlot >= 0)
                {
                    // The MVP belongs to the team at this round, not the current CT or T column.
                    name.raycastTarget = true;
                    var follow = name.gameObject.AddComponent<Button>();
                    follow.targetGraphic = name;
                    follow.onClick.AddListener(() =>
                    {
                        lastWatchedKill = null;
                        PinHistoryPlayer(round.WinnerSide, round.MvpSlot);
                        ShowKills(table, null, anchor: number, fromMvp: true);
                    });
                    name.color = new Color32(255, 210, 104, 255);
                    string action = round.MvpObjective switch
                    {
                        LegacyFpsMatchEventKind.BombPlanted => Localize("安包", "Planted"),
                        LegacyFpsMatchEventKind.BombDefused => Localize("拆包", "Defused"),
                        _ => Localize($"击杀 {round.MvpKills}", $"Kills {round.MvpKills}")
                    };
                    HistoryText(row.transform, "Action", action, 563, -16, 248, 30, 20);
                }
                if (IsReplay)
                {
                    row.raycastTarget = true;
                    var jump = row.gameObject.AddComponent<Button>();
                    jump.targetGraphic = row;
                    jump.onClick.AddListener(() => CloseHistory(number));
                }
            }
            HistoryButton(table, "Previous", Localize("上一页", "Previous"), -580, -393,
                () => ShowHistoryPage(page - 1, plans)).interactable = page > 0;
            HistoryButton(table, "Next", Localize("下一页", "Next"), 580, -393,
                () => ShowHistoryPage(page + 1, plans)).interactable = page + 1 < pages;
            bool showPlans = automaticPlans || commands.Count > 0;
            string planLabel = !showPlans ? Localize("无采购方案", "No buy plans") :
                plans ? Localize("查看装备", "Show gear") : Localize("战术与采购", "Round plans");
            HistoryButton(table, "Toggle plans", planLabel, -345, -365,
                () => ShowHistoryPage(page, !plans), 196, 42).interactable = showPlans;
            HistoryButton(table, "Pick round", Localize("按半场选局", "Pick a round"), -137, -365,
                () => ShowRoundPicker(table, anchor), 194, 42);
            string legend;
            if (!plans)
                legend = Localize("队名下方为战术、阵营与开局人均装备价值", "Teams show tactic, side and average starting gear value");
            else if (!automaticPlans)
                legend = Localize("旧录像仅显示已记录的采购指令", "Only saved buy orders are shown for this replay");
            else if (canReuse)
                legend = Localize("预览采购预设，保留下局战术。不能套用自定义清单。", "Preview a preset and keep your tactic. Custom orders cannot be copied.");
            else
                legend = Localize("战术选择与采购方式，按本回合最终安排显示", "Final tactic selection and buy plan for each round");
            HistoryText(table, "Legend", legend, 209, -365, 468, 46, 20);
            string hint = IsReplay ? Localize("点击一行，暂停在该回合开局", "Select a row to pause at round start") :
                Localize("比赛结束，返回查看终局", "Match over. Return to the final round.");
            if (canReuse)
            {
                string side = simulation.IsNextRoundDefense(0) ? "CT" : "T";
                hint = Localize($"第 {simulation.NextRound} 回合 · {side} · ", $"Round {simulation.NextRound} · {side} · ") +
                    (hasChoice ? Localize("沿用我方战术，保留经济安排", "Reuse our tactic and keep the buy plan") :
                        Localize("本页没有可沿用的战术", "No eligible tactics on this page"));
            }
            feedback.text = $"{page + 1} / {pages}    ·    {hint}";
        }

        private Text HistoryText(Transform parent, string name, string value, float x, float y,
            float width, float height = 32, int fontSize = 24)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.gameObject.layer = parent.gameObject.layer;
            text.transform.SetParent(parent, false);
            text.rectTransform.sizeDelta = new Vector2(width, height);
            text.rectTransform.anchoredPosition = new Vector2(x, y);
            text.font = mainClock.font;
            text.fontSize = text.resizeTextMaxSize = fontSize;
            text.resizeTextMinSize = 15;
            text.resizeTextForBestFit = true;
            text.alignment = TextAnchor.MiddleCenter;
            text.supportRichText = text.raycastTarget = false;
            text.text = value;
            return text;
        }

        private Button HistoryButton(Transform parent, string name, string label, float x, float y, Action click,
            float width = 224, float height = 54)
        {
            var image = Token(name, parent, new Vector2(width, height));
            image.rectTransform.anchoredPosition = new Vector2(x, y);
            image.color = historyPanel == null ? new Color32(59, 103, 158, 255) : finish.image.color;
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(click.Invoke);
            bool flip = name == "Previous" || name == "Next";
            HistoryText(image.transform, "Text", label, 0, 0, width - (flip ? 72 : 10), height - 4);
            if (flip)
            {
                var arrow = Token("Direction", image.transform, Vector2.one * 26);
                var original = root.transform.Find("GameController/" + (name == "Next" ? "Btn_NextRound" : "Btn_LastRound"));
                arrow.sprite = original.GetComponent<Image>().sprite;
                arrow.rectTransform.localRotation = original.localRotation;
                arrow.rectTransform.localScale = original.localScale;
                arrow.rectTransform.anchoredPosition = new Vector2((width / 2 - 22) * (name == "Next" ? 1 : -1), 0);
            }
            return button;
        }

        private void SetPaused(bool value)
        {
            if (!value && landingMarker != null)
                landingMarker.gameObject.SetActive(false);
            bool changed = paused != value;
            paused = value;
            if (changed)
                RefreshSpeed();
            if (paused)
                audio.StopActionSounds();
            play.image.sprite = FpsSprite(paused ? "btn_play" : "btn_pause");
            if (changed && messages.Count > LogPageSize)
                RefreshLogger();
        }

        private void SeekReplay(int target, bool rewind, bool resume = false, int roundTick = 0)
        {
            if (seekRound != 0 || replayFailed)
                return;
            logPageFromEnd = 0;
            audio.Stop();
            mapEffects.Clear();
            if (rewind)
            {
                playback = ObserverPlayback();
                messages.Clear();
                lastReportedRound = 0;
                RefreshLogger();
            }
            elapsed = 0;
            SetPaused(!resume);
            if (roundTick == 0 && CaptureFrame().Round >= target)
            {
                // Rewinding constructs round one before its opening orders. Both Previous
                // and a history jump should pause with the same bought equipment as later rounds.
                if (!resume && target == 1 && playback.ElapsedTicks == 0)
                {
                    if (!Step())
                        return;
                    Record(CaptureFrame());
                    RefreshLogger();
                }
                Render(CaptureFrame());
                return;
            }
            seekRound = target;
            seekRoundTick = roundTick;
            backToHistory.interactable = false;
            nextRound.interactable = previousRound.interactable = play.interactable = tacticButton.interactable = false;
        }

        private bool ReachedSeekTarget(LegacyFpsMatchFrame frame) =>
            frame.WinnerSide.HasValue || frame.Round > seekRound ||
            frame.Round == seekRound && frame.RoundTick >= seekRoundTick;

        private void AdvanceReplaySeek()
        {
            LegacyFpsMatchFrame frame = CaptureFrame();
            for (int tick = 0; tick < 256 && !ReachedSeekTarget(frame); tick++)
            {
                if (!Step())
                    return;
                frame = CaptureFrame();
                Record(frame);
            }
            Render(frame);
            RefreshLogger();
            if (ReachedSeekTarget(frame))
            {
                if (seekLanding != null && frame.Round == seekRound && frame.RoundTick == seekRoundTick)
                    ShowLanding(seekLanding);
                seekLanding = null;
                seekRound = seekRoundTick = 0;
                backToHistory.interactable = true;
                play.interactable = previousRound.interactable = tacticButton.interactable = true;
                nextRound.interactable = !frame.WinnerSide.HasValue;
            }
            else
                playbackClock.text = Localize($"第 {frame.Round} → {seekRound} 回合", $"R{frame.Round} → R{seekRound}");
        }

        private void ContinueLogAtEdge()
        {
            // CSUIGameLogger lets the user scroll through the whole match while paused.
            // The original elastic ScrollRect processes a wheel step or drag before this
            // callback. Cross a TMP page boundary only when the gesture goes past it.
            if (!paused || messages.Count <= LogPageSize)
                return;
            float position = scroll.content.anchoredPosition.y;
            float bottom = Mathf.Max(0, scroll.content.rect.height - scroll.viewport.rect.height);
            if (position < -.5f && olderLog.interactable)
                ChangeLogPage(1);
            else if (position > bottom + .5f && newerLog.interactable)
                ChangeLogPage(-1);
        }

        private void ChangeLogPage(int offset)
        {
            if (!paused || seekRound != 0)
                return;
            logPageFromEnd += offset;
            RefreshLogger();
            if (offset < 0)
                scroll.verticalNormalizedPosition = 1;
        }

        private void RefreshLogger()
        {
            int last = Math.Max(0, (messages.Count - 1) / LogPageSize);
            bool paging = paused && last > 0;
            logPageFromEnd = paging ? Mathf.Clamp(logPageFromEnd, 0, last) : 0;
            int end = messages.Count - logPageFromEnd * LogPageSize;
            int start = Math.Max(0, end - LogPageSize);
            olderLog.gameObject.SetActive(paging);
            newerLog.gameObject.SetActive(paging);
            logPages.gameObject.SetActive(paging);
            olderLog.interactable = logPageFromEnd < last;
            newerLog.interactable = logPageFromEnd > 0;
            logPages.text = $"{last + 1 - logPageFromEnd} / {last + 1}";
            ((RectTransform)scroll.transform).offsetMax = paging ? logUpperEdge + Vector2.down * 38 : logUpperEdge;
            logger.text = string.Join("\n", messages.GetRange(start, end - start));
            logger.ForceMeshUpdate();
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, logger.preferredHeight);
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 0;
        }

        private void Finish(LegacyFpsMatchFrame frame)
        {
            try
            {
                completed(frame);
            }
            finally
            {
                close();
            }
        }

        private bool Record(LegacyFpsMatchFrame frame, bool presentEffects = false)
        {
            if (!IsReplay && clip == null && !skipping)
            {
                if (currentFrames.Count != 0 && currentFrames[0].Round != frame.Round)
                    currentFrames.Clear();
                currentFrames.Add(frame);
                RememberEvents(frame);
            }
            int before = messages.Count;
            if (lastPresentationRound != frame.Round)
            {
                audio.StopActionSounds();
                mapEffects.Clear();
                lastPresentationRound = frame.Round;
            }
            // CSGameManager.BtnSpeed only shortens tick intervals. ShowTrajectory and
            // ThrowBomb* still run at X2-X4, while PlaySound checks for normal speed.
            if (presentEffects)
                mapEffects.Play(frame);
            bool playAudio = presentEffects && rate == 1;
            if (playAudio && input.Rules is (LegacyFpsRulesVersion.V2 or LegacyFpsRulesVersion.V3))
                audio.PlayBombAction(frame.BombAction);
            // Record the resolved route once, including automatically chosen tactics.
            // Clips and rewound replays also start at tick 1, with no live simulation.
            if (frame.RoundTick == 1)
            {
                for (int side = 0; side < 2; side++)
                {
                    string route = side == 0 ? frame.FirstTactic : frame.SecondTactic;
                    if (string.IsNullOrEmpty(route) || frame.Events.Any(e =>
                            e.Kind == LegacyFpsMatchEventKind.TacticApplied && e.Side == side))
                        continue;
                    string team = FeedName(frame, side, teamNames[side]);
                    string verb = Localize(" 使用了战术 ", " used tactic ");
                    RichLog(frame.Round, $"<color=#00ff00>00'00''</color>   {team}{verb}<color=#00ff00>{EscapeLog(route)}</color>");
                }
            }
            foreach (var entry in frame.Events)
            {
                if (playAudio)
                    audio.PlayEvent(entry);
                if (entry.Kind == LegacyFpsMatchEventKind.Kill)
                {
                    string headshot = entry.HeadshotKill ? " " + FeedIcon("HeadBoom", Localize("爆头", "Headshot")) : "";
                    RichLog(frame.Round, FeedClock(frame.RoundTick) + FeedPlayer(frame, entry.Side, entry.Slot) +
                        $"   {FeedIcon(entry.WeaponName)}{headshot}   " + FeedPlayer(frame, entry.TargetSide, entry.TargetSlot));
                }
                else if (entry.Kind == LegacyFpsMatchEventKind.WeaponPickedUp)
                    RichLog(frame.Round, FeedClock(frame.RoundTick) + FeedPlayer(frame, entry.Side, entry.Slot) +
                        Localize(" 捡起 ", " picked up ") + FeedIcon(entry.WeaponName));
                else if (entry.Kind == LegacyFpsMatchEventKind.WeaponTransferred)
                    RichLog(frame.Round, FeedClock(frame.RoundTick) + FeedPlayer(frame, entry.Side, entry.Slot) +
                        Localize(" 把 ", " gave ") + FeedIcon(entry.WeaponName) + Localize(" 给了 ", " to ") +
                        FeedPlayer(frame, entry.TargetSide, entry.TargetSlot));
                else if (entry.IsBombEvent)
                {
                    string actor = entry.Kind == LegacyFpsMatchEventKind.BombExploded ? "" : Name(frame, entry.Side, entry.Slot) + " · ";
                    Log(frame.Round, $"{EventClock(frame.RoundTick)}  {actor}{BombEventName(entry.Kind)} · {BombSite(entry)}");
                }
                else if (entry.Kind == LegacyFpsMatchEventKind.UtilityLanded)
                {
                    string utility = entry.Utility switch
                    {
                        LegacyFpsUtility.Flashbang => Localize("闪光弹", "a flashbang"),
                        LegacyFpsUtility.Grenade => Localize("高爆手雷", "an HE grenade"),
                        LegacyFpsUtility.Smoke => Localize("烟雾弹", "a smoke grenade"),
                        _ => Localize("投掷物", "utility")
                    };
                    Log(frame.Round, $"{ThrowClock(frame.RoundTick)}  {Name(frame, entry.Side, entry.Slot)}{Localize(" 投出了", " threw ")}{utility}");
                }
                else if (entry.Kind == LegacyFpsMatchEventKind.TacticApplied)
                {
                    string tactic = entry.Side == 0 ? frame.FirstTactic : frame.SecondTactic;
                    string buy = LegacyOpeningFpsRoundTacticsView.BuyPlanLabel(entry.Plan.BuyMode);
                    string route = LegacyOpeningFpsRoundTacticsView.TacticLabel(tactic, !entry.Plan.TacticId.HasValue);
                    RichLog(frame.Round, FeedClock(frame.RoundTick) + FeedName(frame, entry.Side, teamNames[entry.Side]) +
                        $" · <color=#00ff00>{EscapeLog(route)}</color> · {EscapeLog(buy)}");
                    if (frame.RoundReceipt(entry.Side) is { Mode: LegacyFpsBuyMode.Custom } receipt)
                    {
                        // CustomGet logs gifts too. Use the actual source and recipient, including utility.
                        foreach (var order in receipt.Orders)
                        {
                            if (order.to < 0 || order.to == order.from)
                                continue;
                            string from = Name(frame, entry.Side, order.from);
                            string to = Name(frame, entry.Side, order.to);
                            string item = LegacyOpeningFpsBuyWeaponView.ItemLabel(LegacyFpsEquipmentDraft.Item(order.itemId));
                            Log(frame.Round, EventClock(frame.RoundTick) + "  " + (order.purchase
                                ? Localize($"代购 · {from} → {to} · {item}", $"Team buy · {from} → {to} · {item}")
                                : Localize($"转交 · {from} → {to} · {item}", $"Transfer · {from} → {to} · {item}")));
                        }
                        Log(frame.Round, teamNames[entry.Side] + Localize(" · 点击队员金额查看采购", " · Click a player's cash to see orders"));
                    }
                }
            }
            bool roundEnded = frame.LastRound is { } settled && settled.Round != lastReportedRound;
            if (roundEnded)
            {
                if (playAudio)
                    audio.PlayRoundWin(frame.LastRound);
                lastReportedRound = frame.LastRound.Round;
                Log(frame.LastRound.Round, $"{teamNames[frame.LastRound.WinnerSide]}{Localize(" 赢得本回合", " won the round")}");
            }
            return messages.Count != before;
        }

        private static string Name(LegacyFpsMatchFrame frame, int side, int slot) =>
            frame.Players.Where(player => player.Side == side && player.Slot == slot).Select(player => player.Nickname).FirstOrDefault() ?? "";

        // Only trusted labels and known atlas names may generate TMP tags. Team and
        // player names may come from imported saves or the club editor.
        private static string EscapeLog(string text) => (text ?? "").Replace('<', '＜').Replace('>', '＞');

        private static string FeedName(LegacyFpsMatchFrame frame, int side, string name)
        {
            bool ct = (side == 0) == frame.FirstOnDefense;
            return $"<color={(ct ? "#22a9ff" : "#ff4b2d")}><i>{EscapeLog(name)}</i></color>";
        }

        private static string FeedPlayer(LegacyFpsMatchFrame frame, int side, int slot) =>
            FeedName(frame, side, Name(frame, side, slot));

        private static string FeedClock(int tick) => $"<color=#c6c6c6>{tick / 120:00}'{tick / 2 % 60:00}''</color>   ";

        private string FeedIcon(string name, string fallback = null)
        {
            var sprites = logger.spriteAsset;
            int index = string.IsNullOrEmpty(name) || sprites == null ? -1 : sprites.GetSpriteIndexFromName(name);
            if (index < 0 || !string.Equals(sprites.spriteCharacterTable[index].name, name, StringComparison.Ordinal))
                return EscapeLog(fallback ?? name);
            return $"<sprite name=\"{name}\">";
        }

        private void Log(int round, string message) => RichLog(round, EscapeLog(message));
        private void RichLog(int round, string message) =>
            messages.Add($"<color=#bcbcbc>[{round:00}]</color>  {message}");

        private void RefreshPlanHint()
        {
            // SettingDesc belongs to live play. A shop reservation is independent of a confirmed order.
            if (nextPlan == null)
                return;
            var pending = simulation.GetPendingNextRoundPlan(0);
            int round = simulation.NextRound;
            if (skipping || round == 0 || pending == null && !shopQueued)
            {
                if (nextPlan.gameObject.activeSelf)
                    nextPlan.gameObject.SetActive(false);
                return;
            }
            if (nextPlan.gameObject.activeSelf && pending == lastPlan && shopQueued == lastQueued && round == lastPlanRound)
                return;
            lastPlan = pending;
            lastQueued = shopQueued;
            lastPlanRound = round;
            string side = LegacyOpeningFpsPresentation.SideName(simulation.IsNextRoundDefense(0));
            string header = Localize($"第 {round} 回合 · {side}", $"Round {round} · {side}");
            string buy = pending == null ? "" : " · " + LegacyOpeningFpsRoundTacticsView.BuyPlanLabel(pending.BuyMode);
            string tactic = pending?.TacticId != null ? simulation.GetNextRoundTactic(0).Name :
                Localize("自动战术", "Auto tactic");
            string detail = shopQueued ? Localize("结算后打开商店", "Shop after the round") : "";
            if (pending != null)
                detail = tactic + (shopQueued ? " · " + detail : "");
            nextPlan.gameObject.SetActive(true);
            LegacyOpeningFpsPresentation.FitCaption(nextPlan, $"{header}{buy}\n{detail}", 21);
        }
        private void AdvancePlayers(float delta)
        {
            if (displayedFrame == null)
                return;
            float progress = elapsed / TickInterval;
            for (int side = 0; side < 2; side++)
                for (int slot = 0; slot < TeamSize; slot++)
                    tokens[side, slot].Advance(delta * rate, progress);
            if (selectedSlot >= 0)
                PositionFocus();
            if (displayedFrame.BombAction is { } action)
                PositionBombAction(action);
        }

        private void Render(LegacyFpsMatchFrame frame) => RenderFrame(frame, null);

        private void RenderFrame(LegacyFpsMatchFrame frame, LegacyFpsMatchFrame previous)
        {
            // A seek or a fresh round has no visual continuity with the previous frame.
            bool reset = previous == null || previous.Round != frame.Round || displayedFrame?.Round != frame.Round;
            bool moving = !reset && frame.RoundTick > 1 && frame.LastRound?.Round != frame.Round;
            if (landingMarker != null)
                landingMarker.gameObject.SetActive(false);
            int seconds = frame.RoundTicksRemaining * 115 / LegacyFpsMatchSimulation.RoundDurationTicks;
            int scoreboard = frame.BombPlanted
                ? frame.TicksRemaining * 40 / LegacyFpsMatchSimulation.BombDurationTicks : seconds;
            mainClock.text = $"{scoreboard / 60:00}'{scoreboard % 60:00}''";
            playbackClock.text = IsReplay
                ? Localize($"{frame.Round}局 ", $"R{frame.Round} ") + $"{seconds / 60:00}:{seconds % 60:00}"
                : $"{seconds / 60:00}:{seconds % 60:00}";
            if (clip != null)
                LegacyOpeningFpsPresentation.FitCaption(playbackClock,
                    Localize($"回看第 {frame.Round} 回合", $"Replay R{frame.Round}") + $"\n{EventClock(frame.RoundTick)}", 16);
            else if (IsReplay)
            {
                if (seekRound == 0 && !replayFailed)
                    nextRound.interactable = !frame.WinnerSide.HasValue;
            }
            else
            {
                tacticButton.interactable = !skipping && tacticsPanel == null && roundReview == null && simulation.CanSetNextRoundPlan;
                RefreshPlanHint();
            }
            scores[0].text = frame.FirstScore.ToString();
            scores[1].text = frame.SecondScore.ToString();
            roundMessage.transform.parent.gameObject.SetActive(frame.LastRound?.Round == frame.Round);
            roundMessage.text = frame.LastRound == null ? "" :
                LegacyOpeningFpsPresentation.SideName((frame.LastRound.WinnerSide == 0) == frame.LastRound.FirstOnDefense) + Localize(" 胜利!", " wins!");
            for (int side = 0; side < 2; side++)
            {
                bool defense = side == 0 ? frame.FirstOnDefense : !frame.FirstOnDefense;
                sides[side].text = LegacyOpeningFpsPresentation.SideName(defense);
                teamHeaders[side].color = defense ? Defense : Attack;
                if (clip != null)
                    clipFights[side].targetGraphic.color = teamHeaders[side].color;
            }
            bool bombActive = frame.BombPlanted && (frame.LastRound?.Round != frame.Round ||
                frame.LastRound.Reason is not (LegacyFpsRoundReason.BombDefused or LegacyFpsRoundReason.BombExploded));
            bombOnMap.gameObject.SetActive(bombActive);
            bombOnScoreboard.gameObject.SetActive(bombActive);
            if (bombActive)
                Position(bombOnMap, frame.BombX, frame.BombY);
            foreach (var player in frame.Players)
            {
                bool defense = player.Side == 0 ? frame.FirstOnDefense : !frame.FirstOnDefense;
                rows[player.Side, player.Slot].Show(player, defense, frame.RoundReceipt(player.Side) != null);
                markers[player.Side, player.Slot].raycastTarget = player.IsAlive;
                var target = MapPosition(player.X, player.Y);
                var start = target;
                // CSPlayerMoveAndRender.TickMove travels one step per tick. After a slow frame
                // use the last two simulation samples so a turn never cuts through a wall.
                if (moving && player.IsAlive && !player.IsInCombat)
                {
                    var prior = previous.Players[player.Side * TeamSize + player.Slot];
                    start = MapPosition(prior.X, prior.Y);
                }
                tokens[player.Side, player.Slot].Show(player, defense, reset, start, target);
            }

            if (mapAnchor >= 0 && displayedFrame?.Round != frame.Round)
                mapAnchor = -1;
            displayedFrame = frame;
            RefreshFocus();
            bombAction.gameObject.SetActive(frame.BombAction.HasValue);
            if (frame.BombAction is { } action)
            {
                PositionBombAction(action);
                // InstallC4 and DefuseC4 show a full bar one tick before the action resolves.
                int duration = action.RequiredTicks - 1;
                bool planting = action.Kind == LegacyFpsBombActionKind.Plant;
                string label = planting ? Localize("安包", "Planting") : Localize("拆包", "Defusing");
                bombAction.text = $"{label} {action.CompletedTicks * 100 / duration}%";
                bombProgress.color = planting ? new Color32(223, 62, 66, 255) : new Color32(63, 221, 134, 255);
                bombProgress.rectTransform.localScale = new Vector3(action.CompletedTicks / (float)duration, 1, 1);
            }
        }

        private void PositionBombAction(LegacyFpsBombAction action)
        {
            var position = markers[action.Side, action.Slot].rectTransform.anchoredPosition;
            var limit = (map.rect.size - bombAction.rectTransform.rect.size) * .5f;
            bombAction.rectTransform.anchoredPosition = new Vector2(
                Mathf.Clamp(position.x, -limit.x, limit.x), Mathf.Clamp(position.y + 55f, -limit.y + 8f, limit.y));
        }

        private void Position(Image marker, int x, int y) => marker.rectTransform.anchoredPosition = MapPosition(x, y);

        private Vector2 MapPosition(int x, int y) =>
            new Vector2((x / (float)Battlefield.Width - .5f) * map.rect.width,
                (y / (float)Battlefield.Height - .5f) * map.rect.height);

        private static void OnPointer(Transform target, EventTriggerType type, Action action)
        {
            var trigger = target.GetComponent<EventTrigger>() ?? target.gameObject.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }

        // Closing a log can expose a roster item under the stationary pointer. uGUI sends
        // both Enter and Move on that change of target, even when the pointer delta is zero.
        private sealed class SpectatorHover : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler
        {
            internal LegacyOpeningFpsSpectatorView View;
            internal Action Enter, Exit;
            private bool deferred;

            public void OnPointerEnter(PointerEventData data)
            {
                deferred = View.waitForPointerMotion && !data.IsPointerMoving();
                if (deferred) return;
                View.waitForPointerMotion = false;
                Enter();
            }

            public void OnPointerMove(PointerEventData data)
            {
                if (!deferred || !data.IsPointerMoving()) return;
                deferred = View.waitForPointerMotion = false;
                Enter();
            }

            public void OnPointerExit(PointerEventData data)
            {
                if (!deferred) Exit();
                deferred = false;
            }
        }

        private void BindHover(Transform target, Action enter, Action exit)
        {
            var hover = target.gameObject.AddComponent<SpectatorHover>();
            hover.View = this;
            hover.Enter = enter;
            hover.Exit = exit;
        }

        private void BindFocus(Transform target, int side, int slot, bool isMarker = false)
        {
            BindHover(target, () =>
            {
                int index = side * TeamSize + slot;
                if (!CanFocusPlayer() || isMarker && mapAnchor == index)
                    return;
                if (!isMarker && pinnedSlot < 0)
                    rosterAnchor = index;
                FocusPlayer(side, slot);
            }, () =>
            {
                if (side != selectedSide || slot != selectedSlot)
                    return;
                // CSUIPlayerInfo.PlayerUnSeleted hides the detail, leaving the row and
                // map ring selected. A deliberate click still takes priority over hover.
                if (pinnedSlot < 0 && rosterAnchor >= 0)
                    FocusPlayer(rosterAnchor / TeamSize, rosterAnchor % TeamSize, onlyHighlight: true);
                else
                    FocusPlayer(pinnedSide, pinnedSlot);
            });
        }

        private void RefreshFocus()
        {
            bool visible = selectedSlot >= 0 && displayedFrame != null;
            selection.gameObject.SetActive(visible);
            if (visible)
                PositionFocus();
            focusName.gameObject.SetActive(visible && !highlightOnly);
            focusStats.gameObject.SetActive(visible && !highlightOnly);
            if (!visible || highlightOnly)
            {
                stackHint.gameObject.SetActive(false);
                return;
            }

            var player = displayedFrame.Players[selectedSide * TeamSize + selectedSlot];
            focusName.text = player.Nickname;
            string faction = (selectedSide == 0) == displayedFrame.FirstOnDefense ? "CT" : "T";
            focusStats.text = faction + " · " + (player.IsAlive
                ? Localize($"生命 {player.Health}  护甲 {player.Armor}", $"HP {player.Health}  Armor {player.Armor}")
                : Localize("已阵亡", "Dead"));
        }

        private void PositionFocus()
        {
            var position = markers[selectedSide, selectedSlot].rectTransform.anchoredPosition;
            selection.rectTransform.anchoredPosition = position;
            if (mapAnchor >= 0 && !Overlaps(mapAnchor, pinnedSide * TeamSize + pinnedSlot))
                mapAnchor = -1;
            if (highlightOnly)
                return;
            // Leave the area above the token free for the C4 progress indicator.
            var limit = (map.rect.width - focusName.rectTransform.rect.width) * .5f;
            float x = Mathf.Clamp(position.x, -limit, limit);
            float y = position.y < 96 - map.rect.height * .5f ? position.y + 100 : position.y - 33;
            focusName.rectTransform.anchoredPosition = new Vector2(x, y);
            focusStats.rectTransform.anchoredPosition = new Vector2(x, y - 24);
            int current = selectedSide * TeamSize + selectedSlot;
            bool pinned = mapAnchor >= 0 && selectedSide == pinnedSide && selectedSlot == pinnedSlot;
            bool more = pinned && NextUnder(mapAnchor, current) >= 0;
            bool following = rosterAnchor == current && pinnedSlot < 0;
            stackHint.gameObject.SetActive(following || pinned && (more || current != mapAnchor));
            if (stackHint.gameObject.activeSelf)
            {
                stackHint.rectTransform.anchoredPosition = new Vector2(x, y - 47);
                stackHint.text = following ? Localize("移开继续跟看 · 点击固定", "Hover to follow · Click to pin")
                    : more ? Localize("再点原位置切换选手", "Click again to cycle players")
                    : Localize("再点原位置取消固定", "Click again to unpin");
            }
        }

        private string[] ReceiptNames(int side) =>
            (side == 0 ? input.First : input.Second).Select(player => player.Nickname).ToArray();

        private void OpenReceipt(int side, int slot)
        {
            if (!CanFocusPlayer() || seekRound != 0 || displayedFrame?.RoundReceipt(side) is not { } receipt)
                return;
            bool resume = !paused;
            receiptOpen = true;
            SetPaused(true);
            LegacyOpeningFpsBuyWeaponView.ShowReceipt(root.transform, receipt, ReceiptNames(side), slot, null, _ =>
            {
                receiptOpen = false;
                if (resume)
                    SetPaused(false);
            });
        }

        private bool CanFocusPlayer() => !receiptOpen && !skipping && !replayFailed && historyPanel == null &&
            tacticsPanel == null && roundReview == null && finishTransition == null;

        // Markers are drawn in roster order. Walk down the stack without changing raycast order.
        private bool Overlaps(int anchor, int index)
        {
            var top = markers[anchor / TeamSize, anchor % TeamSize];
            var other = markers[index / TeamSize, index % TeamSize];
            return top.raycastTarget && other.raycastTarget &&
                (top.rectTransform.anchoredPosition - other.rectTransform.anchoredPosition).sqrMagnitude <
                    top.rectTransform.rect.width * top.rectTransform.rect.width;
        }

        private int NextUnder(int anchor, int current)
        {
            for (int i = current - 1; i >= 0; i--)
                if (Overlaps(anchor, i))
                    return i;
            return -1;
        }

        private void PickMarker(int side, int slot)
        {
            if (!CanFocusPlayer())
                return;
            int anchor = side * TeamSize + slot;
            int current = pinnedSide * TeamSize + pinnedSlot;
            if (!markers[side, slot].raycastTarget)
                return;
            if (anchor == mapAnchor && current >= 0 && Overlaps(anchor, current))
            {
                int next = NextUnder(anchor, current);
                if (next < 0)
                {
                    SelectPlayer(pinnedSide, pinnedSlot);
                    return;
                }
                side = next / TeamSize;
                slot = next % TeamSize;
            }
            SelectPlayer(side, slot, anchor);
        }

        private void SelectPlayer(int side, int slot, int anchor = -1)
        {
            if (!CanFocusPlayer())
                return;
            waitForPointerMotion = false;
            if (landingMarker != null)
                landingMarker.gameObject.SetActive(false);
            bool release = pinnedSide == side && pinnedSlot == slot;
            mapAnchor = release ? -1 : anchor;
            lastWatchedKill = null;
            pinnedSide = release ? -1 : side;
            pinnedSlot = release ? -1 : slot;
            RefreshClipPin();
            FocusPlayer(pinnedSide, pinnedSlot);
        }

        private void FocusPlayer(int side, int slot, bool onlyHighlight = false)
        {
            if (pinnedSlot >= 0 || slot < 0)
                rosterAnchor = -1;
            highlightOnly = onlyHighlight;
            selectedSide = side;
            selectedSlot = slot;
            RefreshFocus();
            for (int team = 0; team < 2; team++)
                for (int i = 0; i < TeamSize; i++)
                {
                    bool focus = team == side && i == slot;
                    rows[team, i].Select(focus);
                    tokens[team, i].Dim(!focus && slot >= 0 && !highlightOnly);
                }
        }

        internal void Dispose()
        {
            instantReplay?.Dispose();
            prepareRound = null;
            CloseRoundBackground();
            audio.Stop();
            mapEffects.Dispose();
            root.SetActive(false);
            UnityEngine.Object.Destroy(root);
        }

        private void CloseRoundBackground()
        {
            roundBackground?.Dispose();
            roundBackground = null;
        }

        private static Sprite FpsSprite(string name)
        {
            atlas ??= Resources.LoadAll<Sprite>("UI/fps").ToDictionary(sprite => sprite.name);
            return atlas[name];
        }

        internal static RectTransform CreateBattlefield(Transform hud, string texturePath)
        {
            var background = Overlay("Scene Background", hud);
            background.color = new Color32(35, 35, 35, 255);
            background.transform.SetAsFirstSibling();

            var sheet = Overlay("Battlefield", hud);
            var map = sheet.rectTransform;
            map.anchorMin = map.anchorMax = new Vector2(.5f, .5f);
            // CSGame uses a 40-unit quad and a 23.1-unit orthographic camera at (19.5, 2.7).
            float originalScale = 1080f / (2f * 23.1f);
            map.anchoredPosition = new Vector2(-19.5f, -2.7f) * originalScale;
            map.sizeDelta = Vector2.one * (40f * originalScale);
            sheet.sprite = Resources.Load<Sprite>(texturePath);
            sheet.preserveAspect = true;
            sheet.raycastTarget = false;
            map.SetSiblingIndex(1);
            return map;
        }
        private static Image Overlay(string name, Transform parent)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.gameObject.layer = parent.gameObject.layer;
            image.transform.SetParent(parent, false);
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
            return image;
        }

        private static Image Token(string name, Transform parent, Vector2 size)
        {
            var image = Overlay(name, parent);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(.5f, .5f);
            image.rectTransform.sizeDelta = size;
            image.raycastTarget = false;
            image.preserveAspect = true;
            return image;
        }

        // CSGame/Player is scaled to 0.7 and CT/T to 10. The original atlas uses 100 pixels per unit.
        // Keep the clickable area upright and separate from the rotating artwork and line of sight.
        private sealed class PlayerToken
        {
            private const float Scale = .7f * 10 * 1080 / (2 * 23.1f);
            private const float LightAlpha = 200f / 255;
            private const int DeadTime = 200;
            private static readonly AnimationCurve Combat = new AnimationCurve(
                new Keyframe(0, 0, .4f, .4f), new Keyframe(.5f, .2f, 0, 0), new Keyframe(1, 0, -.4f, -.4f));
            private readonly RectTransform anchor;
            private readonly Image shadow, facing, body;
            private Vector2 moveFrom, mapPosition;
            private bool alive, aimed, fighting;
            private float angle, target, turnSpeed, combatTime;
            private int deadFrames;
            internal readonly Image Number;
            private float opacity = 1;
            private Color tint = Color.white;

            internal static float Diameter => 1.01f * .25f * Scale;

            internal PlayerToken(Transform anchor, Image digit, bool hasDirection)
            {
                this.anchor = (RectTransform)anchor;
                if (hasDirection)
                {
                    facing = Token("Facing", anchor, Vector2.one * (.83f * .5f * Scale));
                    facing.sprite = FpsSprite("fps_player_view");
                    facing.color = new Color(1, 1, 1, LightAlpha);
                    facing.gameObject.SetActive(false);
                }
                shadow = Token("Shadow", anchor, Vector2.one * (1.01f * .2f * Scale));
                shadow.sprite = FpsSprite("fps_player_shadow");
                shadow.rectTransform.anchoredPosition = new Vector2(.02f, -.03f) * Scale;
                body = Token("Body", anchor, Vector2.one * Diameter);
                Number = digit;
                Number.name = "Number";
                Number.transform.SetParent(anchor, false);
            }

            internal void Show(LegacyFpsPlayerFrame player, bool defense, bool reset, Vector2 start, Vector2 destination)
            {
                anchor.anchoredPosition = moveFrom = start;
                mapPosition = destination;
                alive = player.IsAlive;
                if (alive || reset)
                    deadFrames = 0;
                shadow.gameObject.SetActive(alive);
                Number.gameObject.SetActive(alive);
                body.gameObject.SetActive(deadFrames <= DeadTime);
                fighting = player.IsInCombat && alive;
                if (reset || !fighting)
                    combatTime = 0;

                var direction = player.DisplayFacing;
                bool visible = facing != null && alive && direction != Vector2.zero;
                if (facing != null)
                    facing.gameObject.SetActive(visible);
                float next = visible ? Vector2.SignedAngle(Vector2.up, direction) : 0;
                if (reset || !aimed || !visible)
                    angle = next;
                target = next;
                turnSpeed = Mathf.Abs(Mathf.DeltaAngle(angle, target)) * 5f / TickInterval;
                aimed = visible;
                ApplyHeading();

                body.sprite = FpsSprite(alive ? (defense ? "fps_player_ct" : "fps_player_t") : "fps_player_dead");
                body.rectTransform.sizeDelta = alive ? Vector2.one * Diameter : new Vector2(.8f, .9f) * (.5f * Scale);
                tint = alive ? Color.white : defense ? new Color(0, .04827571f, 1) : new Color(1, .5808823f, .5808823f);
                tint.a = opacity;
                body.color = tint;
            }

            private void ApplyHeading()
            {
                var rotation = Quaternion.Euler(0, 0, angle);
                if (aimed)
                {
                    facing.rectTransform.localRotation = rotation;
                    facing.rectTransform.anchoredPosition = rotation * Vector3.up * (.311f * Scale);
                }
                body.rectTransform.localRotation = rotation;
            }

            internal void Advance(float seconds, float progress)
            {
                // CSPlayerRender counts displayed frames, not combat ticks or playback speed.
                if (!alive)
                {
                    if (deadFrames <= DeadTime && ++deadFrames > DeadTime)
                        body.gameObject.SetActive(false);
                    return;
                }
                if (aimed && angle != target)
                {
                    angle = Mathf.MoveTowardsAngle(angle, target, turnSpeed * seconds);
                    ApplyHeading();
                }
                if (fighting)
                {
                    // playerCombat1 animates the CT/T parent, before the 10x sprite scale.
                    combatTime = Mathf.Repeat(combatTime + seconds, 1f);
                    anchor.anchoredPosition = mapPosition + Vector2.right * (Combat.Evaluate(combatTime) * (Scale / 10f));
                }
                else if (moveFrom != mapPosition)
                    anchor.anchoredPosition = Vector2.Lerp(moveFrom, mapPosition, progress);
            }

            internal void Dim(bool dim)
            {
                opacity = dim ? .7f : 1;
                tint.a = opacity;
                body.color = tint;
                if (facing != null)
                    facing.color = new Color(1, 1, 1, opacity * LightAlpha);
            }
        }

        private sealed class SkillStrip
        {
            private readonly LegacyFpsStarter starter;
            private readonly (Image On, Image Off)[] icons;
            private readonly Image tip;
            private readonly Text label, pageLabel;
            private int offset, hovered = -1;
            private bool? active;

            internal SkillStrip(LegacyOpeningFpsSpectatorView view, RectTransform row, LegacyFpsStarter starter)
            {
                this.starter = starter;
                var strip = row.Find("Skills") ?? row.Find("Skill");
                strip.gameObject.SetActive(true);
                var template = strip.Find("SkillEffect");
                // Keep the original 28px cells below the HP bar, clear of the weapon.
                int count = Math.Max(1, starter.SkillIds.Count);
                icons = new (Image, Image)[count > 7 ? 5 : count];
                // Clone the untouched template before adding per-slot buttons and tooltips.
                var cells = new Transform[icons.Length];
                cells[0] = template;
                for (int i = 1; i < cells.Length; i++)
                    cells[i] = UnityEngine.Object.Instantiate(template, strip, false);
                for (int i = 0; i < icons.Length; i++)
                {
                    int index = i;
                    var cell = cells[i];
                    cell.gameObject.SetActive(true);
                    var on = cell.Find("enable").GetComponent<Image>();
                    var off = cell.Find("disable").GetComponent<Image>();
                    on.raycastTarget = off.raycastTarget = true;
                    icons[i] = (on, off);
                    view.BindHover(cell, () =>
                    {
                        if (!view.CanFocusPlayer())
                            return;
                        hovered = index;
                        RefreshTip();
                    }, () =>
                    {
                        if (hovered == index)
                            HideTip();
                    });
                    var button = cell.gameObject.AddComponent<Button>();
                    button.transition = Selectable.Transition.None;
                    button.onClick.AddListener(row.GetComponent<Button>().onClick.Invoke);
                }
                if (count > icons.Length)
                {
                    var next = view.HistoryButton(strip, "Next Skills", "", 0, 0, () =>
                    {
                        if (!view.CanFocusPlayer())
                            return;
                        offset = offset + icons.Length >= count ? 0 : offset + icons.Length;
                        RefreshPage();
                    }, 58, 32);
                    var layout = next.gameObject.AddComponent<LayoutElement>();
                    layout.preferredWidth = 58;
                    layout.preferredHeight = 32;
                    pageLabel = next.GetComponentInChildren<Text>(true);
                }
                tip = Overlay("Skill Detail", row);
                tip.raycastTarget = false;
                tip.color = new Color32(22, 30, 43, 248);
                tip.rectTransform.anchorMin = tip.rectTransform.anchorMax = new Vector2(0, .5f);
                tip.rectTransform.anchoredPosition = new Vector2(439, 0);
                tip.rectTransform.sizeDelta = new Vector2(356, 76);
                label = view.HistoryText(tip.transform, "Text", "", 0, 0, 348, 72, 19);
                RefreshPage();
            }

            private void RefreshPage()
            {
                HideTip();
                int count = starter.SkillIds.Count;
                if (pageLabel != null)
                    pageLabel.text = $"{offset / icons.Length + 1}/{(count + icons.Length - 1) / icons.Length} ›";
                for (int i = 0; i < icons.Length; i++)
                {
                    var (on, off) = icons[i];
                    bool visible = count == 0 || offset + i < count;
                    on.transform.parent.gameObject.SetActive(visible);
                    if (visible)
                        on.sprite = off.sprite = FpsSprite(count == 0 ? "icon_ak" :
                            LegacyOpeningFpsResearch.SkillIcon(starter.SkillIds[offset + i]));
                }
            }

            internal void Show(bool enabled)
            {
                if (active == enabled)
                    return;
                active = enabled;
                foreach (var (on, off) in icons)
                {
                    on.gameObject.SetActive(enabled);
                    off.gameObject.SetActive(!enabled);
                }
                if (hovered >= 0)
                    RefreshTip();
            }

            private void HideTip()
            {
                hovered = -1;
                tip.gameObject.SetActive(false);
            }

            private void RefreshTip()
            {
                string title = Localize("录像仅记录合计", "Replay total only");
                if (starter.SkillIds.Count > 0)
                {
                    int id = starter.SkillIds[offset + hovered];
                    int level = LegacyOpeningFpsResearch.SkillLevel(id);
                    title = LegacyOpeningFpsResearch.SkillName(id) + Localize($" · {level} 星", $" · Tier {level}");
                }
                string amount = (starter.Ak47CriticalBonus * 100).ToString("0.##", CultureInfo.InvariantCulture);
                string state = active == true ? Localize("生效中", "Active") : Localize("未生效", "Inactive");
                string unit = amount == "1" ? "percentage point" : "percentage points";
                label.text = title + "\n" + Localize($"AK47 爆头加成合计 · {state}\n+{amount} 个百分点",
                    $"Total AK47 headshot bonus · {state}\n+{amount} {unit}");
                tip.gameObject.SetActive(true);
            }
        }

        private sealed class RosterRow
        {
            internal SkillStrip Skills;
            private readonly RectTransform health, armor, gear;
            private readonly GameObject dead, selected;
            private readonly Text money, roundSpend, kills, assists, deaths;
            private readonly Image[] accents;
            private readonly Image wallet, primaryWeapon, secondaryWeapon, protection, gearTip;
            private readonly GameObject receiptTarget;
            private bool walletHovered;
            private readonly Image[] items = new Image[6];
            private readonly Text gearLabel;
            private LegacyFpsPlayerFrame current;

            internal RosterRow(LegacyOpeningFpsSpectatorView view, RectTransform root, string nickname, string figure, string customFigure,
                Action select, Action openReceipt = null)
            {
                root.Find("head").GetComponent<LegacyRosterFaceView>().Show(figure, customFigure);
                // The original name rect is only 154 wide. Use the empty space before
                // the weapon and keep a single line above the armor bar on both teams.
                var name = LegacyOpeningFpsPresentation.Label(root, "txt_name");
                var rect = name.rectTransform;
                rect.offsetMax += new Vector2(68, 0);
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 24);
                name.supportRichText = false;
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 12;
                name.resizeTextMaxSize = name.fontSize;
                name.text = nickname;
                health = (RectTransform)root.Find("hp/img_hp");
                dead = root.Find("Dead").gameObject;
                foreach (var graphic in dead.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                selected = root.Find("selected").gameObject;
                selected.GetComponent<Image>().raycastTarget = false;
                money = LegacyOpeningFpsPresentation.Label(root, "stat/M/txt_money");
                roundSpend = LegacyOpeningFpsPresentation.Label(root, "stat/M/txt_moneySpend");
                armor = (RectTransform)root.Find("armor/img_hp");
                gear = (RectTransform)root.Find("gear");
                primaryWeapon = root.Find("img_weapon").GetComponent<Image>();
                secondaryWeapon = gear.Find("img_secondGun").GetComponent<Image>();
                protection = gear.Find("img_gear1").GetComponent<Image>();
                // CSUIPlayerInfo._gearIcon shares six slots between the kit and individual grenades.
                for (int i = 0; i < items.Length; i++)
                {
                    items[i] = gear.Find($"img_gear1 ({i + 2})").GetComponent<Image>();
                    items[i].preserveAspect = true;
                }
                var area = gear.GetComponent<Image>();
                area.color = Color.clear;
                area.enabled = area.raycastTarget = true;
                var gearButton = gear.gameObject.AddComponent<Button>();
                gearButton.transition = Selectable.Transition.None;
                gearButton.targetGraphic = area;
                gearButton.onClick.AddListener(() => select());
                gearTip = Overlay("Gear Detail", root);
                gearTip.raycastTarget = false;
                gearTip.color = new Color32(22, 30, 43, 248);
                gearTip.rectTransform.anchorMin = gearTip.rectTransform.anchorMax = new Vector2(0, .5f);
                gearTip.rectTransform.anchoredPosition = new Vector2(290, 0);
                gearTip.rectTransform.sizeDelta = new Vector2(348, 76);
                gearLabel = view.HistoryText(gearTip.transform, "Text", "", 0, 0, 340, 72, 18);
                gearTip.gameObject.SetActive(false);
                view.BindHover(gear, () =>
                {
                    if (!view.CanFocusPlayer() || current == null || !current.IsAlive)
                        return;
                    gearTip.gameObject.SetActive(true);
                    RefreshGearTip();
                }, () => gearTip.gameObject.SetActive(false));
                kills = LegacyOpeningFpsPresentation.Label(root, "stat/K/txt_kill");
                assists = LegacyOpeningFpsPresentation.Label(root, "stat/A/txt_assist");
                deaths = LegacyOpeningFpsPresentation.Label(root, "stat/D/txt_dead");
                accents = new[] { root.GetComponent<Image>(), root.Find("img_hp_border").GetComponent<Image>(),
                    root.Find("img_icon").GetComponent<Image>() };
                wallet = root.Find("stat/M").GetComponent<Image>();
                if (openReceipt != null)
                {
                    roundSpend.resizeTextMinSize = 13;
                    roundSpend.resizeTextMaxSize = Math.Max(16, roundSpend.fontSize);
                    roundSpend.resizeTextForBestFit = true;
                    var target = Overlay("View purchases", wallet.transform);
                    target.color = Color.clear;
                    target.raycastTarget = true;
                    receiptTarget = target.gameObject;
                    var button = receiptTarget.AddComponent<Button>();
                    button.targetGraphic = target;
                    button.transition = Selectable.Transition.None;
                    button.onClick.AddListener(openReceipt.Invoke);
                    view.BindHover(target.transform, () =>
                    {
                        walletHovered = view.CanFocusPlayer();
                        RefreshSpend();
                    }, () =>
                    {
                        walletHovered = false;
                        RefreshSpend();
                    });
                    receiptTarget.SetActive(false);
                }
                foreach (string unsupported in new[] { "Skills", "Skill" })
                    root.Find(unsupported)?.gameObject.SetActive(false);
                var hitArea = root.GetComponent<Button>() ?? root.gameObject.AddComponent<Button>();
                hitArea.targetGraphic = accents[0];
                accents[0].raycastTarget = true;
                hitArea.transition = Selectable.Transition.None;
                hitArea.onClick.AddListener(() => select());
            }

            internal void Select(bool value) => selected.SetActive(value);

            private void RefreshSpend()
            {
                if (current != null)
                    roundSpend.text = walletHovered ? Localize("查看采购", "Orders") :
                        "-$" + current.RoundSpend.ToString(CultureInfo.InvariantCulture);
            }

            internal void Show(LegacyFpsPlayerFrame player, bool defense, bool showReceipt = false)
            {
                Skills?.Show(player.IsAlive && player.PrimaryWeapon == "AK47");
                Color color = defense ? new Color32(50, 52, 143, 77) : new Color32(143, 50, 87, 77);
                foreach (var accent in accents)
                    accent.color = color;
                wallet.color = defense ? new Color32(50, 71, 143, 77) : new Color32(143, 50, 71, 77);
                health.localScale = new Vector3(player.Health / 100f, 1, 1);
                armor.localScale = new Vector3(player.Armor / 100f, 1, 1);
                dead.SetActive(!player.IsAlive);
                gear.gameObject.SetActive(player.IsAlive);
                SetGear(primaryWeapon, player.IsAlive ? player.PrimaryWeapon : "", nativeSize: true);
                SetGear(secondaryWeapon, player.SecondaryWeapon);
                SetGear(protection, player.Armor > 0 ? (player.HasHelmet ? "KevlarVestHelmet" : "KevlarVest") : "");
                current = player;
                int used = 0;
                if (player.HasDefuseKit)
                    SetGear(items[used++], "DefuseKit");
                for (int i = 0; i < player.Flashbangs; i++)
                    SetGear(items[used++], "Flashbang");
                if (player.HasGrenade)
                    SetGear(items[used++], "HighExplosiveGrenade");
                if (player.HasSmoke)
                    SetGear(items[used++], "SmokeGrenade");
                while (used < items.Length)
                    SetGear(items[used++], "");
                if (!player.IsAlive)
                    gearTip.gameObject.SetActive(false);
                else if (gearTip.gameObject.activeSelf)
                    RefreshGearTip();
                money.text = "$" + player.Money.ToString(CultureInfo.InvariantCulture);
                if (receiptTarget != null)
                {
                    receiptTarget.SetActive(showReceipt);
                    walletHovered &= showReceipt;
                }
                RefreshSpend();
                kills.text = player.Kills.ToString();
                assists.text = player.Assists.ToString();
                deaths.text = player.Deaths.ToString();
            }

            private void RefreshGearTip()
            {
                string value = "$" + current.EquipmentValue.ToString(CultureInfo.InvariantCulture);
                string kit = current.HasDefuseKit ? Localize("有拆弹器", "Defuse kit") : Localize("无拆弹器", "No defuse kit");
                int he = current.HasGrenade ? 1 : 0;
                int smoke = current.HasSmoke ? 1 : 0;
                gearLabel.text = Localize(
                    $"装备价值 {value}   {kit}\n闪光弹 ×{current.Flashbangs}   高爆手雷 ×{he}   烟雾弹 ×{smoke}",
                    $"Gear value {value}   {kit}\nFlashbang ×{current.Flashbangs}   HE ×{he}   Smoke ×{smoke}");
            }

            private static void SetGear(Image image, string sprite, bool nativeSize = false)
            {
                var value = string.IsNullOrEmpty(sprite) ? null : FpsSprite(sprite);
                image.gameObject.SetActive(value != null);
                if (image.sprite == value)
                    return;
                image.sprite = value;
                if (value != null && nativeSize)
                    image.SetNativeSize();
            }
        }
    }
}
