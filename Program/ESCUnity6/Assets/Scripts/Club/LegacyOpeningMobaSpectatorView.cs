using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ESportsClub.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Marker = ESportsClub.Simulation.LegacyMobaLiveFrame.Marker;
using LiveChart = ESportsClub.Club.LegacyOpeningSave.LiveChart;
using Totals = ESportsClub.Club.LegacyOpeningMobaResult.TeamTotals;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningMobaSpectatorView
    {
        private static readonly Color Surface = new Color32(35, 35, 35, 255);
        private static readonly Color TextColor = new(0.93f, 0.96f, 1f);
        private static readonly string[] PositionNames = { "上单", "打野", "中单", "ADC", "辅助" };
        private static Dictionary<string, Sprite> mobaSprites, controlsSprites;

        private readonly GameObject root;
        private readonly Text clock, cooldown;
        private readonly TextMeshProUGUI feed;
        private readonly ScrollRect feedScroll;
        private readonly string[] teamNames, playerNames, combatNames;
        private readonly Sprite[] portraits;
        private readonly int[] mastery;
        private readonly Font battleFont;
        private readonly Score[] scores;
        private readonly PlayerRow[] rows;
        private readonly LegacyOpeningMobaDraftHeroHint.Panel heroDetail;
        private readonly BattlefieldMap map;
        private readonly StringBuilder activity = new();
        private readonly string opening;
        private bool feedChanged;
        private readonly LegacyMobaPlayback playback;
        private readonly LegacyOpeningMobaSpectatorDetails details;
        private readonly LegacyOpeningMobaLiveTacticsView tactics;
        private readonly Action<bool> setPlaybackControls;
        private readonly Button tacticsButton;
        private readonly Button gameResult;
        private readonly Action refreshPlayback;
        private Action restartReplay;
        private LegacyMobaLiveFrame previous;
        private readonly bool replayMode;
        internal event Action PausedViewChanged;
        private int selectedPlayer;
        internal Transform ReplayParent => root.transform;

        internal LegacyOpeningMobaSpectatorView(Transform parent, Font font, LegacyOpeningLeague league,
            LegacyOpeningMobaMatchInput input, LegacyMobaPlayback playback, LegacyMobaLiveFrame initial, Action closeReplay = null)
        {
            this.playback = playback;
            replayMode = closeReplay != null;
            previous = initial;

            var hud = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("UI/Club/moba_spectator"), parent, false);
            root = hud;
            root.name = "MOBA Spectator";
            root.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            root.transform.SetAsLastSibling();
            var overlay = (RectTransform)root.transform;
            var background = Rect("Match Background", overlay, 0, 1, 0, 1);
            background.gameObject.AddComponent<Image>().color = Surface;
            background.SetAsFirstSibling();

            var game = replayMode ? league.GetMobaGames(input.Fixture).FirstOrDefault(item =>
                item.GameNumber == input.GameNumber && item.Seed == input.Seed) : null;
            var teams = game != null ? new[] { game.Club(league, 0), game.Club(league, 1) } :
                new[] { new LegacyOpeningLeague.RecordedClub(league.GetMatchTeam(input.Player.TeamId)),
                    new LegacyOpeningLeague.RecordedClub(league.GetMatchTeam(input.Opponent.TeamId)) };
            teamNames = teams.Select(team => team.name).ToArray();
            var scoreBoard = overlay.Find("GameScoreBoard");
            for (int side = 0; side < teams.Length; side++)
            {
                var badge = scoreBoard.Find($"clubicon{side + 1}").GetComponent<LegacyClubBadgeView>();
                badge.ShowNamedBadge(teams[side].name, teams[side].badge, league.IdentityEditConfig.Colors);
            }
            var stat = scoreBoard.Find("stat");
            scores = new[] { new Score(stat, 1), new Score(stat, 2) };
            clock = stat.Find("Time").GetComponent<Text>();

            int slots = LegacyOpeningMobaTactics.StarterCount;
            var starters = input.Player.Starters.Concat(input.Opponent.Starters).ToArray();
            playerNames = new string[starters.Length];
            combatNames = new string[starters.Length];
            portraits = new Sprite[starters.Length];
            mastery = starters.Select(starter => starter.HeroSkillLevel).ToArray();
            battleFont = font;
            rows = new PlayerRow[starters.Length];
            // HeroIconDetail2 in UIMobaSimMain shares one UIHeroMember between the ten
            // champion portraits. Use the public hero sections, without a member's skills.
            heroDetail = new LegacyOpeningMobaDraftHeroHint.Panel(overlay, font, "Spectator Hero Detail");
            var heroHints = new LegacyOpeningMobaDraftHeroHint[starters.Length];
            for (int i = 0; i < starters.Length; i++)
            {
                int side = i / slots;
                int slot = i % slots;
                string rowName = side == 0 ? "PlayerInfo" : "PlayerInfoRed";
                if (slot != 0)
                    rowName += $" ({slot})";
                var starter = starters[i];
                var position = LegacyMobaEnglish.LaneNames(PositionNames)[slot];
                bool unnamed = string.IsNullOrWhiteSpace(starter.Nickname);
                playerNames[i] = unnamed ? position : starter.Nickname;
                combatNames[i] = unnamed ? position : $"{starter.Nickname}({position})";
                portraits[i] = LegacyRosterPortraits.ResolveHero(league.DevelopmentRules.GetChampion(starter.HeroId).Image);
                var row = overlay.Find(rowName);
                row.Find("Head").GetComponent<LegacyRosterFaceView>().Show(starter.Figure, starter.CustomFigure);
                string champion = side == 0 ? "champion" : "champion (1)";
                rows[i] = new PlayerRow(row, champion, playerNames[i], position, portraits[i], () => SelectPlayer(side, slot));
                var icon = row.Find(champion);
                LegacyOpeningMobaDraftHeroHint.BindSummary(icon, heroDetail, league.DevelopmentRules, starter.HeroId);
                heroHints[i] = icon.GetComponent<LegacyOpeningMobaDraftHeroHint>();
            }

            void EnableSpectatorHints(bool enabled)
            {
                heroDetail.Hide();
                details.EnableAbilityHints(enabled);
                foreach (var hint in heroHints)
                    hint.enabled = enabled;
            }

            var mapArea = Rect("Map Area", overlay, 0.344f, 0.656f, 0.137f, 0.685f);
            mapArea.SetSiblingIndex(1);
            map = new BattlefieldMap(mapArea, initial, portraits, overlay.Find("Map Selection Art").GetComponent<Image>());
            overlay.Find("GameLogger/Panel/Title").GetComponent<Text>().text = Localize("比赛战报", "Match log");
            feedScroll = overlay.Find("GameLogger/Scroll View").GetComponent<ScrollRect>();
            feed = feedScroll.content.Find("TextMeshPro Text").GetComponent<TextMeshProUGUI>();
            feed.richText = false;
            opening = Localize("战斗开始", "Match started");
            if (input.Fixture.BestOf > 1)
            {
                // A replay must not expose later wins or attribute a carried lane plan to today's roster.
                var (blue, red) = league.GetMobaScoreThrough(input.Fixture, input.GameNumber - 1);
                opening += Localize($" · 第{input.GameNumber}局 · 赛前 {blue}:{red}",
                    $" · Game {input.GameNumber} · Pre-game score {blue}:{red}");
            }
            if (input.Player.CustomLanes.Enabled)
                opening += Localize(" · 开局自定义分路 · ", " · Starting lanes (custom) · ") +
                    LegacyOpeningMobaLiveTacticsView.DescribeAssignments(input.Player.CustomLanes, playerNames);
            Record(initial, opening);

            var controls = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("UI/Club/moba_spectator_controls"), overlay, false);
            controls.name = "UIMobaGameController";
            var bar = controls.transform.Find("bg");
            var pause = bar.Find("Btn_Play").GetComponent<Button>();
            var speed = bar.Find("Btn_PlaySpeed").GetComponent<Button>();
            var finish = bar.Find("Btn_Finish").GetComponent<Button>();
            var economy = bar.Find("BTN/Btn_Economic").GetComponent<Button>();
            var statistics = bar.Find("BTN/Btn_Statistic").GetComponent<Button>();
            tacticsButton = bar.Find("BTN/Btn_Tactic").GetComponent<Button>();
            gameResult = bar.Find("BTN/Btn_GameResult").GetComponent<Button>();
            SetCaption(gameResult, Localize("比赛结果", "Game result"));
            SetCaption(economy, Localize("经济", "Gold"));
            SetCaption(statistics, Localize("统计", "Stats"));
            SetCaption(tacticsButton, replayMode ? Localize("交锋回看", "Review battles") : Localize("战术暂停", "Tactical pause"));
            SetCaption(finish, replayMode ? Localize("返回", "Back") : Localize("结束比赛", "Finish game"));
            cooldown = bar.Find("PauseText").GetComponent<Text>();
            var speedValue = speed.transform.Find("Text").GetComponent<Text>();

            refreshPlayback = RefreshPlayback;
            void RefreshPlayback()
            {
                controlsSprites ??= Resources.LoadAll<Sprite>("UI/fps").ToDictionary(sprite => sprite.name);
                pause.image.sprite = controlsSprites[playback.Paused ? "btn_play" : "btn_pause"];
                speedValue.text = $"X{playback.Speed}";
                EnableSpectatorHints(!details.OverlayOpen && !playback.TacticsOpen && !playback.BattleOpen && !playback.FinishTransitionOpen);
                if (playback.TacticsOpen || playback.FinishTransitionOpen)
                    return;
                economy.interactable = details.OpenChart != LiveChart.Economy;
                statistics.interactable = details.OpenChart != LiveChart.Statistics;
                if (details.OverlayOpen)
                    controls.transform.SetAsLastSibling();
            }

            details = new LegacyOpeningMobaSpectatorDetails(overlay, font, league, input);
            // UITeamDetailsDynamicManager.Close resumes a running match. An explicit pause,
            // a restored chart or a jump to inspect a player must keep the current tick.
            bool resumeAfterChart = false;
            details.InspectStarter += (side, slot) =>
            {
                resumeAfterChart = false;
                SelectPlayer(side, slot, false);
            };
            details.TabChanged += ViewChanged;
            if (!replayMode)
                details.ChartEdited += ViewChanged;
            details.Closed += () =>
            {
                var source = economy.interactable ? statistics : economy;
                // Checkpoint the closed chart and selection before releasing a temporary pause.
                ViewChanged();
                if (resumeAfterChart && playback.Paused && !playback.TacticsOpen && !playback.BattleOpen &&
                    !playback.FinishTransitionOpen && !(replayMode && gameResult.gameObject.activeSelf))
                    playback.TogglePause();
                resumeAfterChart = false;
                RefreshPlayback();
                source.Select();
            };
            SelectPlayer(0, 0);
            Button battleMode = null;
            if (!replayMode)
            {
                // The replay result slot is unused in a live game.
                battleMode = UnityEngine.Object.Instantiate(gameResult, gameResult.transform.parent, false);
                battleMode.name = "Btn_Battle";
                battleMode.gameObject.SetActive(true);
                void ModeCaption() => SetCaption(battleMode, playback.ManualBattles
                    ? Localize("交锋：手动", "Battles · Manual") : Localize("交锋：自动", "Battles · Auto"));
                ModeCaption();
                battleMode.onClick.AddListener(() =>
                {
                    playback.ManualBattles = !playback.ManualBattles;
                    ModeCaption();
                    Record(previous, playback.ManualBattles
                        ? Localize("下一次交锋时暂停，等待你的指令。", "The next battle will wait for your orders.")
                        : Localize("后续交锋自动指挥。", "Upcoming battles will use automatic orders."));
                    RefreshFeed();
                    PausedViewChanged?.Invoke();
                });
                bool restoringOrder = playback.PendingBattle.tick != 0;
                playback.BattleRequested += battle =>
                {
                    EnableSpectatorHints(false);
                    if (restoringOrder || !Application.isPlaying)
                    {
                        restoringOrder = false;
                        OpenBattle(overlay, league, battle);
                        return;
                    }
                    clock.StartCoroutine(ShowEncounter(battle));
                };

                IEnumerator ShowEncounter(LegacyMobaNativeRuntime.Battle battle)
                {
                    // UITeamDetailsDynamicManager.ShowBattleCO hides the controls while the
                    // attacker's lane front is visible. The runner is already waiting for an order.
                    controls.SetActive(false);
                    yield return map.ShowBattleEffect(battle.LaneFront);
                    controls.SetActive(true);
                    OpenBattle(overlay, league, battle);
                }
            }
            setPlaybackControls = enabled =>
            {
                if (!enabled)
                    EnableSpectatorHints(false);
                pause.interactable = speed.interactable = finish.interactable = economy.interactable = statistics.interactable = enabled;
                if (battleMode != null)
                    battleMode.interactable = enabled;
            };
            tactics = new LegacyOpeningMobaLiveTacticsView(overlay, (selection, lanes) =>
            {
                bool revised = playback.CloseTactics(selection, lanes);
                setPlaybackControls(true);
                RefreshPlayback();
                RefreshTacticsButton(previous.GameSeconds);
                if (revised)
                {
                    Record(previous, LegacyOpeningMobaLiveTacticsView.DescribeTeamChange(playback.LastChange, playerNames));
                    RefreshFeed();
                }
            });
            tactics.Edited += () =>
            {
                if (playback.TacticsOpen)
                    PausedViewChanged?.Invoke();
            };
            if (!replayMode)
                tacticsButton.onClick.AddListener(() =>
                {
                    if (OpenTactics(default, false))
                        PausedViewChanged?.Invoke();
                });
            pause.onClick.AddListener(() =>
            {
                if (details.OverlayOpen)
                {
                    details.CloseOverlay();
                    ViewChanged();
                }
                if (replayMode && gameResult.gameObject.activeSelf)
                    restartReplay.Invoke();
                playback.TogglePause();
                RefreshPlayback();
            });
            speed.onClick.AddListener(() =>
            {
                details.CloseOverlay();
                playback.CycleSpeed();
                RefreshPlayback();
                ViewChanged();
            });
            void ShowChart(Action show)
            {
                // Switching between economy and statistics is one visit.
                if (!details.OverlayOpen)
                    resumeAfterChart = !playback.Paused;
                // TogglePause checkpoints synchronously. Include the requested chart in that same write.
                show();
                if (playback.Paused)
                    ViewChanged();
                else
                    playback.TogglePause();
                RefreshPlayback();
            }
            economy.onClick.AddListener(() => ShowChart(details.ShowEconomy));
            statistics.onClick.AddListener(() => ShowChart(details.ShowStatistics));
            finish.onClick.AddListener(() =>
            {
                if (closeReplay != null)
                {
                    closeReplay();
                    return;
                }
                if (!playback.TryOpenFinishTransition())
                    return;
                if (details.OverlayOpen)
                {
                    details.CloseOverlay();
                    PausedViewChanged?.Invoke();
                }
                setPlaybackControls(false);
                tacticsButton.interactable = false;
                LegacyOpeningMobaFinishView.Open(overlay, font, league, input, playback);
            });
            RefreshPlayback();
            RefreshTacticsButton(initial.GameSeconds);
            if (replayMode)
                pause.Select();
        }

        private static void SetCaption(Button button, string caption)
        {
            SetSingleLine(button.transform.Find("Text").GetComponent<Text>(), caption);
        }

        // Best Fit alone can still put two lines in the controller's tall text box.
        private static void FitPlayerName(Text label, string name)
        {
            // Keep the full name in the selected profile and in the log if it outgrows the live roster.
            label.supportRichText = false;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.resizeTextMinSize = 13;
            label.resizeTextMaxSize = label.fontSize;
            label.resizeTextForBestFit = true;
            var settings = label.GetGenerationSettings(Vector2.zero);
            settings.resizeTextForBestFit = false;
            settings.fontSize = label.resizeTextMinSize;
            float room = (label.rectTransform.rect.width - 2) * label.pixelsPerUnit;
            bool Fits(string value) => label.cachedTextGeneratorForLayout.GetPreferredWidth(value, settings) <= room;
            if (Fits(name))
            {
                label.text = name;
                return;
            }

            // Keep a distinguishing number at the end and avoid splitting surrogate pairs or combining marks.
            int[] offsets = System.Globalization.StringInfo.ParseCombiningCharacters(name);
            string tail = offsets.Length > 3 ? name.Substring(offsets[^2]) : "";
            for (int count = Mathf.Min(32, offsets.Length - 3); count > 0; count--)
            {
                string shortened = name.Substring(0, offsets[count]) + "…" + tail;
                if (!Fits(shortened)) continue;
                label.text = shortened;
                return;
            }
            label.text = "…";
        }

        internal static void SetSingleLine(Text label, string caption)
        {
            label.text = caption;
            var settings = label.GetGenerationSettings(Vector2.zero);
            settings.resizeTextForBestFit = false;
            float width = label.cachedTextGeneratorForLayout.GetPreferredWidth(caption, settings) / label.pixelsPerUnit;
            float room = label.rectTransform.rect.width - 2;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = width > room && room > 0
                ? Mathf.Max(14, Mathf.FloorToInt(label.fontSize * room / width)) : label.fontSize;
            label.resizeTextForBestFit = true;
        }

        internal void BindReplayEnd(Action restart, Action showResult)
        {
            restartReplay = restart;
            gameResult.onClick.AddListener(() => showResult());
        }

        internal void Show(LegacyMobaLiveFrame frame)
        {
            bool next = previous.ResumeTick > 0 && frame.ResumeTick == previous.ResumeTick + 1;
            AppendChanges(frame);
            Render(frame, next);
            RefreshFeed();
            if (playback.BattleOpen && frame.BattleOrder.HasValue)
                ShowBattleResult(frame);
        }

        internal (LegacyOpeningMobaReplay.Order Edit, bool DiscardPrompt) CapturePendingTactics() =>
            playback.TacticsOpen ? tactics.Capture(previous.ResumeTick) : default;

        private bool OpenTactics(LegacyOpeningMobaReplay.Order edit, bool discardPrompt)
        {
            if (replayMode || previous.ResumeTick == 0 || !playback.TryOpenTactics(previous.GameSeconds))
                return false;
            details.CloseOverlay();
            setPlaybackControls(false);
            refreshPlayback();
            RefreshTacticsButton(previous.GameSeconds);
            bool restored = edit.tick != 0;
            tactics.OpenLive(restored ? edit.instructions : playback.Instructions,
                restored ? new LegacyOpeningMobaTactics.LanePlan(edit.customLanes, edit.laneMask) : playback.CustomLanes,
                playerNames, FormatTime(previous.GameSeconds), restored, discardPrompt);
            return true;
        }

        internal void ShowRecovery(IReadOnlyList<LegacyMobaLiveFrame> history, bool endedOnOrder,
            (LegacyOpeningMobaReplay.Order Edit, bool DiscardPrompt) pending,
            (int Speed, int Player, bool HeroTab, LegacyOpeningSave.SpectatorCharts Charts) view)
        {
            RestoreView(view);
            for (int i = 1; i < history.Count; i++)
                AppendChanges(history[i], animateKills: false);
            if (endedOnOrder && playback.LastChange != null)
                Record(previous, LegacyOpeningMobaLiveTacticsView.DescribeTeamChange(playback.LastChange, playerNames));
            Render(previous);
            // The graph must use the recovered minute samples, never the initial frame.
            details.RestoreCharts(view.Charts);
            refreshPlayback();
            if (pending.Edit.tick != 0)
            {
                if (pending.Edit.tick != previous.ResumeTick || !OpenTactics(pending.Edit, pending.DiscardPrompt))
                    throw new InvalidOperationException("Cannot resume the pending tactical pause at this tick.");
                Record(previous, Localize("已恢复战术暂停。", "Tactical pause restored."));
            }
            else if (playback.PendingBattle.tick != 0)
                Record(previous, Localize("已恢复交锋，等待执行指令。", "Battle restored. Issue an order to continue."));
            else if (playback.ReviewingBattle)
                ShowBattleResult(previous);
            else if (details.OverlayOpen)
                Record(previous, Localize("已恢复图表，关闭后比赛仍暂停。", "Chart restored. Closing it keeps the game paused."));
            else
                Record(previous, Localize("已恢复比赛进度，点击播放继续。", "Game restored. Press Play to resume."));
            RefreshFeed();
        }

        internal void AdvanceMap(float delta)
        {
            if (!playback.Paused && !playback.BattleOpen && !playback.FastForward)
                map.Advance(delta / playback.SecondsPerTick, delta);
        }

        internal void SeekReplay(IReadOnlyList<LegacyMobaLiveFrame> frames, int from, int to, bool advancing)
        {
            // The economy graph is a snapshot of the selected tick.
            if (details.OverlayOpen)
            {
                details.CloseOverlay();
                refreshPlayback();
            }
            bool atEnd = to == frames.Count - 1;
            gameResult.gameObject.SetActive(atEnd);
            if (atEnd && !playback.Paused)
            {
                playback.TogglePause();
                refreshPlayback();
            }
            if (to < from)
            {
                activity.Clear();
                foreach (var row in rows)
                    row.ClearKillTip();
                previous = frames[0];
                Record(previous, opening);
                from = 0;
            }
            for (int tick = from + 1; tick <= to; tick++)
                AppendChanges(frames[tick], animateKills: tick == to);
            Render(frames[to], advancing && to == from + 1);
            if (atEnd)
                cooldown.text = Localize("点击播放从头重看", "Press Play to restart");
            RefreshFeed();
        }

        private void Render(LegacyMobaLiveFrame frame, bool advancing = false)
        {
            clock.text = FormatTime(frame.GameSeconds);
            scores[0].Show(frame.Blue);
            scores[1].Show(frame.Red);
            RefreshTacticsButton(frame.GameSeconds);
            map.Show(frame, advancing && !playback.Paused && !playback.BattleOpen);
            details.Update(frame);
            for (int i = 0; i < rows.Length; i++)
                rows[i].Show(frame.Players[i]);
        }

        private void AppendChanges(LegacyMobaLiveFrame frame, bool animateKills = true)
        {
            // Orders take effect between frames at the clock shown when play was paused.
            if (frame.ReplayChange != null)
                Record(previous, LegacyOpeningMobaLiveTacticsView.DescribeTeamChange(frame.ReplayChange, playerNames));
            if (frame.BattleOrder is { } order)
            {
                Record(frame, Localize("交锋指令 · ", "Battle order · ") + LaneName(order.lane) +
                    EventName(order.type) + " · " + BattleName(order.kind) + " · " + BattleOutcome(frame));
            }
            RecordMapEvents(previous, frame, teamNames, combatNames, Record, showAssists: true);
            ShowKillAnnouncements(frame, animateKills);
            previous = frame;
        }

        private void ShowKillAnnouncements(LegacyMobaLiveFrame frame, bool animate)
        {
            if (previous.Economy == null || frame.Economy == null)
                return;
            // A single encounter may contain several kills in a different order from the roster.
            var events = frame.Economy.Events;
            for (int i = previous.Economy.Events.Count; i < events.Count; i++)
            {
                var entry = events[i];
                if (entry.Kind != LegacyMobaSpectatorTimeline.EventKind.Kill)
                    continue;
                var (multi, streak) = KillLabels(entry.Kills);
                if (multi.Length == 0 && streak.Length == 0)
                    continue;
                int player = entry.Side * LegacyOpeningMobaTactics.StarterCount + (int)entry.Actor;
                rows[player].ShowKillTip(multi, streak, animate);
                string text = multi.Length == 0 ? streak : streak.Length == 0 ? multi : $"{multi} · {streak}";
                Record(frame, $"{playerNames[player]} · {text}");
            }
        }

        internal static (string Multi, string Streak) KillLabels(LegacyMobaSpectatorTimeline.KillSequence kills)
        {
            string multi = kills.Multi switch
            {
                1 when kills.FirstBlood => Localize("第一滴血", "First Blood"),
                2 => Localize("双杀", "Double Kill"),
                3 => Localize("三杀", "Triple Kill"),
                4 => Localize("四杀", "Quadra Kill"),
                5 => Localize("五杀", "Pentakill"),
                _ => ""
            };
            string streak = kills.Streak switch
            {
                3 => Localize("大杀特杀", "Killing Spree"),
                4 => Localize("接近暴走", "Rampage"),
                5 => Localize("无人能挡", "Unstoppable"),
                6 => Localize("主宰比赛", "Dominating"),
                7 => Localize("接近神了", "Godlike"),
                >= 8 => Localize("超神", "Legendary"),
                _ => ""
            };
            return (multi, streak);
        }

        internal static void RecordMapEvents(LegacyMobaLiveFrame previous, LegacyMobaLiveFrame frame,
            string[] teamNames, string[] playerNames, Action<LegacyMobaLiveFrame, string> record, bool showAssists = false)
        {
            if (frame.ActiveEncounter is { Finished: false } active &&
                (previous.ActiveEncounter is not { } prior || prior.Type != active.Type || prior.Lane != active.Lane ||
                    prior.Side != active.Side || prior.ScheduledSeconds != active.ScheduledSeconds))
                record(frame, $"{teamNames[active.Side]} · {LaneName(active.Lane)}{EventName(active.Type)}{Localize("集结", " forming")}");
            for (int i = 0; i < playerNames.Length; i++)
            {
                var current = frame.Players[i];
                var priorStats = previous.Players[i];
                string delta = CombatSummary(current.Kills - priorStats.Kills, current.Deaths - priorStats.Deaths,
                    current.Assists - priorStats.Assists);
                if (delta.Length == 0)
                    continue;
                string targets = showAssists ? DescribeKillTargets(previous, frame, i, playerNames, true) :
                    KillTargets(previous, frame, i, playerNames);
                record(frame, $"{playerNames[i]} {delta}" + targets);
            }
            RecordObjectives(0, frame.Blue, previous.Blue);
            RecordObjectives(1, frame.Red, previous.Red);

            void RecordObjectives(int side, Totals current, Totals before)
            {
                string update = ObjectiveSummary(current.Towers - before.Towers, current.Dragons - before.Dragons);
                if (update.Length > 0)
                    record(frame, $"{teamNames[side]} {update}" + TowerLocations(previous, frame, side));
            }
        }

        // Snapshots share a cumulative, immutable event list. Read only its new suffix.
        // A counter alone cannot identify the victim. Older or incomplete snapshots
        // still get the ordinary K/D/A update without speculating about opponents.
        internal static string KillTargets(LegacyMobaLiveFrame before, LegacyMobaLiveFrame frame, int player, string[] names) =>
            DescribeKillTargets(before, frame, player, names, false);

        private static string DescribeKillTargets(LegacyMobaLiveFrame before, LegacyMobaLiveFrame frame, int player,
            string[] names, bool showAssists)
        {
            int gained = frame.Players[player].Kills - before.Players[player].Kills;
            if (gained <= 0 || before.Economy == null || frame.Economy == null)
                return "";
            const int slots = LegacyOpeningMobaTactics.StarterCount;
            var events = frame.Economy.Events;
            var victims = new List<string>();
            for (int index = before.Economy.Events.Count; index < events.Count; index++)
            {
                var entry = events[index];
                if (entry.Victim is not { } victim || entry.Side * slots + (int)entry.Actor != player)
                    continue;
                string target = names[(1 - entry.Side) * slots + (int)victim];
                if (showAssists && entry.Assistants is { Count: > 0 })
                {
                    var helpers = entry.Assistants.Select(role => names[entry.Side * slots + (int)role]);
                    target += English ? " (assisted by " + string.Join(", ", helpers) + ")" :
                        "（助攻：" + string.Join("、", helpers) + "）";
                }
                victims.Add(target);
            }
            return victims.Count == gained ? Localize(" · 击杀对象 ", " · Defeated ") + string.Join(" / ", victims) : "";
        }

        internal static string CombatSummary(int kills, int deaths, int assists)
        {
            if (kills <= 0 && deaths <= 0 && assists <= 0)
                return "";
            var parts = new List<string>(3);
            bool english = English;
            if (kills > 0)
                parts.Add(english ? (kills == 1 ? "+1 kill" : $"+{kills} kills") : $"获得 {kills} 次击杀");
            if (deaths > 0)
                parts.Add(english ? (deaths == 1 ? "1 death" : $"{deaths} deaths") : $"阵亡 {deaths} 次");
            if (assists > 0)
                parts.Add(english ? (assists == 1 ? "+1 assist" : $"+{assists} assists") : $"获得 {assists} 次助攻");
            return string.Join(" · ", parts);
        }

        internal (int Speed, int Player, bool HeroTab, LegacyOpeningSave.SpectatorCharts Charts) CaptureView() =>
            (playback.Speed, selectedPlayer, details.HeroTab, details.CaptureCharts());

        private void RestoreView((int Speed, int Player, bool HeroTab, LegacyOpeningSave.SpectatorCharts Charts) view)
        {
            if (view.Speed == 0)
                return;
            int steps = (view.Speed - playback.Speed + 4) % 4;
            for (int i = 0; i < steps; i++)
                playback.CycleSpeed();
            const int count = LegacyOpeningMobaTactics.StarterCount;
            SelectPlayer(view.Player / count, view.Player % count);
            details.HeroTab = view.HeroTab;
        }

        private void ViewChanged()
        {
            if (playback.Paused && !playback.TacticsOpen && !playback.FinishTransitionOpen)
                PausedViewChanged?.Invoke();
        }

        internal void FocusReplayPlayer(int index)
        {
            if (replayMode && (uint)index < rows.Length)
                SelectPlayer(index / LegacyOpeningMobaTactics.StarterCount, index % LegacyOpeningMobaTactics.StarterCount);
        }

        private void SelectPlayer(int side, int slot, bool save = true)
        {
            heroDetail.Hide();
            int selected = side * LegacyOpeningMobaTactics.StarterCount + slot;
            for (int i = 0; i < rows.Length; i++)
                rows[i].Selected(i == selected);
            map.Select(selected);
            details.SelectPlayer(side, slot);
            if (selectedPlayer != selected)
            {
                selectedPlayer = selected;
                if (save)
                    ViewChanged();
            }
        }

        private void RefreshTacticsButton(int gameSeconds)
        {
            if (replayMode)
            {
                tacticsButton.interactable = hasReplayBattles;
                cooldown.text = "";
                return;
            }
            int remaining = playback.TacticsCooldownAt(gameSeconds);
            tacticsButton.interactable = !playback.TacticsOpen && !playback.FastForward && !playback.FinishTransitionOpen && remaining == 0;
            cooldown.text = remaining > 0 ? Localize($"{FormatTime(remaining)}后可以再次调整", $"Available in {FormatTime(remaining)}") : "";
        }

        internal void Close()
        {
            root.SetActive(false);
            UnityEngine.Object.Destroy(root);
        }

        internal static string TowerLocations(LegacyMobaLiveFrame before, LegacyMobaLiveFrame frame, int side)
        {
            int destroyed = side == 0 ? frame.Blue.Towers - before.Blue.Towers : frame.Red.Towers - before.Red.Towers;
            if (destroyed <= 0 || before.Economy == null || frame.Economy == null)
                return "";
            var events = frame.Economy.Events;
            var locations = new List<string>();
            for (int index = before.Economy.Events.Count; index < events.Count; index++)
            {
                var entry = events[index];
                if (entry.Side == side && entry.Tower is { } tower)
                    locations.Add(TowerName(tower));
            }
            // LastAttackingPlayer is optional. A wave can finish a tower on its own.
            return locations.Count == destroyed ? " · " + string.Join(" / ", locations) : "";
        }

        internal static string TowerName(LegacyMobaTowerType tower) => tower switch
        {
            LegacyMobaTowerType.OuterTowerTop => Localize("上路外塔", "Top outer tower"),
            LegacyMobaTowerType.OuterTowerMid => Localize("中路外塔", "Mid outer tower"),
            LegacyMobaTowerType.OuterTowerBot => Localize("下路外塔", "Bottom outer tower"),
            LegacyMobaTowerType.InnerTowerTop => Localize("上路内塔", "Top inner tower"),
            LegacyMobaTowerType.InnerTowerMid => Localize("中路内塔", "Mid inner tower"),
            LegacyMobaTowerType.InnerTowerBot => Localize("下路内塔", "Bottom inner tower"),
            LegacyMobaTowerType.InhibTowerTop => Localize("上路高地塔", "Top inhibitor tower"),
            LegacyMobaTowerType.InhibTowerMid => Localize("中路高地塔", "Mid inhibitor tower"),
            LegacyMobaTowerType.InhibTowerBot => Localize("下路高地塔", "Bottom inhibitor tower"),
            LegacyMobaTowerType.Nexus => Localize("基地", "Nexus"),
            _ => Localize("防御塔", "Tower")
        };

        internal static string ObjectiveSummary(int towers, int dragons)
        {
            if (towers <= 0 && dragons <= 0)
                return "";
            string tower = towers <= 0 ? "" : Localize($"摧毁 {towers} 座防御塔",
                towers == 1 ? "destroyed 1 tower" : $"destroyed {towers} towers");
            string dragon = dragons <= 0 ? "" : Localize($"击杀 {dragons} 条巨龙",
                dragons == 1 ? "defeated 1 dragon" : $"defeated {dragons} dragons");
            return tower.Length == 0 ? dragon : dragon.Length == 0 ? tower : $"{tower} · {dragon}";
        }

        private void Record(LegacyMobaLiveFrame frame, string update)
        {
            activity.Append(FormatTime(frame.GameSeconds)).Append("  ").AppendLine(update);
            feedChanged = true;
        }

        private void RefreshFeed()
        {
            if (!feedChanged)
                return;
            feedChanged = false;
            string log = activity.ToString();
            if (feed.text == log)
                return;
            feed.text = log;
            feed.ForceMeshUpdate();
            feedScroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, feed.preferredHeight);
            feedScroll.verticalNormalizedPosition = 0f;
        }

        private static Sprite MobaSprite(string name)
        {
            mobaSprites ??= Resources.LoadAll<Sprite>("UI/moba").ToDictionary(sprite => sprite.name);
            return mobaSprites[name];
        }

        internal static string FormatTime(int seconds) => FormattableString.Invariant($"{seconds / 60:00}:{seconds % 60:00}");
        private static string LaneName(LegacyMobaLane lane) => lane switch
        {
            LegacyMobaLane.TopLane => Localize("上路", "Top "),
            LegacyMobaLane.MidLane => Localize("中路", "Mid "),
            LegacyMobaLane.BotLane => Localize("下路", "Bottom "),
            _ => ""
        };

        private static string EventName(LegacyMobaEventType kind) => kind switch
        {
            LegacyMobaEventType.Kill => Localize("对线交锋", "lane fight"),
            LegacyMobaEventType.Gank => Localize("支援", "gank"),
            _ => Localize("团战", "team fight")
        };

        internal sealed class Score
        {
            private readonly Text kills, towers, dragons;

            internal Score(Transform stat, int side)
            {
                kills = stat.Find($"kill/kill{side}").GetComponent<Text>();
                towers = stat.Find($"tower{side}").GetComponentInChildren<Text>(true);
                dragons = stat.Find($"dragon{side}").GetComponentInChildren<Text>(true);
            }

            internal void Show(Totals totals)
            {
                kills.text = totals.Kills.ToString();
                towers.text = totals.Towers.ToString();
                dragons.text = totals.Dragons.ToString();
            }
        }

        internal sealed class PlayerRow
        {
            private readonly GameObject selected, dead;
            private readonly Transform health;
            private readonly Text kills, deaths, assists, level, gold, deadWait, killTip;
            private Coroutine delayedStreak;
            private readonly bool compactLevel;

            internal PlayerRow(Transform row, string champion, string name, string position, Sprite portrait, Action select,
                bool compactLevel = false)
            {
                this.compactLevel = compactLevel;
                var nickname = row.Find("txt_name").GetComponent<Text>();
                // Use the spare strip above the level, stopping before the economy column.
                if (!compactLevel)
                    nickname.rectTransform.offsetMax += Vector2.right * 60;
                FitPlayerName(nickname, name);
                SetSingleLine(row.Find("lv/position").GetComponent<Text>(), position);
                killTip = row.Find("tip/txt_tip").GetComponent<Text>();
                killTip.text = "";
                killTip.raycastTarget = false;
                row.Find(champion).GetComponent<Image>().sprite = portrait;
                health = row.Find("hp/img_hp");
                level = row.Find("lv/lv").GetComponent<Text>();
                gold = row.Find("eco/txt_tip").GetComponent<Text>();
                kills = row.Find("stat/K/txt_kill").GetComponent<Text>();
                deaths = row.Find("stat/D/txt_dead").GetComponent<Text>();
                assists = row.Find("stat/A/txt_assist").GetComponent<Text>();
                dead = row.Find("dead").gameObject;
                deadWait = dead.transform.Find("Text").GetComponent<Text>();
                selected = row.Find("selected").gameObject;
                if (!row.TryGetComponent<Button>(out var button))
                    button = row.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => select());
            }

            internal void Selected(bool value) => selected.SetActive(value);

            internal void ClearKillTip()
            {
                if (delayedStreak != null)
                    killTip.StopCoroutine(delayedStreak);
                delayedStreak = null;
                killTip.text = "";
            }

            internal void ShowKillTip(string multi, string streak, bool animate)
            {
                ClearKillTip();
                // MobaUIPlayerInfo gives the multi-kill two seconds before the streak.
                // During a seek or recovery, older events should already show their final label.
                if (animate && multi.Length > 0 && streak.Length > 0 && killTip.isActiveAndEnabled && Application.isPlaying)
                {
                    SetSingleLine(killTip, multi);
                    delayedStreak = killTip.StartCoroutine(ShowStreak());
                }
                else
                    SetSingleLine(killTip, streak.Length > 0 ? streak : multi);

                System.Collections.IEnumerator ShowStreak()
                {
                    yield return new WaitForSeconds(2);
                    SetSingleLine(killTip, streak);
                    delayedStreak = null;
                }
            }

            internal void Show(LegacyMobaLiveFrame.Player player)
            {
                health.localScale = new Vector3(Mathf.Clamp01(player.Health), 1, 1);
                level.text = compactLevel ? player.Level.ToString() : $"LV{player.Level}";
                gold.text = ((int)player.Gold).ToString();
                kills.text = player.Kills.ToString();
                deaths.text = player.Deaths.ToString();
                assists.text = player.Assists.ToString();
                dead.SetActive(player.Health <= 0f);
                deadWait.text = player.RespawnSeconds > 0 ? player.RespawnSeconds.ToString() : "";
            }
        }

        internal sealed class BattlefieldMap
        {
            private static readonly string[] CampNames = { "baron", "Canyon", "dragon" };
            private readonly RectTransform chart, waveLayer;
            private readonly int columns, rows;
            private readonly bool careerMap;
            private static readonly string[] PositionArt = { "top", "jungle", "mid", "adc", "support" };
            private readonly Image[] players, towers, inhibitors, monsters, heroPortraits, fallenHeroes, heroRoles;
            private readonly MapHealth[] heroHealth, towerHealth, monsterHealth;
            private readonly RectTransform selected;
            private readonly List<Image> waves = new();
            private static Sprite[] recallFrames;
            private readonly Image[] recalls, consumeRings;
            private readonly float[] consumeTimes;
            private bool consuming;
            private readonly int[] recallSteps;
            private bool channeling;
            private readonly List<(RectTransform Icon, Vector2 Min, Vector2 Max, Vector2 From)> movement = new();
            private readonly Dictionary<(int, int, LegacyMobaLane), Vector2> previousWaves = new();
            private float progress;
            private readonly Dictionary<Vector2Int, int> occupants = new();
            private readonly Dictionary<Vector2Int, int> placed = new();
            private struct Badge
            {
                internal Vector2 From, To, Center;
                internal float FromSize, ToSize, Size;
                internal bool Fallen;
            }
            private readonly Badge[] badges;
            private readonly List<Rect> damagedBars;
            private bool movingHeroes;
            private Image encounterMarker;
            private int selectedPlayer;

            internal BattlefieldMap(Transform parent, LegacyMobaLiveFrame initial, Sprite[] portraits, Image selectionArt,
                bool career = false)
            {
                careerMap = career;
                columns = initial.Map.Columns;
                rows = initial.Map.Rows;
                chart = Rect("Battlefield", parent, 0, 1, 0, 1);
                chart.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                var terrain = MakeMarker("Terrain", chart);
                terrain.sprite = Resources.Load<Sprite>(career ? "PlayerCareer/Practice/map" : "UI/moba_spectator_map");
                if (career)
                    terrain.color = new Color32(193, 193, 193, 255);

                waveLayer = Rect("Creep Waves", chart, 0, 1, 0, 1);
                towers = CreateMarkers("Towers", "Tower", initial.Towers.Count);
                damagedBars = new List<Rect>(towers.Length);
                inhibitors = new Image[towers.Length];
                for (int i = 0; i < towers.Length; i++)
                {
                    int type = i % LegacyMobaBalance.Towers.Count;
                    if (type is < (int)LegacyMobaTowerType.InhibTowerTop or > (int)LegacyMobaTowerType.InhibTowerBot)
                        continue;
                    int side = initial.Towers[i].Side;
                    var crystal = MakeMarker("Inhibitor", towers[i].transform);
                    crystal.rectTransform.anchorMin = new Vector2(0.11f, 0);
                    crystal.rectTransform.anchorMax = new Vector2(0.89f, 0.42f);
                    crystal.sprite = MobaSprite($"inhib{side + 1}");
                    crystal.transform.SetAsFirstSibling();
                    inhibitors[i] = crystal;
                }
                towerHealth = towers.Select(marker => new MapHealth(marker.transform)).ToArray();
                monsters = CreateMarkers("Camps", "Camp", initial.Monsters.Count);
                monsterHealth = monsters.Select(marker => new MapHealth(marker.transform)).ToArray();
                for (int i = 0; i < monsters.Length; i++)
                {
                    var type = LegacyMobaBalance.Monsters[i % LegacyMobaBalance.Monsters.Count].Type;
                    int index = (int)type;
                    string icon = index < CampNames.Length ? CampNames[index] :
                        type is LegacyMobaMonsterType.BlueSentinel or LegacyMobaMonsterType.RedBrambleback ? "creeps1" : "creeps2";
                    monsters[i].sprite = MobaSprite(icon);
                }

                consumeRings = CreateMarkers("Lane Trades", "Consume", portraits.Length);
                consumeTimes = new float[portraits.Length];
                foreach (var ring in consumeRings)
                {
                    ring.enabled = false;
                    ring.sprite = selectionArt.sprite;
                }
                recalls = CreateMarkers("Recall Rings", "Recall", portraits.Length);
                recallSteps = new int[recalls.Length];
                foreach (var ring in recalls)
                    ring.enabled = false;
                selected = MakeMarker("Selected Hero", chart).rectTransform;
                var selectedImage = selected.GetComponent<Image>();
                selectedImage.sprite = selectionArt.sprite;
                selectedImage.color = selectionArt.color;
                players = CreateMarkers("Heroes", "Hero", portraits.Length);
                badges = new Badge[players.Length];
                heroPortraits = new Image[players.Length];
                heroRoles = new Image[players.Length];
                fallenHeroes = new Image[players.Length];
                heroHealth = new MapHealth[players.Length];
                // Both MobaGame prefabs tint bleed.png per side. The scoreboard already
                // references this same white sprite; the red gradient belongs to neutral bars.
                var playerFill = selectionArt.transform.parent.Find("PlayerInfo/dead").GetComponent<Image>().sprite;
                for (int i = 0; i < players.Length; i++)
                {
                    int side = i / LegacyOpeningMobaTactics.StarterCount;
                    players[i].sprite = MobaSprite($"playerBg{side + 1}");
                    var portrait = Rect("Portrait", players[i].transform, 0.14f, 0.86f, 0.14f, 0.86f).gameObject.AddComponent<Image>();
                    portrait.sprite = portraits[i];
                    portrait.preserveAspect = true;
                    portrait.raycastTarget = false;
                    heroPortraits[i] = portrait;
                    fallenHeroes[i] = MakeMarker("Fallen Hero", players[i].transform);
                    fallenHeroes[i].sprite = MobaSprite("dead");
                    heroHealth[i] = new MapHealth(players[i].transform, playerFill, side);
                    // MobaCorePlayerRender._imgPositionName belongs to the living hero's background.
                    var role = Rect("img_position", players[i].transform, .06f, .94f, 1.12f, 1.46f).gameObject.AddComponent<Image>();
                    role.sprite = MobaSprite(PositionArt[i % PositionArt.Length]);
                    role.preserveAspect = true;
                    role.raycastTarget = false;
                    heroRoles[i] = role;
                }
            }

            internal void Select(int player)
            {
                selectedPlayer = player;
                UpdateSelection();
            }

            internal void MarkEncounter(Vector2Int? tile, Sprite sprite)
            {
                if (tile == null)
                {
                    encounterMarker?.gameObject.SetActive(false);
                    return;
                }
                encounterMarker ??= MakeMarker("Current Encounter", chart);
                encounterMarker.sprite = sprite;
                encounterMarker.gameObject.SetActive(true);
                Place(encounterMarker.rectTransform, tile.Value, 1.8f);
            }

            internal IEnumerator ShowBattleEffect(Vector2Int tile)
            {
                var sprites = Resources.LoadAll<Sprite>("UI/common2");
                var circle = Array.Find(sprites, sprite => sprite.name == "Te-xiao_1");
                var effect = Rect("BattleEffect", chart, 0, 1, 0, 1);
                Place(effect, tile, 1f);
                effect.localScale = Vector3.one * 1.5f;
                var first = MakeMarker("Quan (1)", effect);
                var second = MakeMarker("Quan (2)", effect);
                first.sprite = second.sprite = circle;
                MakeMarker("GanTanHao", effect).sprite = Array.Find(sprites, sprite => sprite.name == "Gantanhao");

                // Warning.anim uses 60 fps, with expanding rings at frames 0–30, 26–50 and 46–60.
                static float Ring(float frame, int start, int end) =>
                    Mathf.Clamp01(frame - start + 1) * Mathf.Lerp(1, 4, (frame - start) / (end - start));
                for (float elapsed = 0; elapsed < 1f; elapsed += Time.unscaledDeltaTime)
                {
                    float frame = elapsed * 60;
                    first.rectTransform.localScale = Vector3.one * (frame < 45
                        ? Ring(frame, 0, 30) * Mathf.Clamp01(31 - frame) : Ring(frame, 46, 60));
                    second.rectTransform.localScale = Vector3.one * Ring(frame, 26, 50);
                    yield return null;
                }
                effect.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(effect.gameObject);
            }

            // MobaCorePlayerRender.TickMove and MobaCoreCreepWaveRender move toward the
            // current tick over TickWaitTime. Work in map anchors so resizing is harmless.
            private static Vector2 Center(RectTransform marker) => (marker.anchorMin + marker.anchorMax) * .5f;

            private void MoveFrom(RectTransform icon, Vector2 start)
            {
                var offset = start - Center(icon);
                if (offset.sqrMagnitude > 1e-10f)
                    movement.Add((icon, icon.anchorMin, icon.anchorMax, offset));
            }

            private void ShowRecalls()
            {
                // basebase.anim: seven sprites, then frames six through one at 12 fps.
                // The original reaches scale 3.5 in four frames. Match the two-tick
                // recall duration at every playback speed without altering the clock.
                recallFrames ??= Enumerable.Range(1, 7)
                    .Select(i => Resources.Load<Sprite>($"UI/moba_backbase{i}")).ToArray();
                for (int i = 0; i < recallSteps.Length; i++)
                {
                    if (recallSteps[i] == 0) continue;
                    float frame = (recallSteps[i] - 1 + progress) * 6f;
                    var ring = recalls[i];
                    ring.sprite = recallFrames[6 - Mathf.Abs(6 - Mathf.FloorToInt(frame))];
                    var icon = players[i].rectTransform;
                    // Original ring: 128 px. Team disc: 73 px at scale 4.
                    float scale = Mathf.Lerp(.035f, 3.5f, frame / 4f) * 128f / (4f * 73f);
                    var radius = (icon.anchorMax - icon.anchorMin) * (.5f * scale);
                    ring.rectTransform.anchorMin = Center(icon) - radius;
                    ring.rectTransform.anchorMax = Center(icon) + radius;
                }
            }

            private void ShowConsumeRings(float elapsed)
            {
                // moba_consume.anim: 1 s loop, alpha 1 -> 0 -> 1. The outer
                // keys have tangents -2/+2 and the middle key has zero slope.
                for (int i = 0; i < consumeRings.Length; i++)
                {
                    var ring = consumeRings[i];
                    if (!ring.enabled) continue;
                    consumeTimes[i] = Mathf.Repeat(consumeTimes[i] + elapsed, 1f);
                    float t = Mathf.PingPong(consumeTimes[i] * 2f, 1f);
                    ring.color = new Color(1, 0, 0, (1f - t) * (1f - t) * (1f + t));
                    var icon = players[i].rectTransform;
                    var radius = (icon.anchorMax - icon.anchorMin) * .59f;
                    ring.rectTransform.anchorMin = Center(icon) - radius;
                    ring.rectTransform.anchorMax = Center(icon) + radius;
                }
            }

            internal void Advance(float fraction, float elapsed = 0f)
            {
                if (movement.Count == 0 && !movingHeroes && !channeling && !consuming) return;
                progress = Mathf.Clamp01(progress + fraction);
                foreach (var step in movement)
                {
                    var offset = step.From * (1f - progress);
                    step.Icon.anchorMin = step.Min + offset;
                    step.Icon.anchorMax = step.Max + offset;
                }
                if (movingHeroes)
                {
                    DrawHeroes();
                    if (progress >= 1f) movingHeroes = false;
                }
                if (channeling) ShowRecalls();
                if (consuming) ShowConsumeRings(elapsed);
                UpdateSelection();
                if (progress >= 1f) movement.Clear();
            }

            internal void Show(LegacyMobaLiveFrame frame, bool advancing = false)
            {
                // Speed changes may shorten a tick. Always start at the preceding tick's
                // endpoint. Seeks, restored views, deaths and new spawns snap immediately.
                Advance(1f);
                progress = 0f;
                channeling = false;
                consuming = false;
                damagedBars.Clear();
                for (int i = 0; i < towers.Length; i++)
                {
                    var tower = frame.Towers[i];
                    int type = i % LegacyMobaBalance.Towers.Count;
                    bool nexus = type == (int)LegacyMobaTowerType.Nexus;
                    int side = tower.Side + 1;
                    towers[i].sprite = MobaSprite(nexus ? $"base{side}" : $"tower{side}{(tower.Health <= 0 ? "dead" : "")}");
                    float size = nexus ? 1.10f : careerMap ? 1.05f : 0.83f;
                    var icon = towers[i].rectTransform;
                    Place(icon, tower.Position, size);
                    towerHealth[i].Show(tower.Health, always: false);
                    if (tower.Health > 0f && tower.Health < 1f)
                    {
                        var at = Vector2.Scale(Center(icon), new Vector2(columns, rows));
                        damagedBars.Add(new Rect(at.x - .56f * size, at.y + .36f * size, 1.12f * size, .3f * size));
                    }
                    if (inhibitors[i] != null)
                        inhibitors[i].gameObject.SetActive(tower.Health > 0);
                }
                for (int i = 0; i < monsters.Length; i++)
                {
                    var monster = frame.Monsters[i];
                    UpdateMarker(monsters[i], monster, i % LegacyMobaBalance.Monsters.Count < CampNames.Length ? 0.78f : 0.46f);
                    monsterHealth[i].Show(monster.Health, always: false);
                }
                for (int i = 0; i < frame.Waves.Count; i++)
                {
                    if (i == waves.Count)
                        waves.Add(MakeMarker($"Wave {i + 1}", waveLayer));
                    var wave = frame.Waves[i];
                    waves[i].sprite = MobaSprite($"creeps{wave.Side + 1}");
                    var offset = new Vector2(wave.Side == 0 ? -0.28f : 0.28f, -0.28f);
                    UpdateMarker(waves[i], wave, 0.35f, offset);
                    if (advancing && previousWaves.TryGetValue(wave.WaveKey, out var origin))
                        MoveFrom(waves[i].rectTransform, origin);
                }
                previousWaves.Clear();
                for (int i = 0; i < frame.Waves.Count; i++)
                    previousWaves[frame.Waves[i].WaveKey] = Center(waves[i].rectTransform);
                for (int i = frame.Waves.Count; i < waves.Count; i++)
                    waves[i].gameObject.SetActive(false);

                occupants.Clear();
                placed.Clear();
                foreach (var hero in frame.Players)
                    if (hero.Health > 0f)
                    {
                        var tile = DisplayTile(hero.Position);
                        occupants[tile] = occupants.GetValueOrDefault(tile) + 1;
                    }
                for (int i = 0; i < players.Length; i++)
                {
                    var hero = frame.Players[i];
                    bool alive = hero.Health > 0f;
                    bool fromChannel = recallSteps[i] != 0;
                    // Backbase calls OnRespawn, which resets the render position. Do
                    // not interpolate a successful recall across the entire map.
                    bool moving = advancing && alive && players[i].enabled && !fromChannel;
                    bool active = hero.Recalling && alive;
                    recallSteps[i] = !active ? 0 : !advancing || fromChannel ? 2 : 1;
                    recalls[i].enabled = active;
                    channeling |= active;
                    if (!advancing || !consumeRings[i].enabled)
                        consumeTimes[i] = 0f;
                    consumeRings[i].enabled = alive && hero.Consuming;
                    consuming |= consumeRings[i].enabled;
                    players[i].enabled = alive;
                    heroPortraits[i].enabled = alive;
                    heroRoles[i].enabled = alive;
                    fallenHeroes[i].enabled = !alive;
                    heroHealth[i].Show(hero.Health, always: true);
                    var tile = DisplayTile(hero.Position);
                    int index = placed.GetValueOrDefault(tile);
                    if (alive) placed[tile] = index + 1;
                    PlaceHero(ref badges[i], tile, alive ? occupants[tile] : 0, index, moving);
                }

                if (!movingHeroes) DrawHeroes();
                if (movingHeroes || movement.Count > 0 || channeling || consuming) Advance(0f);
                else UpdateSelection();
            }

            private void UpdateSelection()
            {
                var active = players[selectedPlayer];
                selected.gameObject.SetActive(active.enabled);
                selected.anchorMin = active.rectTransform.anchorMin;
                selected.anchorMax = active.rectTransform.anchorMax;
            }

            private sealed class MapHealth
            {
                private static Sprite healthSprite, frameSprite;
                private readonly Image frame, health;

                internal MapHealth(Transform unit, Sprite playerFill = null, int side = 0)
                {
                    healthSprite ??= Resources.Load<Sprite>("UI/moba_live_health");
                    frameSprite ??= Resources.Load<Sprite>("UI/moba_live_health_frame");
                    frame = Rect("HPBar", unit, -0.06f, 1.06f, 0.86f, 1.16f).gameObject.AddComponent<Image>();
                    frame.raycastTarget = false;
                    health = Rect("hp", frame.transform, 0.10f, 0.90f, 0.24f, 0.76f).gameObject.AddComponent<Image>();
                    health.sprite = playerFill != null ? playerFill : healthSprite;
                    if (playerFill != null)
                        health.color = side == 0
                            ? new Color(.07915227f, .22249669f, .89705884f)
                            : new Color(.92941177f, .29803923f, 0f);
                    health.type = Image.Type.Filled;
                    health.fillMethod = Image.FillMethod.Horizontal;
                    health.raycastTarget = false;
                    frame.sprite = frameSprite;
                }

                internal void Show(float fraction, bool always)
                {
                    frame.gameObject.SetActive(fraction > 0 && (always || fraction < 1));
                    health.fillAmount = fraction;
                }
            }

            private void UpdateMarker(Image image, Marker marker, float size, Vector2 offset = default)
            {
                bool alive = marker.Health > 0f;
                image.gameObject.SetActive(alive);
                if (alive)
                    Place(image.rectTransform, marker.Position, size, offset);
            }

            private Image[] CreateMarkers(string layer, string label, int count)
            {
                var container = Rect(layer, chart, 0, 1, 0, 1);
                var images = new Image[count];
                for (int i = 0; i < count; i++)
                    images[i] = MakeMarker($"{label} {i + 1}", container);
                return images;
            }

            private static Image MakeMarker(string name, Transform parent)
            {
                var image = Rect(name, parent, 0, 1, 0, 1).gameObject.AddComponent<Image>();
                image.preserveAspect = true;
                image.raycastTarget = false;
                return image;
            }

            private Vector2Int DisplayTile(Vector2Int tile)
            {
                // Group by the visible fountain, including heroes already on the first lane tile.
                if (tile == Vector2Int.zero)
                    return Vector2Int.one;
                return tile.x == columns - 1 && tile.y == rows - 1 ? tile - Vector2Int.one : tile;
            }

            private void PlaceHero(ref Badge badge, Vector2Int tile, int count, int index, bool moving)
            {
                badge.Fallen = count == 0;
                if (badge.Fallen)
                {
                    badge.To = (Vector2)tile + Vector2.one * .5f;
                    return;
                }
                // Clamp a stack as one unit so the edge never collapses two badges onto one another.
                int width = Mathf.CeilToInt(Mathf.Sqrt(count));
                int height = (count + width - 1) / width;
                float size = count == 1 ? 1.30f : count == 2 ? 0.96f : 0.80f;
                float dx = size * 1.16f, dy = size * 1.52f;
                float spanX = (width - 1) * dx * .5f, spanY = (height - 1) * dy * .5f;
                float x = Mathf.Clamp(tile.x + .5f, spanX + dx * .5f, columns - spanX - dx * .5f);
                float y = Mathf.Clamp(tile.y + .5f, spanY + size * .5f, rows - spanY - size);
                var center = new Vector2(x + index % width * dx - spanX, y + index / width * dy - spanY);
                // Ease into a small clearance above/below a damaged tower bar with the regular tween.
                foreach (var bar in damagedBars)
                {
                    float offset = center.y + .79f * size - bar.center.y;
                    float clearance = .19f * size + bar.height * .5f;
                    if (Mathf.Abs(center.x - bar.center.x) < bar.width * .5f + .46f * size &&
                        Mathf.Abs(offset) < clearance)
                        center.y += Mathf.Sign(offset) * clearance - offset;
                }
                badge.From = moving ? badge.To : center;
                badge.FromSize = moving ? badge.ToSize : size;
                badge.To = center;
                badge.ToSize = size;
                movingHeroes |= badge.From != center || badge.FromSize != size;
            }

            // Work in map tiles, independent of canvas scale. Always start from the unadjusted
            // tween, never from last frame's separation, so pauses and rewinds cannot accumulate drift.
            private void DrawHeroes()
            {
                for (int i = 0; i < badges.Length; ++i)
                {
                    ref var a = ref badges[i];
                    if (a.Fallen) continue;
                    a.Center = Vector2.Lerp(a.From, a.To, progress);
                    a.Size = Mathf.Lerp(a.FromSize, a.ToSize, progress);
                    for (int j = 0; j < i; ++j)
                    {
                        ref var b = ref badges[j];
                        if (b.Fallen) continue;
                        var d = a.Center - b.Center;
                        // HPBar spans 1.12 diameters; img_position reaches .96 above the center.
                        float fit = Mathf.Max(.8f, Mathf.Max(Mathf.Abs(d.x) / 1.16f, Mathf.Abs(d.y) / 1.52f));
                        a.Size = Mathf.Min(a.Size, fit);
                        b.Size = Mathf.Min(b.Size, fit);
                        // Give crossing paths a small sideways arc instead of swapping sides in one frame.
                        var start = a.From - b.From;
                        var finish = a.To - b.To;
                        if (progress > 0 && progress < 1 && Vector2.Dot(start, finish) < 0)
                        {
                            var normal = Vector2.Perpendicular(finish - start).normalized;
                            float side = Vector2.Dot(start, normal);
                            float bend = Mathf.Max(0, .82f - Mathf.Abs(side)) * Mathf.Sign(side);
                            var arc = normal * (bend * 2f * progress * (1f - progress));
                            a.Center += arc;
                            b.Center -= arc;
                        }
                    }
                }
                SeparateHeroes();
                var scale = new Vector2(1f / columns, 1f / rows);
                for (int i = 0; i < badges.Length; ++i)
                {
                    ref var badge = ref badges[i];
                    if (badge.Fallen) PlaceFallen(i);
                    var icon = players[i].rectTransform;
                    var half = Vector2.one * (.5f * badge.Size);
                    icon.anchorMin = Vector2.Scale(badge.Center - half, scale);
                    icon.anchorMax = Vector2.Scale(badge.Center + half, scale);
                }
            }

            private void SeparateHeroes()
            {
                for (int i = 0; i < badges.Length; ++i)
                    if (!badges[i].Fallen) ClampBadge(ref badges[i]);
                // Adjacent stacks can touch even at the smallest existing stack scale.
                // Most frames need only one pass. Limit the work even for ten champions at a corner.
                for (int pass = 0; pass < 48; pass++)
                {
                    bool separated = false;
                    for (int i = 0; i < badges.Length; ++i)
                    {
                        ref var a = ref badges[i];
                        if (a.Fallen) continue;
                        for (int j = 0; j < i; ++j)
                        {
                            ref var b = ref badges[j];
                            if (b.Fallen) continue;
                            var d = a.Center - b.Center;
                            float w = .58f * (a.Size + b.Size);
                            float h = .52f * (a.Size + b.Size) + .48f * (d.y > 0 ? b.Size : a.Size);
                            float gap = Mathf.Max(Mathf.Abs(d.x) / w, Mathf.Abs(d.y) / h);
                            if (gap >= .999f) continue;
                            var shift = gap < .001f ? Vector2.right * w : d * (1f / gap - 1f);
                            a.Center += shift * .5f;
                            b.Center -= shift * .5f;
                            ClampBadge(ref a);
                            ClampBadge(ref b);
                            separated = true;
                        }
                    }
                    if (!separated) break;
                }
            }

            private void ClampBadge(ref Badge badge)
            {
                badge.Center.x = Mathf.Clamp(badge.Center.x, .58f * badge.Size, columns - .58f * badge.Size);
                badge.Center.y = Mathf.Clamp(badge.Center.y, .5f * badge.Size, rows - badge.Size);
            }

            private void PlaceFallen(int index)
            {
                // Keep living champions in place. Move only overlapping crosses to nearby free space.
                ref var badge = ref badges[index];
                badge.Size = .84f;
                for (int radius = 0; radius <= 8; radius++)
                for (int y = -radius; y <= radius; y++)
                for (int x = -radius; x <= radius; x++)
                {
                    if (Mathf.Abs(x) + Mathf.Abs(y) != radius) continue;
                    var point = badge.To + new Vector2(x, y) * .6f;
                    if (point.x < .42f || point.x > columns - .42f || point.y < .42f || point.y > rows - .42f)
                        continue;
                    bool free = true;
                    for (int j = 0; j < badges.Length; ++j)
                    {
                        ref var other = ref badges[j];
                        if (other.Fallen && j >= index) continue;
                        var d = point - other.Center;
                        if (Mathf.Abs(d.x) >= .44f + .56f * other.Size || d.y <= -.44f - .5f * other.Size ||
                            d.y >= .44f + (other.Fallen ? .5f : .96f) * other.Size) continue;
                        free = false;
                        break;
                    }
                    if (!free) continue;
                    badge.Center = point;
                    return;
                }
                badge.Center = badge.To;
            }

            private void Place(RectTransform marker, Vector2Int tile, float size, Vector2 offset = default)
            {
                float half = size * 0.5f;
                float x = Mathf.Clamp(tile.x + 0.5f + offset.x, half, columns - half);
                float y = Mathf.Clamp(tile.y + 0.5f + offset.y, half, rows - half);
                marker.anchorMin = new Vector2((x - half) / columns, (y - half) / rows);
                marker.anchorMax = new Vector2((x + half) / columns, (y + half) / rows);
            }
        }

        private static RectTransform Rect(string name, Transform parent, float left, float right, float bottom, float top)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }
    }
}
