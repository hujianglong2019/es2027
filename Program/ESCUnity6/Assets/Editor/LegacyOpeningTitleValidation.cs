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
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    [InitializeOnLoad]
    public static class LegacyOpeningTitleValidation
    {
        private const string Running = "ESportsClub.ValidateOriginalTitle";
        private const string Failed = Running + ".Failed";
        private static IEnumerator validation;

        static LegacyOpeningTitleValidation() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

        [MenuItem("Tools/ESports Club/Validate Original Title Menus")]
        public static void Run()
        {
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
                validation = Validate();
                EditorApplication.update += Tick;
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                bool failed = SessionState.GetBool(Failed, false);
                SessionState.EraseBool(Running);
                SessionState.EraseBool(Failed);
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

        private static IEnumerator Validate()
        {
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var assembly = typeof(LegacyOpeningPreview).Assembly;
            var menuType = assembly.GetType("ESportsClub.Club.LegacyOpeningCareerMenu", true);
            var libraryType = assembly.GetType("ESportsClub.Club.LegacyOpeningCareerLibrary+Entry", true);
            var font = Resources.Load<Font>("PlayerCareer/stxihei") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var saves = Array.CreateInstance(libraryType, 2);
            DateTime oldSave = new(2017, 1, 21);
            saves.SetValue(CreateSlot("damaged", "Damaged slot", null, oldSave.AddDays(1)), 0);
            saves.SetValue(CreateSlot("latest", "Local club", oldSave, oldSave), 1);
            string opened = null, storySave = "";
            int newClubs = 0, newStories = 0, storyContinues = 0, storyLoads = 0, settings = 0;
            var menu = menuType.GetConstructors(instance).Single().Invoke(new object[] { host.transform, font,
                (UnityAction)(() => newClubs++), (UnityAction<string>)(slot => opened = slot),
                (UnityAction)(() => newStories++), (UnityAction)(() => settings++), (Func<string>)(() => storySave),
                (UnityAction)(() => storyContinues++), (UnityAction)(() => storyLoads++) });
            menuType.GetMethod("Show", instance).Invoke(menu, new object[] { saves, "" });
            Require(Button("New Career").IsInteractable(), "The existing Editor manager shortcut must remain available.");
            menuType.GetMethod("ShowTitle", instance).Invoke(menu, Array.Empty<object>());
            var root = host.transform.Find("Career Menu");
            var background = root.Find("EnglishBg").GetComponent<Image>();
            Require(background.isActiveAndEnabled && background.sprite != null &&
                background.sprite.texture.name == "login" && !root.Find("ChineseBg").gameObject.activeSelf,
                "The active title must show the authorized Steam artwork.");
            Require(root.Find("Main").gameObject.activeSelf && !root.Find("Game").gameObject.activeSelf,
                "The foreground must open on the title layer.");
            double wait = EditorApplication.timeSinceStartup + .55;
            while (EditorApplication.timeSinceStartup < wait) yield return null;
            Click("Open Career Title Settings");
            Click("Exit Career Game");
            yield return null;
            Require(root.Find("Career Exit Confirmation").gameObject.activeSelf, "Exit must display the original confirmation.");
            Click("Cancel Career Exit");
            yield return null;
            Require(!root.Find("Career Exit Confirmation").gameObject.activeSelf && settings == 1,
                "Cancel must return to the title and settings must invoke its one callback.");

            Click("Enter Career Game");
            wait = EditorApplication.timeSinceStartup + .55;
            while (EditorApplication.timeSinceStartup < wait) yield return null;
            Require(!Button("Open Career Network Mode").IsInteractable(), "The original network mode remains locked.");
            Click("Open Career Manager Mode");
            wait = EditorApplication.timeSinceStartup + .55;
            while (EditorApplication.timeSinceStartup < wait) yield return null;
            Require(((RectTransform)root.Find("ManagerMode")).anchoredPosition.x == 470f, "The menu must settle at the authored anchor.");
            Click("New Career");
            Click("Continue Latest Career");
            Require(newClubs == 1 && opened == "latest", "Continue must skip an unreadable file and dispatch the newest valid slot.");
            opened = null;
            Click("Open Career Slots");
            yield return null;
            Require(!Button("Career Save Slot 0").IsInteractable() && !Button("Confirm Career Load").IsInteractable(),
                "Damaged entries and unselected loads must stay disabled.");
            Click("Career Save Slot 1");
            yield return null;
            string expectedDate = PlayerPrefs.GetInt("timeformat", 0) switch
            {
                1 => "01/21/2017", 2 => "2017/01/21", _ => "21/01/2017"
            };
            string localTime = oldSave.ToLocalTime().ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
            Require(Button("Career Save Slot 1").transform.Find("Text").GetComponent<Text>().text.EndsWith(expectedDate) &&
                Button("Continue Latest Career").transform.Find("Newgame1 (1)").GetComponent<Text>().text.EndsWith(expectedDate),
                "Continue and the manager save row must follow the selected date order.");
            Require(opened == null && root.GetComponentsInChildren<Text>().Any(text =>
                text.name == "Career Save Preview" && text.text.Contains("Local club") &&
                text.text.Contains(expectedDate + "\n") && text.text.EndsWith(localTime)),
                "A physical pointer must select the row and preview its actual checkpoint before opening.");
            Click("Confirm Career Load");
            yield return null;
            Require(opened == "latest", "Confirming must dispatch the selected file.");
            Click("Back To Game Modes");
            wait = EditorApplication.timeSinceStartup + .55;
            while (EditorApplication.timeSinceStartup < wait) yield return null;
            Click("Open Career Story Mode");
            wait = EditorApplication.timeSinceStartup + .55;
            while (EditorApplication.timeSinceStartup < wait) yield return null;
            Require(!Button("Continue Latest Player Career").IsInteractable() &&
                !Button("Open Player Career Slots").IsInteractable(), "The clean story slot has no available saves.");
            Click("Open Player Career");
            Require(newStories == 1, "Story New must invoke the independent chapter action.");
            Click("Back From Story Mode");
            storySave = "Player save    2017-04-09";
            wait = EditorApplication.timeSinceStartup + .55;
            while (EditorApplication.timeSinceStartup < wait) yield return null;
            Click("Open Career Story Mode");
            wait = EditorApplication.timeSinceStartup + .55;
            while (EditorApplication.timeSinceStartup < wait) yield return null;
            Click("Continue Latest Player Career");
            Click("Open Player Career Slots");
            Require(storyContinues == 1 && storyLoads == 1, "Story continue and selected-load must dispatch separately.");
            Click("Back From Story Mode");
            wait = EditorApplication.timeSinceStartup + .55;
            while (EditorApplication.timeSinceStartup < wait) yield return null;
            Click("Back To Career Title");
            Require(root.Find("Main").gameObject.activeSelf, "The modes back button must restore the original title layer.");
            wait = EditorApplication.timeSinceStartup + .55;
            while (EditorApplication.timeSinceStartup < wait) yield return null;
            Click("Enter Career Game");
            wait = EditorApplication.timeSinceStartup + .55;
            while (EditorApplication.timeSinceStartup < wait) yield return null;
            Click("Open Career Story Mode");
            wait = EditorApplication.timeSinceStartup + .55;
            while (EditorApplication.timeSinceStartup < wait) yield return null;

            string directory = Path.Combine(Path.GetTempPath(), "es2027-title-story-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var viewType = assembly.GetType("ESportsClub.Club.LegacyPlayerCareerView", true);
                var view = viewType.GetConstructors(instance).Single().Invoke(new object[] { host.transform, font,
                    directory, (Func<bool>)(() => true), (Action)(() => { }) });
                string slot = Path.Combine(directory, "legacy-player-career." + Guid.NewGuid().ToString("N") + ".json");
                const string checkpoint = "{\"version\":1,\"chapter\":1,\"position\":4,\"node\":\"invite:40\"," +
                    "\"name\":\"Lin\",\"nickname\":\"Pilot\"}";
                File.WriteAllText(slot, checkpoint);
                var load = viewType.GetMethod("LoadFromTitle", instance);
                var hide = menuType.GetMethod("Hide", instance);
                Action<Action> restore = continuation =>
                {
                    hide.Invoke(menu, Array.Empty<object>());
                    continuation();
                };
                void ShowStorySaves() => load.Invoke(view, new object[] { root, restore });

                ShowStorySaves();
                yield return null;
                Require(root.gameObject.activeInHierarchy && root.Find("ChallengeMode").gameObject.activeSelf,
                    "The authentic story cards must keep the original mode layer behind them.");
                var first = Button("Player Career Title Save Slot 0");
                Require(first.IsInteractable() && first.targetGraphic is Image { sprite: not null } &&
                    first.transform.Find("Panel/Text (3)").GetComponent<Text>().text == "Pilot" &&
                    first.transform.Find("Panel/Text").GetComponent<Text>().text == "04/08" &&
                    first.transform.Find("select").gameObject.activeSelf &&
                    !Button("Player Career Title Save Slot 1").IsInteractable(),
                    "The first original card must show the actual player, date, highlight and empty disabled neighbor.");
                Click("Cancel Player Career Title Load");
                yield return null;
                Require(root.Find("ChallengeMode").gameObject.activeInHierarchy, "Cancel must return directly to story mode.");
                ShowStorySaves();
                yield return null;
                Click("Confirm Player Career Title Load");
                yield return null;
                Require(root.gameObject.activeInHierarchy, "The story must wait for the original confirmation.");
                Click("Cancel Player Career Save Confirmation");
                yield return null;
                Click("Player Career Title Save Slot 0");
                yield return null;
                Click("Load Selected Player Career");
                yield return null;
                Require(!root.gameObject.activeInHierarchy && host.GetComponentsInChildren<Text>()
                    .Any(label => label.name == "Player Career Line" &&
                        (label.text.Contains("明天准时") || label.text.Contains("training room"))) &&
                    File.ReadAllText(slot) == checkpoint,
                    "Confirmation must restore the authored chapter checkpoint without changing its file.");
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }

            Debug.Log("Original title PlayMode passed. Verified Steam artwork, title, settings, exit and cancel, manager save preview and confirmation, independent story navigation, restoration of an authentic card checkpoint, and locked network mode.");

            object CreateSlot(string file, string name, DateTime? day, DateTime modified) =>
                libraryType.GetConstructors(instance).Single().Invoke(new object[] { file, name, day, modified });

            Button Button(string name) => host.GetComponentsInChildren<Button>().Single(item => item.name == name);

            void Click(string name)
            {
                var control = Button(name);
                Require(control.IsInteractable(), $"The {name} button must be enabled.");
                Canvas.ForceUpdateCanvases();
                var rect = (RectTransform)control.transform;
                var canvas = control.GetComponentInParent<Canvas>();
                var location = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, rect.TransformPoint(rect.rect.center));
                var data = new PointerEventData(EventSystem.current) { position = location, button = PointerEventData.InputButton.Left };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(data, hits);
                Require(hits.Count != 0 && hits[0].gameObject.GetComponentInParent<Button>() == control,
                    $"The original {name} must receive pointer input, top hit {hits.FirstOrDefault().gameObject?.name}.");
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data, ExecuteEvents.pointerClickHandler);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
