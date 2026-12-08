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
using Object = UnityEngine.Object;
using Instruction = ESportsClub.Club.LegacyOpeningMobaTactics.Instruction;

namespace ESportsClub.Editor
{
    internal static class LegacyMobaSpectatorValidation
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;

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
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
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
            var home = Object.Instantiate(Bound<LegacyOpeningHomeView>(host, "homePrefab"), host.transform, false);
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
                typeof(LegacyOpeningHomeView).GetField("matchSeed", Fields).SetValue(home, 1729);
                var start = Bound<Button>(board, "pass");
                Click(start);
                if (applyTactics)
                {
                    var draft = (LegacyOpeningMobaDraft)typeof(LegacyOpeningMobaDraftBoard).GetField("draft", Fields).GetValue(board);
                    ValidateDefenceScheduling(draft.CreateMatchInput(1729));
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
                Require(map.Find("Terrain").childCount == LegacyMobaMap.LoadOriginal().WalkableTiles.Count &&
                    map.Find("Towers").childCount == 20 && heroMarkers.childCount == 10 &&
                    Mathf.Abs(mapRect.width - mapRect.height) < 1f &&
                    spectator.Find("Blue Lineup/Player 1/Portrait").GetComponent<Image>().sprite != null &&
                    spectator.Find("Red Lineup/Player 5/Portrait").GetComponent<Image>().sprite != null,
                    "The spectator must show the actual square map with original tiles, towers and both drafted lineups.");

                var pause = spectator.Find("Pause Playback").GetComponent<Button>();
                Click(pause);
                var timer = spectator.Find("Match Clock").GetComponent<Text>();
                string pausedAt = timer.text;
                double remainPausedUntil = Time.realtimeSinceStartupAsDouble + 0.65;
                while (Time.realtimeSinceStartupAsDouble < remainPausedUntil)
                    yield return null;
                Require(timer.text == pausedAt && league.GetMobaResult(fixture) == null &&
                    pause.transform.Find("Label").GetComponent<Text>().text == "继续",
                    "Pausing must stop the real match clock without settling the fixture.");

                var oldTacticsButton = spectator.Find("Open Live Tactics").GetComponent<Button>();
                SetLiveOrders(spectator, applyTactics);
                Require(!oldTacticsButton.IsInteractable() &&
                    oldTacticsButton.transform.Find("Label").GetComponent<Text>().text == "战术 05:00" &&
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
                Require(spectator != null && spectator.Find("Match Clock").GetComponent<Text>().text == "01:00",
                    "Retry must create a new spectator at the original opening clock.");
                var tacticsButton = spectator.Find("Open Live Tactics").GetComponent<Button>();
                Require(tacticsButton.IsInteractable() && teamTactics.GetInstruction(Instruction.JungleGank) == originalRoam,
                    "A canceled match must reset the live-only tactics and cooldown.");
                if (applyTactics)
                    SetLiveOrders(spectator, confirm: true);
                var speed = spectator.Find("Playback Speed").GetComponent<Button>();
                for (int step = 0; step < 3; step++)
                    Click(speed);
                Require(speed.transform.Find("Label").GetComponent<Text>().text == "速度 X4",
                    "The playback rate must cycle through the original speed levels.");

                var marker = (RectTransform)spectator.Find("Map Area/Battlefield/Heroes/Hero 1");
                Vector2 initialPosition = marker.anchorMin;
                var blueScore = spectator.Find("Blue Score").GetComponent<Text>();
                var redScore = spectator.Find("Red Score").GetComponent<Text>();
                until = Time.realtimeSinceStartupAsDouble + 10;
                while (!redScore.text.StartsWith("击杀 2 ", StringComparison.Ordinal) && Time.realtimeSinceStartupAsDouble < until)
                    yield return null;
                Require(marker.anchorMin != initialPosition && blueScore.text.StartsWith("击杀 1 ", StringComparison.Ordinal) &&
                    redScore.text.StartsWith("击杀 2 ", StringComparison.Ordinal) && redScore.text.Contains("金币 ") &&
                    spectator.Find("Activity Feed").GetComponent<Text>().text.Contains("次击杀") &&
                    spectator.Find("Map Area/Battlefield/Creep Waves").childCount > 0,
                    "Observed movement, lane waves, economy and combat must report actual live match state.");

                var feed = spectator.Find("Activity Feed").GetComponent<Text>();
                var liveClock = spectator.Find("Match Clock").GetComponent<Text>();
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
                    Require(!tacticsButton.IsInteractable() && tacticsButton.transform.Find("Label").GetComponent<Text>().text == "战术 02:00" &&
                        teamTactics.GetInstruction(Instruction.JungleGank) == originalRoam,
                        "The tactics cooldown must use the game clock and leave the unfinished match uncommitted.");
                    until = Time.realtimeSinceStartupAsDouble + 5;
                    while (!tacticsButton.IsInteractable() && Time.realtimeSinceStartupAsDouble < until)
                        yield return null;
                    Require(tacticsButton.IsInteractable() && string.CompareOrdinal(liveClock.text, "06:00") >= 0,
                        "The original five game-minute tactics cooldown must expire while playing.");
                    Click(tacticsButton);
                    var panel = spectator.Find("Live Tactics/Tactics Panel");
                    Click(panel.Find("JungleGank/Option 0").GetComponent<Button>());
                    Click(panel.Find("Cancel Tactics").GetComponent<Button>());
                }

                Click(spectator.Find("Pause Playback").GetComponent<Button>());
                Click(spectator.Find("Finish Match").GetComponent<Button>());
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
                Debug.Log(applyTactics
                    ? "Live tactics passed confirm/cancel, original game-time cooldown, actual gank suppression, defence scheduling and save round trip."
                    : "Native spectator passed pacing, cancellation/retry, live-map combat and true quick settlement.");
            }
            finally
            {
                home.gameObject.SetActive(false);
                Object.Destroy(home.gameObject);
            }
        }

        private static void SetLiveOrders(Transform spectator, bool confirm)
        {
            Click(spectator.Find("Open Live Tactics").GetComponent<Button>());
            var panel = spectator.Find("Live Tactics/Tactics Panel");
            Require(panel.gameObject.activeInHierarchy &&
                !spectator.Find("Finish Match").GetComponent<Button>().IsInteractable() &&
                panel.Find("MidGank/Option 0") == null,
                "The tactics pause locks playback and omits the original invalid self-lane mid option.");
            Click(panel.Find("JungleGank/Option 4").GetComponent<Button>());
            Click(panel.Find("MidGank/Option 4").GetComponent<Button>());
            Click(panel.Find("TopAttitude/Option 0").GetComponent<Button>());
            Click(panel.Find("DefenceAttitude/Option 2").GetComponent<Button>());
            Click(panel.Find(confirm ? "Confirm Tactics" : "Cancel Tactics").GetComponent<Button>());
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
            string oldJson = json.Replace(",\"mobaDefenceAttitude\":2", string.Empty);
            Require(oldJson.Length < json.Length, "The defence compatibility probe must omit the newly saved field.");
            var old = JsonUtility.FromJson(oldJson, checkpoint.GetType());
            var (oldLeague, _) = ((LegacyOpeningLeague, DateTime))old.GetType().GetMethod("Restore", Fields).Invoke(old, null);
            Require(oldLeague.Teams.Single(team => team.Id == teamId).MobaTactics.GetInstruction(Instruction.DefenceAttitude) == 0,
                "Old checkpoints without the new field must keep the original conservative defence.");
        }

        private static void ValidateDefenceScheduling(LegacyOpeningMobaMatchInput input)
        {
            var runtimeType = typeof(LegacyMobaNativeRunner).Assembly.GetType("ESportsClub.Simulation.LegacyMobaNativeRuntime", true);
            var runtime = (ILegacyMobaMatchRuntime)Activator.CreateInstance(runtimeType, Fields, null, new object[] { input }, null);
            var match = (LegacyMobaMatchSimulation)runtimeType.GetProperty("Match", Fields).GetValue(runtime);
            Require(runtime.GetSide(0).DefenseAttitude == 0, "An unchanged club must keep the original conservative defence.");
            var orders = input.Player.TeamInstructions.Concat(new[] { 2 }).ToArray();
            runtimeType.GetMethod("ApplyLiveTactics", Fields).Invoke(runtime, new object[] { orders });
            Require(runtime.GetSide(0).DefenseAttitude == 2, "The live instruction must reach the native scheduler's team state.");

            match.Events.RecordEscape(2);
            match.Events.TowerDestroyed(0, LegacyMobaTowerType.InnerTowerTop);
            var combat = match.Events.PendingEvents.Single(action => action.Type == LegacyMobaEventType.Combat);
            Require(match.Events.Phase == LegacyMobaEventPhase.Late && match.Events.InferiorSide == 0 &&
                combat.AttackingSide == 1 && combat.Defenders.Count == 5,
                "The original aggressive late defence requires all five players in the scheduled fight.");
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
