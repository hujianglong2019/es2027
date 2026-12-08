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

namespace ESportsClub.Editor
{
    internal static class LegacyMobaSpectatorValidation
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;

        internal static IEnumerator Run()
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
            league.Teams.Single(team => team.Id == fixture.Team1Id)
                .MobaTactics.SetInstructionOption(LegacyOpeningMobaTactics.Instruction.MidGank, 0);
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

                Click(spectator.Find("Pause Playback").GetComponent<Button>());
                Click(spectator.Find("Finish Match").GetComponent<Button>());
                until = Time.realtimeSinceStartupAsDouble + 10;
                while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < until)
                    yield return null;
                var result = league.GetMobaResult(fixture);
                Require(result != null && result.Seed == 1729 && result.FinishedTick == 578 && result.WinnerSide == 0 &&
                    result.Player.Kills == 14 && result.Opponent.Kills == 8 && result.Player.Towers == 6 &&
                    ActiveSpectator(home) == null && home.transform.Find("MOBA Result").gameObject.activeInHierarchy,
                    "Finishing a paused match must run the rest of the same match and open its actual scorecard.");
                Debug.Log("Native spectator passed pacing, cancellation/retry, live-map combat and true quick settlement.");
            }
            finally
            {
                home.gameObject.SetActive(false);
                Object.Destroy(home.gameObject);
            }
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
