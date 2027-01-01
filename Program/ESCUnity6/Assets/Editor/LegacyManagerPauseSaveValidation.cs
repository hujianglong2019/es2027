using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    [InitializeOnLoad]
    public static class LegacyManagerPauseSaveValidation
    {
        private const string Running = "ESportsClub.ManagerPauseSaveValidation";
        private const string Failed = Running + ".Failed";
        private const string Autosave = Running + ".Autosave";
        private static IEnumerator validation;

        static LegacyManagerPauseSaveValidation() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

        [MenuItem("Tools/ESports Club/Validate Manager Pause Save Slots")]
        public static void Run() => Begin(false);

        [MenuItem("Tools/ESports Club/Validate Manager Calendar Autosave")]
        public static void RunAutosave() => Begin(true);

        private static void Begin(bool autosave)
        {
            SessionState.SetBool(Autosave, autosave);
            EditorSceneManager.OpenScene("Assets/Scenes/LegacyOpeningLeaguePreview.unity");
            SessionState.SetBool(Running, true);
            SessionState.SetBool(Failed, false);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (!SessionState.GetBool(Running, false))
                return;
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                validation = SessionState.GetBool(Autosave, false)
                    ? LegacyOpeningRegularSeasonValidation.ValidateManagerCalendarAutosave()
                    : LegacyOpeningRegularSeasonValidation.ValidateManagerPauseSaves();
                EditorApplication.update += Tick;
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                bool failed = SessionState.GetBool(Failed, false);
                SessionState.EraseBool(Running);
                SessionState.EraseBool(Failed);
                SessionState.EraseBool(Autosave);
                if (Application.isBatchMode)
                    EditorApplication.Exit(failed ? 1 : 0);
            }
        }

        private static void Tick()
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
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
        }
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateManagerPauseSaves()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            string directory = Path.Combine(Path.GetTempPath(), "es2027-pause-saves-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string originalPath = Path.Combine(directory, "legacy-opening.json");
                string priorName = $"legacy-opening.{Guid.NewGuid():N}.json";
                string priorPath = Path.Combine(directory, priorName);
                string strangerPath = Path.Combine(directory, "legacy-opening.notes.json");
                var league = CreateLeague();
                var checkpoint = InvokeRegionalCup(league, "CaptureCheckpoint", league.OpeningDate);
                var clubName = checkpoint.GetType().GetField("clubName");
                var days = checkpoint.GetType().GetField("days");
                string originalClub = (string)clubName.GetValue(checkpoint);
                string originalData = JsonUtility.ToJson(checkpoint);
                File.WriteAllText(originalPath, originalData);
                clubName.SetValue(checkpoint, "Prior Club");
                string priorData = JsonUtility.ToJson(checkpoint);
                File.WriteAllText(priorPath, priorData);
                clubName.SetValue(checkpoint, "Cannot Restore");
                days.SetValue(checkpoint, (int)days.GetValue(checkpoint) + 1);
                checkpoint.GetType().GetField("lineup").SetValue(checkpoint, new[] { int.MaxValue });
                string brokenPath = Path.Combine(directory, $"legacy-opening.{Guid.NewGuid():N}.json");
                string brokenData = JsonUtility.ToJson(checkpoint);
                File.WriteAllText(brokenPath, brokenData);
                File.WriteAllText(strangerPath, "unrelated");

                typeof(LegacyOpeningPreview).GetField("useOriginalEntry", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(host, true);
                InvokeRegionalCup(host, "EnableCareerMenu", directory);
                Require((bool)InvokeRegionalCup(host, "RestoreCareer", "legacy-opening.json", null, false),
                    "A real original-format local checkpoint must restore before the pause test.");

                yield return null;
                DismissWelcomeIfOpen();
                Click("Open Club Pause Menu");
                yield return null;
                Click("Save Game  As");
                yield return null;
                var input = host.GetComponentsInChildren<InputField>().Single(field => field.name == "Manager Save Name");
                input.text = "PlayMode Branch";
                Click("Save Manager Career As");
                foreach (var step in WaitForManagerSave()) yield return step;
                string branchPath = Directory.GetFiles(directory, "legacy-opening.*.json")
                    .Single(path => Path.GetFileName(path) != priorName && path != strangerPath && path != brokenPath);
                string branchData = File.ReadAllText(branchPath);
                Require(branchData.Contains("\"saveName\":\"PlayMode Branch\"", StringComparison.Ordinal) &&
                    branchData.Contains("\"clubName\":\"" + originalClub + "\"", StringComparison.Ordinal) &&
                    File.ReadAllText(originalPath) == originalData,
                    "Save As must publish a named full checkpoint under a new manager slot without rewriting the input slot.");

                Click("Save Manager Career As");
                yield return null;
                Require(host.GetComponentsInChildren<Transform>().Any(item => item.name == "Manager Save Confirmation"),
                    "Overwriting the selected file must require its own confirmation.");
                Click("Cancel Manager Save Confirmation");
                yield return null;
                Require(File.ReadAllText(branchPath) == branchData, "Canceling replacement must leave the target bytes alone.");

                var priorRow = RowFor("Prior Club");
                Click(priorRow.name);
                yield return null;
                Click("Save Manager Career As");
                yield return null;
                Require(File.ReadAllText(priorPath) == priorData, "Selecting overwrite must not write before confirming.");
                Click("Confirm Manager Save Operation");
                foreach (var step in WaitForManagerSave()) yield return step;
                Require(File.ReadAllText(priorPath).Contains("\"clubName\":\"" + originalClub + "\"", StringComparison.Ordinal) &&
                    File.ReadAllText(priorPath).Contains("\"saveName\":\"Prior Club\"", StringComparison.Ordinal),
                    "Overwrite must replace only the selected file with the current full checkpoint under the selected display name.");
                string upgradeBackup = priorPath + ".pre-release.bak";
                Require(File.ReadAllText(upgradeBackup) == priorData && !File.Exists(branchPath + ".pre-release.bak"),
                    "The first replacement must retain the exact old format and a new slot must have no upgrade backup.");
                var previousStore = ReadRegionalCup(host, "save");
                var written = InvokeRegionalCup(previousStore, "Load");
                InvokeRegionalCup(previousStore, "WriteNamed", written, "Modified again", null);
                Require(File.ReadAllText(upgradeBackup) == priorData,
                    "Later changes must not overwrite the original pre-release backup.");

                Click("Close Manager Save Panel");
                yield return null;
                Click("Load Game");
                yield return null;
                Click(RowFor("Cannot Restore").name);
                yield return null;
                Click("Load Manager Career");
                yield return null;
                Click("Confirm Manager Save Operation");
                double deadline = EditorApplication.timeSinceStartup + 15;
                while ((bool)ReadRegionalCup(host, "loadingProfile") && EditorApplication.timeSinceStartup < deadline)
                    yield return null;
                Require((string)ReadRegionalCup(ReadRegionalCup(host, "save"), "FileName") == priorName &&
                    host.GetComponentsInChildren<Button>().Any(item => item.name == "Close Manager Save Panel"),
                    "A broken checkpoint must leave the live club and original load panel in place.");

                Click(RowFor(originalClub).name);
                yield return null;
                Click("Load Manager Career");
                yield return null;
                Click("Cancel Manager Save Confirmation");
                yield return null;
                Require((string)ReadRegionalCup(ReadRegionalCup(host, "save"), "FileName") == priorName,
                    "Canceling restore must keep the same active manager slot.");
                Click("Load Manager Career");
                yield return null;
                Click("Confirm Manager Save Operation");
                deadline = EditorApplication.timeSinceStartup + 15;
                while ((bool)ReadRegionalCup(host, "loadingProfile") && EditorApplication.timeSinceStartup < deadline)
                    yield return null;
                Require((string)ReadRegionalCup(ReadRegionalCup(host, "save"), "FileName") == "legacy-opening.json" &&
                    host.GetComponentsInChildren<LegacyOpeningHomeView>().Length == 1 &&
                    File.ReadAllText(originalPath) == originalData,
                    "Confirmed in-place loading must swap the Home and restore the selected slot intact.");

                yield return null;
                DismissWelcomeIfOpen();
                Click("Open Club Pause Menu");
                yield return null;
                Click("Load Game");
                yield return null;
                Click(RowFor(originalClub).name);
                Require(!Button("Delete Manager Save").IsInteractable(), "The active recovery slot must be protected.");
                Click(RowFor("PlayMode Branch").name);
                yield return null;
                Click("Delete Manager Save");
                yield return null;
                Click("Cancel Manager Save Confirmation");
                yield return null;
                Require(File.Exists(branchPath), "Canceling deletion must retain the selected file.");
                Click("Delete Manager Save");
                yield return null;
                Click("Confirm Manager Save Operation");
                yield return null;
                Require(!File.Exists(branchPath) && File.ReadAllText(originalPath) == originalData &&
                    File.ReadAllText(strangerPath) == "unrelated" && File.ReadAllText(brokenPath) == brokenData,
                    "Deleting an inactive manager slot must not touch its neighbors or the live club.");
                Click("Close Manager Save Panel");
                var home = host.GetComponentInChildren<LegacyOpeningHomeView>();
                home.transform.Find("Original Club Pause/Panel/Resume").GetComponent<Button>().onClick.Invoke();
                Require(home.TryShowMatchDay(new DateTime(2017, 2, 3), _ => false), "Open the scheduled league match.");
                var overview = home.GetComponentInChildren<LegacyOpeningMobaOverview>();
                ((Button)ReadRegionalCup(overview, "startMatch")).onClick.Invoke();
                var tactics = home.GetComponentInChildren<LegacyOpeningMobaTacticsPanel>();
                tactics.transform.Find("Attitude/Button").GetComponent<Button>().onClick.Invoke();
                yield return null;
                Transform EditorShell() => Button("Save Preparation As").transform.parent;
                Dropdown Roam() => EditorShell().Find("Tactics Panel/Early/Gank/Mid/Dropdown").GetComponent<Dropdown>();
                int originalOrder = Roam().value;
                int proposed = (originalOrder + 1) % 4;
                Roam().value = proposed;
                Click("Save Preparation As");
                yield return null;
                Require(!Roam().IsInteractable(), "The manager save dialog locks the preparation editor.");
                host.GetComponentsInChildren<InputField>().Single(field => field.name == "Manager Save Name").text = "Pregame";
                Click("Save Manager Career As");
                foreach (var step in WaitForManagerSave()) yield return step;
                string preparationSlot = (string)ReadRegionalCup(ReadRegionalCup(host, "save"), "FileName");
                string hint = PlayerPrefs.GetInt("ESC2027.Language", 0) == 1
                    ? "Game 1 · Tactics draft not applied" : "第1局 · 战术草稿尚未应用";
                Require(preparationSlot != "legacy-opening.json" && File.ReadAllText(originalPath) == originalData &&
                    host.GetComponentsInChildren<Text>().Single(label => label.name == "Career Save Preview").text.Contains(hint),
                    "Save the proposed orders to a separate slot.");
                Click("Close Manager Save Panel");
                yield return null;
                Require(Roam().IsInteractable() && Roam().value == proposed && Button("Save Preparation As").IsInteractable(),
                    "Return to the same pending edit without applying it.");
                Roam().value = originalOrder;
                Require((bool)InvokeRegionalCup(host, "RestoreCareer", preparationSlot, null, false),
                    "Open the named preparation slot independently of its newer recovery record.");
                yield return null;
                var restoredPanel = host.GetComponentInChildren<LegacyOpeningMobaTacticsPanel>();
                var quick = ((Dropdown[])ReadRegionalCup(restoredPanel, "instructions"))[1];
                Require(Roam().value == proposed && quick.value == originalOrder && !quick.IsInteractable(),
                    "The named slot must restore its pending edit separately from the last applied tactics.");
                EditorShell().Find("Button_OK").GetComponent<Button>().onClick.Invoke();
                Require(quick.IsInteractable() && quick.value == proposed, "Apply after reopening the named manager save.");
                Debug.Log("Original manager pause PlayMode verified named Save As, guarded overwrite and delete, cancel, failed load, live club replacement, and untouched neighboring files.");
            }
            finally
            {
                InvokeRegionalCup(host, "ReleaseHome");
                Object.DestroyImmediate(host.gameObject);
                Directory.Delete(directory, recursive: true);
            }

            IEnumerable WaitForManagerSave()
            {
                Require((bool)ReadRegionalCup(host, "savingProfile") &&
                        host.GetComponentsInChildren<Transform>().Any(item => item.name == "Manager Save Progress"),
                    "An explicit manager save must show the original progress strip before writing.");
                double until = EditorApplication.timeSinceStartup + 15;
                while ((bool)ReadRegionalCup(host, "savingProfile") && EditorApplication.timeSinceStartup < until)
                    yield return null;
                Require(!(bool)ReadRegionalCup(host, "savingProfile") &&
                        !host.GetComponentsInChildren<Transform>().Any(item => item.name == "Manager Save Progress"),
                    "Finish the write, refresh the slot list and dismiss the save progress strip.");
                yield return null;
            }

            Button Button(string name) => host.GetComponentsInChildren<Button>().Single(item => item.name == name);

            Button RowFor(string name) => host.GetComponentsInChildren<Button>()
                .First(item => item.name.StartsWith("Manager Save Slot ", StringComparison.Ordinal) &&
                    !item.name.StartsWith("Manager Save Slot Delete", StringComparison.Ordinal) &&
                    item.GetComponentInChildren<Text>().text.StartsWith(name, StringComparison.Ordinal));

            void DismissWelcomeIfOpen()
            {
                var close = host.GetComponentsInChildren<Button>().FirstOrDefault(item => item.name == "Close Mailbox");
                if (close != null)
                    close.onClick.Invoke();
            }

            void Click(string name)
            {
                var button = Button(name);
                Require(button.IsInteractable(), $"{name} must be interactable.");
                Canvas.ForceUpdateCanvases();
                var rect = (RectTransform)button.transform;
                var canvas = button.GetComponentInParent<Canvas>();
                var location = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, rect.TransformPoint(rect.rect.center));
                var data = new PointerEventData(EventSystem.current) { position = location, button = PointerEventData.InputButton.Left };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(data, hits);
                Require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button,
                    $"{name} must receive pointer input. Top hit is {hits.FirstOrDefault().gameObject?.name}.");
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data, ExecuteEvents.pointerClickHandler);
            }
        }

        internal static IEnumerator ValidateManagerCalendarAutosave()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            string directory = Path.Combine(Path.GetTempPath(), "es2027-calendar-saves-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            bool hadPreference = PlayerPrefs.HasKey("autosave");
            int previousPreference = PlayerPrefs.GetInt("autosave");
            try
            {
                const string manualFile = "legacy-opening.json";
                const string autoFile = "legacy-opening.auto.json";
                const string recoveryFile = "legacy-opening.resume.json";
                const string autoRecoveryFile = "legacy-opening.resume.auto.json";
                string manualPath = Path.Combine(directory, manualFile);
                string autoPath = Path.Combine(directory, autoFile);
                string recoveryPath = Path.Combine(directory, recoveryFile);
                string autoRecoveryPath = Path.Combine(directory, autoRecoveryFile);
                var league = CreateLeague();
                var checkpoint = InvokeRegionalCup(league, "CaptureCheckpoint", league.OpeningDate);
                string manualData = JsonUtility.ToJson(checkpoint);
                File.WriteAllText(manualPath, manualData);
                typeof(LegacyOpeningPreview).GetField("useOriginalEntry", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(host, true);
                InvokeRegionalCup(host, "EnableCareerMenu", directory);
                PlayerPrefs.SetInt("autosave", 0);
                Require((bool)InvokeRegionalCup(host, "RestoreCareer", manualFile, null, false),
                    "The existing manager checkpoint must load in the real calendar.");
                var home = host.GetComponentInChildren<LegacyOpeningHomeView>();
                var openingDay = (DateTime)ReadRegionalCup(home, "CurrentDate");
                InvokeRegionalCup(host, "SaveCheckpoint", openingDay);
                Require(File.Exists(recoveryPath) && !File.Exists(autoPath) && File.ReadAllText(manualPath) == manualData,
                    "A same-day change must write only hidden recovery data, leaving the manager manual and scheduled slots alone.");

                var target = openingDay.AddDays(1);
                home.StartCoroutine((IEnumerator)InvokeRegionalCup(home, "AdvanceToMatchDay", target));
                double timeout = EditorApplication.timeSinceStartup + 12;
                while (!File.Exists(autoPath) && EditorApplication.timeSinceStartup < timeout)
                    yield return null;
                Require((DateTime)ReadRegionalCup(home, "CurrentDate") == target &&
                    File.Exists(autoPath) && File.ReadAllText(manualPath) == manualData,
                    "Actual manager day advance must publish a separate daily autosave without touching the manual file.");
                string autoData = File.ReadAllText(autoPath);
                Require(autoData == File.ReadAllText(recoveryPath) && autoData != manualData,
                    "The scheduled save must capture the same fully processed date as recovery.");

                PlayerPrefs.SetInt("autosave", 1);
                Require((bool)InvokeRegionalCup(host, "RestoreCareer", autoFile, null, false),
                    "The separate scheduled save must be a playable manager checkpoint.");
                home = host.GetComponentInChildren<LegacyOpeningHomeView>();
                var following = target.AddDays(1);
                home.StartCoroutine((IEnumerator)InvokeRegionalCup(home, "AdvanceToMatchDay", following));
                timeout = EditorApplication.timeSinceStartup + 12;
                while (!File.Exists(autoRecoveryPath) && EditorApplication.timeSinceStartup < timeout)
                    yield return null;
                Require((DateTime)ReadRegionalCup(home, "CurrentDate") == following &&
                    File.ReadAllText(autoPath) == autoData && File.ReadAllText(autoRecoveryPath) != autoData,
                    "Loading an auto slot must preserve its weekly boundary while current progress stays recoverable.");
                var library = ReadRegionalCup(host, "careerLibrary");
                var visible = ((IEnumerable)InvokeRegionalCup(library, "Entries")).Cast<object>()
                    .Select(entry => (string)ReadRegionalCup(entry, "FileName")).ToArray();
                Require(visible.Length == 2 && visible.Contains(autoFile) && visible.Contains(manualFile),
                    "Manual load must list the actual manual and automatic slots without showing internal recovery files.");
                var latest = InvokeRegionalCup(library, "LatestRecoveryOrSave");
                Require((string)ReadRegionalCup(latest, "FileName") == autoRecoveryFile,
                    "Title Continue must prefer the latest playable recovery even when the weekly autosave is older.");
                Require((bool)InvokeRegionalCup(host, "RestoreCareer", autoRecoveryFile, null, false) &&
                    (DateTime)ReadRegionalCup(host.GetComponentInChildren<LegacyOpeningHomeView>(), "CurrentDate") == following &&
                    (string)ReadRegionalCup(ReadRegionalCup(host, "save"), "FileName") == autoFile,
                    "Continuing from recovery must restore its exact date while retaining the active source slot.");
                InvokeRegionalCup(host, "ReleaseHome");
                File.Delete(autoPath);
                latest = InvokeRegionalCup(library, "LatestRecoveryOrSave");
                Require((string)ReadRegionalCup(latest, "FileName") != autoRecoveryFile,
                    "Removing a visible source slot must not resurrect it through hidden recovery.");
                Debug.Log("Original manager autosave PlayMode verified real day cadence, separate manual/auto/recovery slots, public listing, same-day changes, and continuation after reloading the scheduled save.");
            }
            finally
            {
                if (hadPreference)
                    PlayerPrefs.SetInt("autosave", previousPreference);
                else
                    PlayerPrefs.DeleteKey("autosave");
                InvokeRegionalCup(host, "ReleaseHome");
                Object.DestroyImmediate(host.gameObject);
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
