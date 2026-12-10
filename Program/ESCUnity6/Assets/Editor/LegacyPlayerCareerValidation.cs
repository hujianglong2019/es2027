using System;
using System.Collections;
using System.IO;
using System.Linq;
using ESportsClub.Club;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    [InitializeOnLoad]
    public static class LegacyPlayerCareerValidation
    {
        private const string Running = "ESportsClub.ValidateStandalonePlayerCareer";
        private const string Failed = Running + ".Failed";
        private static IEnumerator validation;

        static LegacyPlayerCareerValidation() => EditorApplication.playModeStateChanged += PlayModeChanged;

        [MenuItem("Tools/ESports Club/Validate Standalone Player Career")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/LegacyOpeningLeaguePreview.unity");
            SessionState.SetBool(Running, true);
            SessionState.SetBool(Failed, false);
            EditorApplication.isPlaying = true;
        }

        private static void PlayModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Running, false))
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                validation = LegacyOpeningRegularSeasonValidation.ValidateStandalonePlayerCareer();
                EditorApplication.update += Step;
            }
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                bool failed = SessionState.GetBool(Failed, false);
                SessionState.EraseBool(Running);
                SessionState.EraseBool(Failed);
                if (Application.isBatchMode)
                    EditorApplication.Exit(failed ? 1 : 0);
            }
        }

        private static void Step()
        {
            try
            {
                if (validation.MoveNext())
                    return;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                SessionState.SetBool(Failed, true);
            }
            EditorApplication.update -= Step;
            EditorApplication.isPlaying = false;
        }
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateStandalonePlayerCareer()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            string directory = Path.Combine(Path.GetTempPath(), "es2027-player-validation-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                T Control<T>(string name) where T : Component =>
                    host.GetComponentsInChildren<T>().Single(control => control.name == name);
                void Click(string name)
                {
                    var control = Control<Button>(name);
                    Require(control.IsInteractable(), $"Player career action {name} must be available.");
                    control.onClick.Invoke();
                }

                InvokeRegionalCup(host, "EnableCareerMenu", directory);
                Click("Open Player Career");
                Require(!Control<Button>("Select Player Career Chapter 1").IsInteractable(),
                    "A clean career library must show the original first chapter qualification.");
                Click("Return from Player Career");

                var club = CreateLeague();
                var checkpoint = InvokeRegionalCup(club, "CaptureCheckpoint", club.OpeningDate);
                string clubFile = Path.Combine(directory, "legacy-opening.json");
                string clubData = JsonUtility.ToJson(checkpoint);
                File.WriteAllText(clubFile, clubData);
                Click("Open Player Career");
                Click("Select Player Career Chapter 1");
                Require(Control<Text>("Player Career Date").text.StartsWith("2017/04/08", StringComparison.Ordinal),
                    "The story must open on the original April 8 evening.");
                for (int i = 0; i < 4; i++) Click("Advance Player Career Story");
                Click("Player Career Dialogue Choice 0");
                for (int i = 0; i < 5; i++) Click("Advance Player Career Story");
                Click("Player Career Dialogue Choice 1");
                for (int i = 0; i < 5; i++) Click("Advance Player Career Story");
                Require(Directory.GetFiles(directory, "legacy-player-career.*.json").Length == 0,
                    "The phone and alternate dialogue branch must reach registration without a partial save.");
                var position = Control<Dropdown>("Player Career Position");
                Require(position.options.Count == 5 && !host.GetComponentsInChildren<Button>().Any(button => button.name == "Create Player Career Player"),
                    "Original registration must have five MOBA roles and require both names.");
                position.value = 4;
                Control<InputField>("Player Career Name").text = "Lin";
                Control<InputField>("Player Career ID").text = "Pilot";
                Click("Create Player Career Player");

                string playerFile = Directory.GetFiles(directory, "legacy-player-career.*.json").Single();
                string slot = File.ReadAllText(playerFile);
                Require(slot.Contains("\"position\":4") && slot.Contains("\"node\":\"invite:40\"") &&
                    Control<Text>("Player Career Profile").text.Contains("2000") &&
                    Control<Text>("Player Career Profile").text.Contains("90/90"),
                    "Registration must capture the original selected position and starting player resources.");
                Click("Return to Player Career Chapters");
                Click("Open Player Career Saves");
                Click("Player Career Save Slot 0");
                Require(Control<Text>("Player Career Line").text.Contains("\u660e\u5929\u51c6\u65f6") && File.ReadAllText(playerFile) == slot,
                    "Loading the independent slot must resume the exact authored line.");
                for (int i = 0; i < 5; i++) Click("Advance Player Career Story");
                Require(Control<Text>("Player Career Date").text.StartsWith("2017/04/09", StringComparison.Ordinal),
                    "Rest must advance one day to the original morning at the club base.");
                for (int i = 0; i < 12; i++) Click("Advance Player Career Story");
                Control<InputField>("Player Career Team Name").text = "New Five";
                Click("Select Player Career Team Logo 3");
                Click("Create Player Career Team");
                for (int i = 0; i < 5; i++) Click("Advance Player Career Story");
                yield return null;

                string final = File.ReadAllText(playerFile);
                string profile = Control<Text>("Player Career Profile").text;
                Require(final.Contains("\"node\":\"openingComplete\"") && final.Contains("\"logo\":\"teamlogo_8\"") &&
                    profile.Contains("New Five") && profile.Contains("\u8f85\u52a9    Pilot") && profile.Contains("\u66ff\u8865    \u9648\u7136") &&
                    File.ReadAllText(clubFile) == clubData,
                    "Team creation must preserve the original logo order and move only the replaced teammate to reserve.");
                Click("Return to Player Career Chapters");
                Click("Continue Player Career");
                Require(Control<Text>("Player Career Profile").text == profile,
                    "Continuing the standalone story must reload the real roster and terminal opening state.");
                Debug.Log("Standalone player career Play Mode passed: original chapter gate, phone branch and forms, authentic player profile and team, original day transitions, independent save slots and resume.");
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
