using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using Object = UnityEngine.Object;
using Instruction = ESportsClub.Club.LegacyOpeningMobaTactics.Instruction;
using Position = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;
using Lane = ESportsClub.Simulation.LegacyMobaLane;

namespace ESportsClub.Editor
{
    internal static class LegacyMobaSpectatorValidation
    {
        private const string Controls = "UIMobaGameController/bg/";
        private const string Clock = "GameScoreBoard/stat/Time";
        private const string Feed = "GameLogger/Scroll View/Viewport/Content/TextMeshPro Text";
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        private const int CustomMask = (1 << 10) | (1 << 2) | (1 << 8);
        private static readonly Lane[] DefaultLanes = { Lane.TopLane, Lane.MidLane, Lane.MidLane, Lane.BotLane, Lane.BotLane };
        private static readonly Lane[] SelectedLanes = { Lane.BotLane, Lane.MidLane, Lane.TopLane, Lane.MidLane, Lane.BotLane };

        internal static IEnumerator Run()
        {
            foreach (bool applyTactics in new[] { false, true })
            {
                var match = RunMatch(applyTactics);
                try
                {
                    while (match.MoveNext())
                        yield return match.Current;
                }
                finally
                {
                    (match as IDisposable)?.Dispose();
                }
            }
        }

        private static IEnumerator RunMatch(bool applyTactics)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Spectator Probe", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, gameSeed: 17729, unitySeed: 38467);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.ConfirmTeam();
            var date = new DateTime(2017, 2, 3);
            var fixture = league.GetDuePlayerFixture(date, _ => false);
            var teamTactics = league.Teams.Single(team => team.Id == fixture.Team1Id).MobaTactics;
            teamTactics.SetInstructionOption(Instruction.MidGank, 0);
            int originalRoam = teamTactics.GetInstruction(Instruction.JungleGank);
            var canvas = new GameObject("Spectator Test Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
            try
            {
                home.Show(league);
                home.EnableNativeMobaMatchRunner();
                Require(home.TryShowMatchDay(date, _ => false), "Open the first league BO1 for the spectator probe.");
                var prepare = Bound<Button>(home.GetComponentInChildren<LegacyOpeningMobaOverview>(), "startMatch");
                Click(prepare);
                Click(prepare);
                Click(prepare);
                var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
                typeof(LegacyOpeningMobaDraftBoard).GetField("random", Fields).SetValue(board, new System.Random(1729));
                var draft = (LegacyOpeningMobaDraft)typeof(LegacyOpeningMobaDraftBoard).GetField("draft", Fields).GetValue(board);
                typeof(LegacyOpeningMobaDraft).GetField("simulationSeed", Fields).SetValue(draft, 1729);
                var start = Bound<Button>(board, "pass");
                Click(start);
                if (applyTactics)
                {
                    ValidateDefenceScheduling(draft.CreateMatchInput(1729));
                    ValidateCustomRouting(draft.CreateMatchInput(1729));
                }
                Click(start);

                Transform spectator = null;
                double until = Time.realtimeSinceStartupAsDouble + 5;
                while ((spectator = ActiveSpectator(home)) == null && Time.realtimeSinceStartupAsDouble < until)
                    yield return null;
                Require(spectator != null && home.IsMobaMatchRunning && !start.IsInteractable(),
                    "The original Start Match control must switch to the live spectator and lock the draft.");
                var map = spectator.Find("Map Area/Battlefield");
                var heroMarkers = map.Find("Heroes");
                Canvas.ForceUpdateCanvases();
                var mapRect = ((RectTransform)map).rect;
                Require(map.Find("Terrain").GetComponent<Image>().sprite == Resources.Load<Sprite>("UI/moba_spectator_map") &&
                    map.Find("Towers").childCount == 20 && heroMarkers.childCount == 10 &&
                    Mathf.Abs(mapRect.width - mapRect.height) < 1f &&
                    spectator.Find("PlayerInfo/champion").GetComponent<Image>().sprite != null &&
                    spectator.Find("PlayerInfoRed (4)/champion (1)").GetComponent<Image>().sprite != null,
                    "The spectator must show the actual square map with the original map artwork, towers and both drafted lineups.");

                var heroHealth = heroMarkers.Find("Hero 1/HPBar");
                Require(heroHealth.GetComponent<Image>().sprite != null &&
                    heroHealth.Find("hp").GetComponent<Image>().sprite != null &&
                    heroHealth.gameObject.activeInHierarchy &&
                    !map.Find("Towers/Tower 1/HPBar").gameObject.activeSelf,
                    "The original hero health art must render at full health, while undamaged tower bars remain hidden.");

                var pause = spectator.Find(Controls + "Btn_Play").GetComponent<Button>();
                Click(pause);
                var timer = spectator.Find(Clock).GetComponent<Text>();
                string pausedAt = timer.text;
                double remainPausedUntil = Time.realtimeSinceStartupAsDouble + 0.65;
                while (Time.realtimeSinceStartupAsDouble < remainPausedUntil)
                    yield return null;
                Require(timer.text == pausedAt && league.GetMobaResult(fixture) == null &&
                    pause.image.sprite.name == "btn_play",
                    "Pausing must stop the real match clock without settling the fixture.");

                var selected = spectator.Find("PlayerInfoRed (4)");
                Click(selected.GetComponent<Button>());
                var heroToggle = spectator.Find("Spectator Ability/ToggleGroup/hero").GetComponent<Toggle>();
                heroToggle.isOn = true;
                Require(selected.Find("selected").gameObject.activeInHierarchy &&
                    spectator.Find("Spectator Ability/HeroAbility/Image").gameObject.activeInHierarchy,
                    "Selecting the red support must update the original row selection and hero attributes.");
                Click(spectator.Find(Controls + "BTN/Btn_Economic").GetComponent<Button>());
                var economy = spectator.Find("Spectator Economy");
                Require(economy != null && economy.gameObject.activeInHierarchy,
                    "Economy must open the original popup over the paused match.");
                Click(economy.Find("CloseBtn").GetComponent<Button>());
                Click(spectator.Find(Controls + "BTN/Btn_Statistic").GetComponent<Button>());
                var statistics = spectator.Find("Spectator Statistics");
                Require(statistics != null && statistics.gameObject.activeInHierarchy,
                    "Statistics must open the original damage popup.");
                Click(statistics.Find("CloseBtn").GetComponent<Button>());
                Require(timer.text == pausedAt && pause.image.sprite.name == "btn_play",
                    "Closing a details popup must leave the match paused.");

                var oldTacticsButton = spectator.Find(Controls + "BTN/Btn_Tactic").GetComponent<Button>();
                SetLiveOrders(spectator, applyTactics);
                Require(!oldTacticsButton.IsInteractable() &&
                    spectator.Find(Controls + "PauseText").GetComponent<Text>().text == "05:00后可以再次调整" &&
                    teamTactics.GetInstruction(Instruction.JungleGank) == originalRoam,
                    "Closing the original tactics pause starts the cooldown without changing the saved club during play.");
                home.gameObject.SetActive(false);
                home.gameObject.SetActive(true);
                Require(!home.IsMobaMatchRunning && ActiveSpectator(home) == null && start.IsInteractable() &&
                    league.GetMobaResult(fixture) == null && board.gameObject.activeInHierarchy,
                    "Disabling the live view must discard the running simulation and restore the same draft for retry.");
                Click(start);
                until = Time.realtimeSinceStartupAsDouble + 5;
                while ((spectator = ActiveSpectator(home)) == null && Time.realtimeSinceStartupAsDouble < until)
                    yield return null;
                Require(spectator != null && spectator.Find(Clock).GetComponent<Text>().text == "01:00",
                    "Retry must create a new spectator at the original opening clock.");
                var tacticsButton = spectator.Find(Controls + "BTN/Btn_Tactic").GetComponent<Button>();
                Require(tacticsButton.IsInteractable() && teamTactics.GetInstruction(Instruction.JungleGank) == originalRoam,
                    "A canceled match must reset the live-only tactics and cooldown.");
                if (applyTactics)
                    SetLiveOrders(spectator, confirm: true);
                var speed = spectator.Find(Controls + "Btn_PlaySpeed").GetComponent<Button>();
                for (int step = 0; step < 3; step++)
                    Click(speed);
                Require(speed.transform.Find("Text").GetComponent<Text>().text == "X4",
                    "The playback rate must cycle through the original speed levels.");

                var marker = (RectTransform)spectator.Find("Map Area/Battlefield/Heroes/Hero 1");
                Vector2 initialPosition = marker.anchorMin;
                var blueScore = spectator.Find("GameScoreBoard/stat/kill/kill1").GetComponent<Text>();
                var redScore = spectator.Find("GameScoreBoard/stat/kill/kill2").GetComponent<Text>();
                until = Time.realtimeSinceStartupAsDouble + 10;
                while (redScore.text != "2" && Time.realtimeSinceStartupAsDouble < until)
                    yield return null;
                Require(marker.anchorMin != initialPosition && blueScore.text == "1" &&
                    redScore.text == "2" && int.Parse(spectator.Find("PlayerInfo/eco/txt_tip").GetComponent<Text>().text) > 0 &&
                    spectator.Find(Feed).GetComponent<TextMeshProUGUI>().text.Contains("次击杀") &&
                    spectator.Find("Map Area/Battlefield/Creep Waves").childCount > 0,
                    "Observed movement, lane waves, economy and combat must report actual live match state.");

                var feed = spectator.Find(Feed).GetComponent<TextMeshProUGUI>();
                var liveClock = spectator.Find(Clock).GetComponent<Text>();
                bool blueGank = false;
                until = Time.realtimeSinceStartupAsDouble + 5;
                while (string.CompareOrdinal(liveClock.text, "04:00") < 0 && Time.realtimeSinceStartupAsDouble < until)
                {
                    blueGank |= feed.text.Contains("Spectator Probe · 中路支援集结");
                    yield return null;
                }
                Require(string.CompareOrdinal(liveClock.text, "04:00") >= 0 && blueGank != applyTactics,
                    "Both confirmed self-focus orders must cancel the original scheduled blue gank at 03:57.");
                if (applyTactics)
                {
                    Require(!tacticsButton.IsInteractable() && spectator.Find(Controls + "PauseText").GetComponent<Text>().text == "02:00后可以再次调整" &&
                        teamTactics.GetInstruction(Instruction.JungleGank) == originalRoam,
                        "The tactics cooldown must use the game clock and leave the unfinished match uncommitted.");
                    until = Time.realtimeSinceStartupAsDouble + 5;
                    while (!tacticsButton.IsInteractable() && Time.realtimeSinceStartupAsDouble < until)
                        yield return null;
                    Require(tacticsButton.IsInteractable() && string.CompareOrdinal(liveClock.text, "06:00") >= 0,
                        "The original five game-minute tactics cooldown must expire while playing.");
                    Click(tacticsButton);
                    var panel = spectator.Find("Live Tactics/Tactics Panel");
                    var attack = panel.Find("Late/Attack");
                    var routing = attack.Find("CustomPanel");
                    var bot = routing.Find("Bot/Positions/Position 0").GetComponent<Toggle>();
                    Require(routing.gameObject.activeInHierarchy && bot.isOn,
                        "Reopening confirmed tactics must show the active custom routing and the selected bottom lane.");
                    attack.Find("Toggles/Common").GetComponent<Toggle>().isOn = true;
                    Require(!routing.gameObject.activeInHierarchy, "Switching to common orders must hide custom lane choices.");
                    attack.Find("Toggles/Custom").GetComponent<Toggle>().isOn = true;
                    Require(routing.gameObject.activeInHierarchy && bot.isOn,
                        "Re-enabling custom routing must retain its last position assignments.");
                    routing.Find("Top/Positions/Position 0").GetComponent<Toggle>().isOn = true;
                    Require(!bot.isOn, "A player can be assigned to only one lane in the original custom panel.");
                    panel.Find("Early/Gank/Jungle/Dropdown").GetComponent<Dropdown>().value = 0;
                    CancelLiveOrders(spectator.Find("Live Tactics"));
                }

                Click(spectator.Find(Controls + "Btn_Play").GetComponent<Button>());
                string pausedClock = liveClock.text;
                var finish = spectator.Find(Controls + "Btn_Finish").GetComponent<Button>();
                Click(finish);
                var transition = spectator.Find("UIFinishMatch");
                var finishBoard = (RectTransform)transition.Find("GameBoard");
                var progress = finishBoard.Find("progress").GetComponent<Slider>();
                Require(transition.gameObject.activeInHierarchy && finishBoard.anchoredPosition.y == 277 && progress.value == 0 &&
                    finishBoard.Find("txt_team1").GetComponent<Text>().text == league.PlayerClub.Name &&
                    finishBoard.Find("txt_team2").GetComponent<Text>().text.Length != 0 &&
                    finishBoard.Find("players_team1").childCount == 5 && finishBoard.Find("players_team1 (1)").childCount == 5 &&
                    finishBoard.Find("txt_hintInfo").GetComponent<Text>().text.StartsWith("技巧与提示：") &&
                    !finish.IsInteractable() && !tacticsButton.IsInteractable() && league.GetMobaResult(fixture) == null,
                    "Finish must open the original team and roster loading prefab before settlement.");
                finish.onClick.Invoke();
                Require(spectator.Cast<Transform>().Count(child => child.name == "UIFinishMatch") == 1,
                    "Repeated finish input must retain just one transition.");
                double transitionStart = Time.unscaledTimeAsDouble;
                while (Time.unscaledTimeAsDouble - transitionStart < 0.4)
                    yield return null;
                Require(liveClock.text == pausedClock && finishBoard.anchoredPosition.y < 277 && progress.value == 0 &&
                    home.IsMobaMatchRunning && league.GetMobaResult(fixture) == null,
                    "A paused match must retain its real tick while the board moves before the original fast-forward delay.");
                until = Time.realtimeSinceStartupAsDouble + 10;
                while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < until)
                    yield return null;
                var result = league.GetMobaResult(fixture);
                Require(result != null && result.Seed == 1729 &&
                    ActiveSpectator(home) == null && home.transform.Find("MOBA Result").gameObject.activeInHierarchy,
                    "Finishing a paused match must run the rest of the same match and open its actual scorecard.");
                if (!applyTactics)
                    Require(result.FinishedTick == 578 && result.WinnerSide == 0 && result.Player.Kills == 14 &&
                        result.Opponent.Kills == 8 && result.Player.Towers == 6 &&
                        teamTactics.GetInstruction(Instruction.JungleGank) == originalRoam,
                        "The match without changed tactics must keep the original BO1 result.");
                else
                    ValidateSavedTactics(league, date, fixture.Team1Id);
                var replay = ValidateReplay(home, league, date, result);
                while (replay.MoveNext())
                    yield return replay.Current;
                Debug.Log(applyTactics
                    ? "Live tactics passed confirm/cancel, original game-time cooldown, gank suppression, defence scheduling, custom routing and save round trip."
                    : "Native spectator passed pacing, cancellation/retry, live-map combat and true quick settlement.");
            }
            finally
            {
                home.gameObject.SetActive(false);
                Object.Destroy(canvas);
            }
        }

        private static void SetLiveOrders(Transform spectator, bool confirm)
        {
            Click(spectator.Find(Controls + "BTN/Btn_Tactic").GetComponent<Button>());
            var dialog = spectator.Find("Live Tactics");
            var panel = dialog.Find("Tactics Panel");
            var midGank = panel.Find("Early/Gank/Mid/Dropdown").GetComponent<Dropdown>();
            Require(panel.gameObject.activeInHierarchy &&
                !spectator.Find(Controls + "Btn_Finish").GetComponent<Button>().IsInteractable() &&
                midGank.options.Count == 4 && midGank.options[0].text == "游走上路",
                "The original tactics pause locks playback and omits the self-lane option for mid.");
            panel.Find("Early/Gank/Jungle/Dropdown").GetComponent<Dropdown>().value = 4;
            midGank.value = 3;
            panel.Find("Early/Lane/Top/Dropdown").GetComponent<Dropdown>().value = 0;
            panel.Find("Late/Defense/Dropdown").GetComponent<Dropdown>().value = 2;
            var attack = panel.Find("Late/Attack");
            var routing = attack.Find("CustomPanel");
            Require(!routing.gameObject.activeInHierarchy, "The original common mode hides per-position controls.");
            attack.Find("Toggles/Custom").GetComponent<Toggle>().isOn = true;
            routing.Find("Bot/Positions/Position 0").GetComponent<Toggle>().isOn = true;
            var jungle = routing.Find("Bot/Positions/Position 1").GetComponent<Toggle>();
            jungle.isOn = true;
            jungle.isOn = false;
            routing.Find("Top/Positions/Position 2").GetComponent<Toggle>().isOn = true;
            routing.Find("Mid/Positions/Position 3").GetComponent<Toggle>().isOn = true;
            if (confirm)
                Click(dialog.Find("Button_OK").GetComponent<Button>());
            else
                CancelLiveOrders(dialog);
        }

        private static void CancelLiveOrders(Transform tactics)
        {
            Click(tactics.Find("Button_Cancel").GetComponent<Button>());
            var confirm = tactics.Find("Cancel Confirmation/Animation/btn/btnConfirm").GetComponent<Button>();
            Require(confirm.gameObject.activeInHierarchy && tactics.gameObject.activeInHierarchy,
                "Canceling an edit must ask for confirmation before discarding the draft orders.");
            Click(confirm);
        }

        private static IEnumerator ValidateReplay(LegacyOpeningHomeView home, LegacyOpeningLeague league,
            DateTime date, LegacyOpeningMobaResult result)
        {
            var checkpoint = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", Fields)
                .Invoke(league, new object[] { date });
            var saved = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
            var (restored, _) = ((LegacyOpeningLeague, DateTime))saved.GetType().GetMethod("Restore", Fields).Invoke(saved, null);
            typeof(LegacyOpeningHomeView).GetMethod("Show", Fields, null,
                new[] { typeof(LegacyOpeningLeague), typeof(DateTime) }, null).Invoke(home, new object[] { restored, date });
            var fixture = (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague).GetMethod("GetScheduledPlayerFixture", Fields)
                .Invoke(restored, new object[] { date });
            Click(Bound<Button>(home, "dateButton"));
            Click(ArchiveButton("Open Match Archive"));
            var row = home.GetComponentsInChildren<Text>().Single(item => item.name == "Archive Game 0");
            Require(row.text.Contains(date.ToString("yyyy-MM-dd")) &&
                row.text.Contains($"{result.Player.Kills} : {result.Opponent.Kills}"),
                "The history must match the restored date and actual MOBA kills.");
            Click(ArchiveButton("Archive Year"));
            Click(ArchiveButton("Archive Filter Replays"));
            Click(ArchiveButton("Archive Competition"));
            Require(row.gameObject.activeInHierarchy, "The actual recording must match the year, league and has-replay filters.");
            Click(ArchiveButton("Archive Competition"));
            Require(!row.gameObject.activeInHierarchy, "A regular league result must be excluded by the cup filter.");
            for (int step = 0; step < 3; step++)
                Click(ArchiveButton("Archive Competition"));
            Click(ArchiveButton("Archive Watch 0"));
            var resultPage = home.transform.Find("MOBA Result/Result Panel");

            Button ArchiveButton(string name) => home.GetComponentsInChildren<Button>().Single(button => button.name == name);
            Transform overlay = null;
            Scrollbar bar = null;
            double until = Time.realtimeSinceStartupAsDouble + 10;
            while (bar == null && Time.realtimeSinceStartupAsDouble < until)
            {
                overlay = ActiveSpectator(home);
                bar = overlay?.Find("Progress/Slider")?.GetComponent<Scrollbar>();
                if (bar == null)
                    yield return null;
            }
            Require(bar != null && !overlay.Find(Controls + "BTN/Btn_Tactic").GetComponent<Button>().IsInteractable(),
                "Playback must rebuild the recorded simulation and disable live tactical orders.");
            var pause = overlay.Find(Controls + "Btn_Play").GetComponent<Button>();
            Click(pause);
            var clock = overlay.Find(Clock).GetComponent<Text>();
            var feed = overlay.Find(Feed).GetComponent<TextMeshProUGUI>();
            bar.value = 1f;
            Require(clock.text == $"{result.FinishedTick * 3 / 60:00}:{result.FinishedTick * 3 % 60:00}" &&
                overlay.Find("GameScoreBoard/stat/kill/kill1").GetComponent<Text>().text == result.Player.Kills.ToString(),
                "Seeking to the end must expose the exact saved finish tick and kills.");
            bar.value = 0f;
            Require(clock.text == "01:00" && !feed.text.Contains("次击杀"),
                "Rewinding to the beginning must rewind the clock and remove future log entries.");
            Click(overlay.Find(Controls + "Btn_Finish").GetComponent<Button>());
            Require(ActiveSpectator(home) == null && resultPage.gameObject.activeInHierarchy &&
                restored.GetMobaGames(fixture).Count == 1,
                "Leaving a replay returns to the scorecard without settling the game again.");
            Debug.Log("Original replay progress passed history filters, checkpoint restore, exact final score, rewind, and exit without settlement.");
        }


        private static void ValidateSavedTactics(LegacyOpeningLeague league, DateTime date, int teamId)
        {
            var checkpoint = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", Fields)
                .Invoke(league, new object[] { date });
            string json = JsonUtility.ToJson(checkpoint);
            var saved = JsonUtility.FromJson(json, checkpoint.GetType());
            var (restored, _) = ((LegacyOpeningLeague, DateTime))saved.GetType().GetMethod("Restore", Fields).Invoke(saved, null);
            foreach (var state in new[] { league, restored })
            {
                var tactics = state.Teams.Single(team => team.Id == teamId).MobaTactics;
                Require(tactics.GetInstruction(Instruction.JungleGank) == 4 && tactics.GetInstruction(Instruction.MidGank) == 4 &&
                    tactics.GetInstruction(Instruction.TopAttitude) == 0 && tactics.GetInstruction(Instruction.DefenceAttitude) == 2,
                    "Match settlement and reload must retain only the confirmed live tactics.");
            }
            Require(json.Contains(",\"mobaCustomLanes\":true") && json.Contains($",\"mobaCustomLaneMask\":{CustomMask}") &&
                ReadLanePlan(restored.Teams.Single(team => team.Id == teamId).MobaTactics).Equals(
                    ReadLanePlan(league.Teams.Single(team => team.Id == teamId).MobaTactics)),
                "Settlement and reload must retain the exact confirmed routing mode and original bit mask.");
            string oldJson = json.Replace(",\"mobaDefenceAttitude\":2", string.Empty)
                .Replace(",\"mobaCustomLanes\":true", string.Empty)
                .Replace($",\"mobaCustomLaneMask\":{CustomMask}", string.Empty);
            Require(oldJson.Length < json.Length, "The tactics compatibility probe must omit the newly saved fields.");
            var old = JsonUtility.FromJson(oldJson, checkpoint.GetType());
            var (oldLeague, _) = ((LegacyOpeningLeague, DateTime))old.GetType().GetMethod("Restore", Fields).Invoke(old, null);
            var oldTactics = oldLeague.Teams.Single(team => team.Id == teamId).MobaTactics;
            Require(oldTactics.GetInstruction(Instruction.DefenceAttitude) == 0 &&
                ReadLanePlan(oldTactics).Equals(CreateLanePlan(enabled: false, mask: 0)),
                "Old checkpoints must use conservative defence and default automated routing.");
        }

        private static void ValidateDefenceScheduling(LegacyOpeningMobaMatchInput input)
        {
            var (runtime, match) = CreateRuntime(input);
            Require(runtime.GetSide(0).DefenseAttitude == 0, "An unchanged club must keep the original conservative defence.");
            var orders = input.Player.TeamInstructions.Concat(new[] { 2 }).ToArray();
            ApplyLiveOrders(runtime, orders, enabled: true);
            Require(runtime.GetSide(0).DefenseAttitude == 2, "The live instruction must reach the native scheduler's team state.");

            match.Events.RecordEscape(2);
            match.Events.TowerDestroyed(0, LegacyMobaTowerType.InnerTowerTop);
            var combat = match.Events.PendingEvents.Single(action => action.Type == LegacyMobaEventType.Combat);
            Require(match.Events.Phase == LegacyMobaEventPhase.Late && match.Events.InferiorSide == 0 &&
                combat.AttackingSide == 1 && combat.Defenders.Count == 5,
                "The original aggressive late defence requires all five players in the scheduled fight.");
            Require(HasLanes(runtime, 0, DefaultLanes) && HasLanes(runtime, 1, DefaultLanes),
                "The player's custom routes must not override the stronger opponent's lanes.");
        }

        private static void ValidateCustomRouting(LegacyOpeningMobaMatchInput input)
        {
            var (runtime, match) = CreateRuntime(input);
            var orders = input.Player.TeamInstructions.Concat(new[] { 0 }).ToArray();
            ApplyLiveOrders(runtime, orders, enabled: true);
            var earlyLanes = new[] { Lane.TopLane, Lane.None, Lane.MidLane, Lane.BotLane, Lane.BotLane };
            match.AdvanceTick();
            Require(match.Events.Phase == LegacyMobaEventPhase.Early && HasLanes(runtime, 0, earlyLanes),
                "An early custom plan must preserve the original opening lane assignments and jungling.");
            while (match.Events.Phase == LegacyMobaEventPhase.Early && match.AdvanceTick()) { }
            Require(match.Events.Phase == LegacyMobaEventPhase.Middle && HasLanes(runtime, 0, earlyLanes),
                "Custom lane assignments must stay inactive during the middle phase.");
            while (!match.Events.InLate && match.AdvanceTick()) { }
            Require(match.Events.Phase == LegacyMobaEventPhase.Late && match.Events.InferiorSide == 1 &&
                HasLanes(runtime, 0, SelectedLanes) && HasLanes(runtime, 1, SelectedLanes),
                "During ordinary late play, both teams must follow the advantageous blue plan by position.");
            ApplyLiveOrders(runtime, orders, enabled: false);
            Require(HasLanes(runtime, 0, DefaultLanes) && HasLanes(runtime, 1, DefaultLanes),
                "Switching back to the original automatic mode must refresh both teams immediately.");
            ApplyLiveOrders(runtime, orders, enabled: true);
            Require(HasLanes(runtime, 0, SelectedLanes) && HasLanes(runtime, 1, SelectedLanes),
                "Re-enabling the same plan mid-match must restore the selected routes without changing inferiority.");

            match.Events.TowerDestroyed(1, LegacyMobaTowerType.InhibTowerBot);
            Require(match.Events.DeepLate &&
                HasLanes(runtime, 0, Lane.BotLane, Lane.BotLane, Lane.BotLane, Lane.BotLane, Lane.BotLane) &&
                HasLanes(runtime, 1, Lane.TopLane, Lane.BotLane, Lane.MidLane, Lane.BotLane, Lane.BotLane),
                "The original deep-late attack and defence routes must override the stored custom plan.");
        }

        private static object ReadLanePlan(LegacyOpeningMobaTactics tactics) =>
            typeof(LegacyOpeningMobaTactics).GetProperty("CustomLanes", Fields).GetValue(tactics);

        private static object CreateLanePlan(bool enabled, int mask)
        {
            var type = typeof(LegacyOpeningMobaTactics).GetProperty("CustomLanes", Fields).PropertyType;
            return Activator.CreateInstance(type, Fields, null, new object[] { enabled, mask }, null);
        }

        private static (ILegacyMobaMatchRuntime Runtime, LegacyMobaMatchSimulation Match) CreateRuntime(LegacyOpeningMobaMatchInput input)
        {
            var type = typeof(LegacyMobaNativeRunner).Assembly.GetType("ESportsClub.Simulation.LegacyMobaNativeRuntime", true);
            var runtime = (ILegacyMobaMatchRuntime)Activator.CreateInstance(type, Fields, null, new object[] { input }, null);
            return (runtime, (LegacyMobaMatchSimulation)type.GetProperty("Match", Fields).GetValue(runtime));
        }

        private static void ApplyLiveOrders(ILegacyMobaMatchRuntime runtime, int[] orders, bool enabled) =>
            runtime.GetType().GetMethod("ApplyLiveTactics", Fields)
                .Invoke(runtime, new object[] { orders, CreateLanePlan(enabled, CustomMask) });

        private static bool HasLanes(ILegacyMobaMatchRuntime runtime, int side, params Lane[] expected)
        {
            for (int i = 0; i < expected.Length; i++)
            {
                var position = (Position)i;
                var lane = expected[i];
                if (lane == Lane.None ? runtime.HasTask(side, position) : !runtime.GetLanePlayers(side, lane).Contains(position))
                    return false;
            }
            return true;
        }

        private static Transform ActiveSpectator(LegacyOpeningHomeView home)
        {
            var view = home.transform.Find("MOBA Spectator");
            return view != null && view.gameObject.activeInHierarchy ? view : null;
        }

        private static T Bound<T>(Object owner, string property) where T : Object =>
            (T)new SerializedObject(owner).FindProperty(property).objectReferenceValue;

        private static void Click(Button button)
        {
            Require(button != null && button.isActiveAndEnabled && button.IsInteractable(),
                $"The spectator control must be available: {button?.name}.");
            ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current)
                { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
