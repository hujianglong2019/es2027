using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.IO;
using ESportsClub.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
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
        private LegacyOpeningFpsReplayPlayback playback;
        private readonly GameObject root;
        private readonly LegacyOpeningFpsSpectatorAudio audio;
        private readonly LegacyOpeningFpsMapEffects mapEffects;
        private readonly Text[] scores = new Text[2], sides = new Text[2];
        private readonly Graphic[] teamHeaders = new Graphic[2];
        private readonly RosterRow[,] rows = new RosterRow[2, TeamSize];
        private readonly Image[,] markers = new Image[2, TeamSize];
        private readonly Text mainClock, playbackClock, speedLabel, roundMessage, bombAction;
        private readonly Image bombOnScoreboard, bombOnMap;
        private readonly RectTransform map;
        private readonly Button play, speed, finish, tacticButton, previousRound, nextRound;
        private readonly ScrollRect scroll;
        private readonly TMP_Text logger;
        private readonly Queue<string> messages = new();
        private readonly string[] teamNames = new string[2];
        private readonly Action<LegacyFpsMatchFrame> completed;
        private readonly Action close;
        private LegacyOpeningMobaFinishView finishTransition;
        private LegacyFpsMatchFrame settled;
        private float elapsed, finishElapsed;
        private int rate = 1, selectedSide = -1, selectedSlot = -1, lastReportedRound, seekRound;
        private bool paused, skipping, replayFailed;
        private int lastPresentationRound;
        private LegacyOpeningFpsRoundTacticsView tacticsPanel;
        private LegacyOpeningFpsRoundReviewView roundReview;
        private LegacyFpsMatchFrame pendingRoundReview;
        private LegacyOpeningFpsRoundBackground roundBackground;
        private readonly Action<LegacyFpsMatchFrame> openRoundReview;

        private bool IsReplay => archive != null;
        private LegacyFpsBattlefield Battlefield => IsReplay ? playback.Battlefield : simulation.Battlefield;
        private LegacyFpsMatchFrame CaptureFrame() => IsReplay ? playback.Capture() : simulation.Capture();

        internal LegacyOpeningFpsSpectatorView(Transform parent, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture,
            IReadOnlyList<LegacyOpeningLeague.LeagueMember> first, IReadOnlyList<LegacyOpeningLeague.LeagueMember> second,
            int seed, int mapId, Action<LegacyFpsMatchFrame> completed, Action close,
            LegacyOpeningFpsMatchResult archive = null, bool configureOpeningRound = false, bool? firstOnDefense = null)
        {
            this.completed = completed;
            this.close = close;
            this.archive = archive;
            input = IsReplay ? archive.Replay.Input :
                new LegacyFpsMatchInput(seed, Starters(first), Starters(second), mapId: mapId,
                    tacticRatings: league.FpsMatchTacticRatings(fixture, mapId),
                    firstOnDefense: firstOnDefense ?? true, includesKnifeRound: firstOnDefense.HasValue,
                    rules: LegacyFpsRulesVersion.V4);
            if (IsReplay)
                playback = archive.Replay.CreatePlayback(archive.PlayerRounds, archive.OpponentRounds);
            else
                simulation = new LegacyFpsMatchSimulation(input);
            root = LegacyOpeningFpsPresentation.Load("fps_spectator", parent);
            root.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            root.name = IsReplay ? "FPS Replay" : "FPS Spectator";
            var hud = root.transform;
            audio = new LegacyOpeningFpsSpectatorAudio(hud);
            var background = Overlay("Scene Background", hud);
            background.color = new Color32(35, 35, 35, 255);
            background.transform.SetAsFirstSibling();

            var sheet = Overlay("Battlefield", hud);
            map = sheet.rectTransform;
            map.anchorMin = map.anchorMax = new Vector2(.5f, .5f);
            // CSGame uses a 40-unit quad and a 23.1-unit orthographic camera at (19.5, 2.7).
            float originalScale = 1080f / (2f * 23.1f);
            map.anchoredPosition = new Vector2(-19.5f, -2.7f) * originalScale;
            map.sizeDelta = Vector2.one * (40f * originalScale);
            sheet.sprite = Resources.Load<Sprite>(Battlefield.TextureResourcePath);
            sheet.preserveAspect = true;
            sheet.raycastTarget = false;
            map.SetSiblingIndex(1);
            mapEffects = new LegacyOpeningFpsMapEffects(map, Battlefield);
            bombOnMap = Token("C4", map, new Vector2(20, 20));
            var score = hud.Find("GameScoreBoard");
            bombOnScoreboard = score.Find("bomb").GetComponent<Image>();
            bombOnMap.sprite = bombOnScoreboard.sprite;
            mainClock = LegacyOpeningFpsPresentation.Label(score, "txt_roundTime");
            bombAction = new GameObject("FPS Bomb Action", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            bombAction.transform.SetParent(map, false);
            bombAction.rectTransform.anchorMin = bombAction.rectTransform.anchorMax = new Vector2(.5f, .5f);
            bombAction.rectTransform.sizeDelta = new Vector2(144f, 24f);
            bombAction.font = mainClock.font;
            bombAction.fontSize = 18;
            bombAction.alignment = TextAnchor.MiddleCenter;
            bombAction.color = Color.white;
            bombAction.raycastTarget = false;
            var outline = bombAction.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(1f, -1f);

            var headerBars = Enumerable.Range(0, hud.childCount).Select(hud.GetChild)
                .Where(item => item.name == "TeamSwitch")
                .OrderByDescending(item => ((RectTransform)item).anchoredPosition.y).ToArray();

            var firstTeam = IsReplay ? null : league.GetMatchTeam(fixture.Team1Id);
            var secondTeam = IsReplay ? null : league.GetMatchTeam(fixture.Team2Id);
            var liveTeams = new[] { firstTeam, secondTeam };
            var liveMembers = new[] { first, second };
            for (int side = 0; side < 2; side++)
            {
                int teamSide = side;
                int teamNumber = side + 1;
                var snapshot = IsReplay ? (side == 0 ? archive.Replay.FirstTeam : archive.Replay.SecondTeam) : null;
                teamNames[side] = IsReplay ? snapshot.Name : liveTeams[side].Name;
                string figure = IsReplay ? snapshot.BadgeFigure : liveTeams[side].BadgeFigure;
                score.Find($"clubicon{teamNumber}").GetComponent<LegacyClubBadgeView>().ShowFigure(figure, league.IdentityEditConfig.Colors);
                LegacyOpeningFpsPresentation.Label(score, $"txt_team{teamNumber}").text = teamNames[side];
                scores[side] = LegacyOpeningFpsPresentation.Label(score, $"txt_team{teamNumber}Score");
                sides[side] = LegacyOpeningFpsPresentation.Label(score, $"txt_team{teamNumber}Side");
                var teamHeader = headerBars[side].Find($"Bth_Team{teamNumber}").GetComponent<Button>();
                teamHeaders[side] = teamHeader.targetGraphic;
                LegacyOpeningFpsPresentation.Label(teamHeader.transform, "Text").text = teamNames[side];

                var template = (RectTransform)hud.Find(side == 0 ? "PlayerInfo" : "PlayerInfo2");
                template.gameObject.SetActive(false);
                for (int slot = 0; slot < TeamSize; slot++)
                {
                    int playerSlot = slot;
                    var row = UnityEngine.Object.Instantiate(template, hud, false);
                    row.name = $"Player {teamNumber}-{slot + 1}";
                    row.anchoredPosition = template.anchoredPosition - Vector2.up * (slot * (template.rect.height + 5));
                    if (IsReplay)
                    {
                        var portrait = snapshot.Portraits[slot];
                        var starter = (side == 0 ? input.First : input.Second)[slot];
                        rows[side, slot] = new RosterRow(row, starter.Nickname, portrait.Figure, portrait.CustomFigure,
                            () => SelectPlayer(teamSide, playerSlot));
                    }
                    else
                    {
                        var person = liveMembers[side][slot].Draft.PlayerIdentity;
                        rows[side, slot] = new RosterRow(row, person.Nickname, person.Figure, person.CustomFigure,
                            () => SelectPlayer(teamSide, playerSlot));
                    }
                    row.gameObject.SetActive(true);
                    markers[side, slot] = Token(row.name, map, new Vector2(25, 25));
                    var number = new GameObject("Number", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                    number.gameObject.layer = markers[side, slot].gameObject.layer;
                    number.transform.SetParent(markers[side, slot].transform, false);
                    number.font = mainClock.font;
                    number.fontSize = 14;
                    number.alignment = TextAnchor.MiddleCenter;
                    number.raycastTarget = false;
                    number.rectTransform.sizeDelta = new Vector2(25, 25);
                    number.text = (slot + 1).ToString();
                }
            }

            var controller = hud.Find("GameController");
            play = controller.Find("Btn_Play").GetComponent<Button>();
            speed = controller.Find("Btn_PlaySpeed").GetComponent<Button>();
            speedLabel = LegacyOpeningFpsPresentation.Label(speed.transform, "Text");
            playbackClock = LegacyOpeningFpsPresentation.Label(controller, "txt_timer");
            finish = hud.Find("Btn_Finish").GetComponent<Button>();
            roundMessage = LegacyOpeningFpsPresentation.Label(hud, "Tip/Tips/Panel/Text");
            var log = hud.Find("GameLogger/Scroll View");
            scroll = log.GetComponent<ScrollRect>();
            logger = log.Find("Viewport/Content/TextMeshPro Text").GetComponent<TMP_Text>();
            logger.richText = false;
            play.onClick.AddListener(() =>
            {
                if (IsReplay && CaptureFrame().WinnerSide.HasValue)
                    SeekReplay(1, rewind: true, resume: true);
                else
                    SetPaused(!paused);
            });
            speed.onClick.AddListener(() =>
            {
                rate = rate % 4 + 1;
                speedLabel.text = $"X{rate}";
                if (rate != 1)
                {
                    audio.Stop();
                    mapEffects.Clear();
                }
            });
            tacticButton = hud.Find("Btn_Setting").GetComponent<Button>();
            tacticButton.gameObject.SetActive(!IsReplay);
            if (IsReplay)
            {
                previousRound = controller.Find("Btn_LastRound").GetComponent<Button>();
                nextRound = controller.Find("Btn_NextRound").GetComponent<Button>();
                previousRound.gameObject.SetActive(true);
                nextRound.gameObject.SetActive(true);
                var previous = (RectTransform)previousRound.transform;
                previous.anchoredPosition = new Vector2(-42, previous.anchoredPosition.y);
                previousRound.onClick.AddListener(() => SeekReplay(Math.Max(1, CaptureFrame().Round - 1), rewind: true));
                nextRound.onClick.AddListener(() => SeekReplay(CaptureFrame().Round + 1, rewind: false));
                LegacyOpeningFpsPresentation.Label(finish.transform, "txt_timer").text = "退出回放";
                finish.onClick.AddListener(() => close());
            }
            else
            {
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
                            tacticsPanel = null;
                            closed(confirmed);
                        }, openingRound: openingRound);
                }

                openRoundReview = frame =>
                {
                    void Continue()
                    {
                        roundReview.Dispose();
                        roundReview = null;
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
                    roundReview = new LegacyOpeningFpsRoundReviewView(hud, league, liveTeams, liveMembers, frame,
                        simulation.Rounds, FpsSprite, () =>
                        {
                            roundReview.SetVisible(false);
                            OpenTactics(confirmed =>
                            {
                                if (confirmed)
                                    Continue();
                                else
                                    roundReview.SetVisible(true);
                            }, fromReview: true);
                        }, Continue);
                };

                LegacyOpeningFpsPresentation.Label(tacticButton.transform, "Text").text = "战术暂停";
                tacticButton.onClick.AddListener(() =>
                {
                    if (tacticsPanel != null || roundReview != null || skipping || !simulation.CanSetNextRoundPlan)
                        return;
                    SetControls(false);
                    OpenTactics(_ => SetControls(true), fromReview: false);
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

        private static LegacyFpsStarter[] Starters(IReadOnlyList<LegacyOpeningLeague.LeagueMember> members) =>
            members.Select(LegacyOpeningLeague.CreateFpsStarter).ToArray();

        internal LegacyOpeningFpsReplay CaptureReplay(LegacyOpeningLeague.LeagueTeam first, LegacyOpeningLeague.LeagueTeam second) =>
            LegacyOpeningFpsReplay.Capture(input, first, second, simulation.TacticCommands, simulation.ElapsedTicks);

        internal void Advance(float delta)
        {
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
            if (mapEffects.HoldingRound)
                return;
            if (pendingRoundReview != null)
            {
                var pending = pendingRoundReview;
                pendingRoundReview = null;
                openRoundReview(pending);
                return;
            }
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
                return;
            elapsed = skipping ? 0 : elapsed - ticks * TickInterval;
            LegacyFpsMatchFrame frame = null;
            bool logChanged = false;
            for (int i = 0; i < ticks; i++)
            {
                if (!Step())
                    return;
                frame = CaptureFrame();
                logChanged |= Record(frame, presentEffects: rate == 1 && !skipping);
                if (frame.WinnerSide.HasValue || mapEffects.HoldingRound || !IsReplay && !skipping && frame.LastRound?.Round == frame.Round)
                    break;
            }
            if (logChanged)
                RefreshLogger();
            Render(frame);
            if (!IsReplay && !skipping && frame.LastRound?.Round == frame.Round)
            {
                elapsed = 0;
                if (mapEffects.HoldingRound)
                {
                    pendingRoundReview = frame;
                    play.interactable = speed.interactable = finish.interactable = tacticButton.interactable = false;
                }
                else
                    openRoundReview(frame);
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
                replayFailed = true;
                audio.Stop();
                mapEffects.Clear();
                SetPaused(true);
                previousRound.interactable = nextRound.interactable = play.interactable = speed.interactable = false;
                roundMessage.transform.parent.gameObject.SetActive(true);
                roundMessage.text = "录像与当前模拟版本不一致";
                Debug.LogWarning(exception.Message);
                return false;
            }
        }

        private void SetPaused(bool value)
        {
            paused = value;
            if (paused)
                audio.StopActionSounds();
            play.image.sprite = FpsSprite(paused ? "btn_play" : "btn_pause");
        }

        private void SeekReplay(int target, bool rewind, bool resume = false)
        {
            if (seekRound != 0 || replayFailed)
                return;
            audio.Stop();
            mapEffects.Clear();
            if (rewind)
            {
                playback = archive.Replay.CreatePlayback(archive.PlayerRounds, archive.OpponentRounds);
                messages.Clear();
                lastReportedRound = 0;
                RefreshLogger();
            }
            elapsed = 0;
            SetPaused(!resume);
            if (CaptureFrame().Round >= target)
            {
                Render(CaptureFrame());
                return;
            }
            seekRound = target;
            nextRound.interactable = previousRound.interactable = play.interactable = false;
        }

        private void AdvanceReplaySeek()
        {
            LegacyFpsMatchFrame frame = CaptureFrame();
            for (int tick = 0; tick < 256 && frame.Round < seekRound && !frame.WinnerSide.HasValue; tick++)
            {
                if (!Step())
                    return;
                frame = CaptureFrame();
                Record(frame);
            }
            Render(frame);
            RefreshLogger();
            if (frame.Round >= seekRound || frame.WinnerSide.HasValue)
            {
                seekRound = 0;
                play.interactable = previousRound.interactable = true;
                nextRound.interactable = !frame.WinnerSide.HasValue;
            }
        }

        private void RefreshLogger()
        {
            logger.text = string.Join("\n", messages);
            logger.ForceMeshUpdate();
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, logger.preferredHeight);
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
            int before = messages.Count;
            if (lastPresentationRound != frame.Round)
            {
                audio.StopActionSounds();
                mapEffects.ClearUtility();
                lastPresentationRound = frame.Round;
            }
            if (presentEffects)
            {
                mapEffects.Play(frame);
                if (input.Rules is LegacyFpsRulesVersion.V2 or LegacyFpsRulesVersion.V3)
                    audio.PlayBombAction(frame.BombAction);
            }
            foreach (var entry in frame.Events)
            {
                if (presentEffects)
                    audio.PlayEvent(entry);
                if (entry.Kind == LegacyFpsMatchEventKind.Kill)
                    Log(frame.Round, $"{Name(frame, entry.Side, entry.Slot)} 击倒 {Name(frame, entry.TargetSide, entry.TargetSlot)}");
                else if (entry.Kind == LegacyFpsMatchEventKind.BombPlanted)
                    Log(frame.Round, "炸弹已安放");
                else if (entry.Kind == LegacyFpsMatchEventKind.BombDefused)
                    Log(frame.Round, "炸弹已拆除");
                else if (entry.Kind == LegacyFpsMatchEventKind.BombExploded)
                    Log(frame.Round, "炸弹已爆炸");
                else if (entry.Kind == LegacyFpsMatchEventKind.UtilityLanded)
                {
                    string utility = entry.Utility switch
                    {
                        LegacyFpsUtility.Flashbang => "闪光弹",
                        LegacyFpsUtility.Grenade => "高爆弹",
                        LegacyFpsUtility.Smoke => "烟雾弹",
                        _ => "投掷物"
                    };
                    Log(frame.Round, $"{Name(frame, entry.Side, entry.Slot)} 投掷{utility}");
                }
                else if (entry.Kind == LegacyFpsMatchEventKind.TacticApplied)
                    Log(frame.Round, $"{teamNames[entry.Side]} 采用战术 { (entry.Side == 0 ? frame.FirstTactic : frame.SecondTactic)}");
            }
            bool roundEnded = frame.LastRound is { } settled && settled.Round != lastReportedRound;
            if (roundEnded)
            {
                if (presentEffects)
                    audio.PlayRoundWin(frame.LastRound);
                lastReportedRound = frame.LastRound.Round;
                Log(frame.LastRound.Round, $"{teamNames[frame.LastRound.WinnerSide]} 赢得本回合");
            }
            bool changed = messages.Count != before || messages.Count > 28;
            while (messages.Count > 28)
                messages.Dequeue();
            return changed;
        }

        private static string Name(LegacyFpsMatchFrame frame, int side, int slot) =>
            frame.Players.Where(player => player.Side == side && player.Slot == slot).Select(player => player.Nickname).FirstOrDefault() ?? "";

        private void Log(int round, string message) => messages.Enqueue($"[{round:00}]  {message}");

        private void Render(LegacyFpsMatchFrame frame)
        {
            int seconds = frame.BombPlanted ? frame.TicksRemaining * 40 / 80 : frame.TicksRemaining * 115 / 230;
            mainClock.text = $"{seconds / 60:00}'{seconds % 60:00}''";
            playbackClock.text = IsReplay
                ? $"{frame.Round}局 {seconds / 60:00}:{seconds % 60:00}"
                : $"{seconds / 60:00}:{seconds % 60:00}";
            if (IsReplay)
            {
                if (seekRound == 0 && !replayFailed)
                    nextRound.interactable = !frame.WinnerSide.HasValue;
            }
            else
                tacticButton.interactable = !skipping && tacticsPanel == null && roundReview == null && simulation.CanSetNextRoundPlan;
            scores[0].text = frame.FirstScore.ToString();
            scores[1].text = frame.SecondScore.ToString();
            roundMessage.transform.parent.gameObject.SetActive(frame.LastRound?.Round == frame.Round);
            roundMessage.text = frame.LastRound == null ? "" :
                $"{((frame.LastRound.WinnerSide == 0) == frame.LastRound.FirstOnDefense ? "反恐精英" : "恐怖分子")} 胜利!";
            for (int side = 0; side < 2; side++)
            {
                bool defense = side == 0 ? frame.FirstOnDefense : !frame.FirstOnDefense;
                sides[side].text = defense ? "反恐精英" : "恐怖分子";
                teamHeaders[side].color = defense ? Defense : Attack;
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
                rows[player.Side, player.Slot].Show(player, defense);
                var marker = markers[player.Side, player.Slot];
                marker.sprite = FpsSprite(player.IsAlive ? (defense ? "fps_player_ct" : "fps_player_t") : "fps_player_dead");
                marker.color = selectedSlot < 0 || (selectedSide == player.Side && selectedSlot == player.Slot)
                    ? Color.white : new Color(1, 1, 1, .7f);
                Position(marker, player.X, player.Y);
            }

            bombAction.gameObject.SetActive(frame.BombAction.HasValue);
            if (frame.BombAction is { } action)
            {
                var position = markers[action.Side, action.Slot].rectTransform.anchoredPosition;
                var limit = (map.rect.size - bombAction.rectTransform.rect.size) * .5f;
                bombAction.rectTransform.anchoredPosition = new Vector2(
                    Mathf.Clamp(position.x, -limit.x, limit.x), Mathf.Clamp(position.y + 25f, -limit.y, limit.y));
                string label = action.Kind == LegacyFpsBombActionKind.Plant ? "安包" : "拆包";
                bombAction.text = $"{label} {action.CompletedTicks * 100 / action.RequiredTicks}%";
            }
        }

        private void Position(Image marker, int x, int y) => marker.rectTransform.anchoredPosition =
            new Vector2((x / (float)Battlefield.Width - .5f) * map.rect.width,
                (y / (float)Battlefield.Height - .5f) * map.rect.height);

        private void SelectPlayer(int side, int slot)
        {
            bool deselect = selectedSide == side && selectedSlot == slot;
            selectedSide = deselect ? -1 : side;
            selectedSlot = deselect ? -1 : slot;
            for (int team = 0; team < 2; team++)
                for (int i = 0; i < TeamSize; i++)
                    rows[team, i].Select(team == selectedSide && i == selectedSlot);
            Render(CaptureFrame());
        }

        internal void Dispose()
        {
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

        private sealed class RosterRow
        {
            private readonly RectTransform health, armor, gear;
            private readonly GameObject dead, selected;
            private readonly Text money, roundSpend, kills, assists, deaths;
            private readonly Image[] accents;
            private readonly Image wallet, primaryWeapon, secondaryWeapon, protection, kit;

            internal RosterRow(RectTransform root, string nickname, string figure, string customFigure, Action select)
            {
                root.Find("head").GetComponent<LegacyRosterFaceView>().Show(figure, customFigure);
                LegacyOpeningFpsPresentation.Label(root, "txt_name").text = nickname;
                health = (RectTransform)root.Find("hp/img_hp");
                dead = root.Find("Dead").gameObject;
                selected = root.Find("selected").gameObject;
                money = LegacyOpeningFpsPresentation.Label(root, "stat/M/txt_money");
                roundSpend = LegacyOpeningFpsPresentation.Label(root, "stat/M/txt_moneySpend");
                armor = (RectTransform)root.Find("armor/img_hp");
                gear = (RectTransform)root.Find("gear");
                primaryWeapon = root.Find("img_weapon").GetComponent<Image>();
                secondaryWeapon = gear.Find("img_secondGun").GetComponent<Image>();
                protection = gear.Find("img_gear1").GetComponent<Image>();
                kit = gear.Find("img_gear1 (2)").GetComponent<Image>();
                kills = LegacyOpeningFpsPresentation.Label(root, "stat/K/txt_kill");
                assists = LegacyOpeningFpsPresentation.Label(root, "stat/A/txt_assist");
                deaths = LegacyOpeningFpsPresentation.Label(root, "stat/D/txt_dead");
                accents = new[] { root.GetComponent<Image>(), root.Find("img_hp_border").GetComponent<Image>(),
                    root.Find("img_icon").GetComponent<Image>() };
                wallet = root.Find("stat/M").GetComponent<Image>();
                foreach (string unsupported in new[] { "Skills", "Skill" })
                    root.Find(unsupported)?.gameObject.SetActive(false);
                var hitArea = root.GetComponent<Button>() ?? root.gameObject.AddComponent<Button>();
                hitArea.targetGraphic = accents[0];
                accents[0].raycastTarget = true;
                hitArea.transition = Selectable.Transition.None;
                hitArea.onClick.AddListener(() => select());
            }

            internal void Select(bool value) => selected.SetActive(value);

            internal void Show(LegacyFpsPlayerFrame player, bool defense)
            {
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
                SetGear(kit, player.HasDefuseKit ? "DefuseKit" : "");
                money.text = "$" + player.Money.ToString(CultureInfo.InvariantCulture);
                roundSpend.text = "-$" + player.RoundSpend.ToString(CultureInfo.InvariantCulture);
                kills.text = player.Kills.ToString();
                assists.text = player.Assists.ToString();
                deaths.text = player.Deaths.ToString();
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
