using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Editor
{
    [InitializeOnLoad]
    public static class LegacyStartupValidation
    {
        private const string Running = "ESportsClub.ValidateOriginalStartup";
        private const string Failed = Running + ".Failed";
        private static IEnumerator validation;

        static LegacyStartupValidation() => EditorApplication.playModeStateChanged += PlayModeChanged;

        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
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
                validation = Verify();
                EditorApplication.update += Step;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(Running);
                if (Application.isBatchMode)
                    EditorApplication.Exit(SessionState.GetBool(Failed, true) ? 1 : 0);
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

        private static IEnumerator Verify()
        {
            const string path = "UI/LegacyStartup/";
            foreach (string name in new[] { "UISplash", "UIStartGame", "UILoginLoading" })
            {
                var prefab = Resources.Load<GameObject>(path + name);
                Require(prefab != null && prefab.GetComponentsInChildren<Transform>(true).All(item =>
                    GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject) == 0), $"Missing original {name} components.");
            }
            Require(Resources.Load<AudioClip>(path + "craftsman")?.length > 0 &&
                Resources.Load<AudioClip>(path + "gamelogo")?.length > 0, "Original startup sounds failed to import.");

            var canvas = new GameObject("Startup validation", typeof(Canvas), typeof(CanvasScaler));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            Time.timeScale = 0;

            int steamCalls = 0, weGameCalls = 0;
            var steam = Show("LegacyStartupSequence", canvas.transform, (Action)(() => steamCalls++), false);
            var weGame = Show("LegacyStartupSequence", canvas.transform, (Action)(() => weGameCalls++), true);
            Require(UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length == 1,
                "Startup needs a single active audio listener even when the launching canvas had no camera.");
            var studio = SpriteOn(steam.transform, "UISplash/Image", "CraftsmanGames");
            var steamLogo = SpriteOn(steam.transform, "UIStartGame/Steam", "gameLogoEnglish");
            SpriteOn(weGame.transform, "UIStartGame/WeGame/Logo", "publisherlogo");
            var weGameLogo = SpriteOn(weGame.transform, "UIStartGame/WeGame/Publisher", "gameLogoChinese");
            Require(studio.gameObject.activeInHierarchy && !steamLogo.gameObject.activeInHierarchy, "The studio logo must play first.");
            float timeout = Time.realtimeSinceStartup + 12;
            bool fadedIn = false, steamPhase = false, weGamePhase = false;
            while ((steamCalls == 0 || weGameCalls == 0) && Time.realtimeSinceStartup < timeout)
            {
                if (steam != null && steam.gameObject.activeSelf)
                {
                    fadedIn |= studio.gameObject.activeInHierarchy && studio.color.a >= 0.99f;
                    steamPhase |= steamLogo.gameObject.activeInHierarchy && steamLogo.color.a >= 0.99f && !studio.gameObject.activeInHierarchy;
                }
                if (weGame != null && weGame.gameObject.activeSelf)
                    weGamePhase |= weGameLogo.gameObject.activeInHierarchy && weGameLogo.color.a >= 0.99f;
                yield return null;
            }
            Require(steamCalls == 1 && weGameCalls == 1 && fadedIn && steamPhase && weGamePhase,
                $"The original two startup branches did not play and finish once. Studio {fadedIn}, Steam {steamPhase}/{steamCalls}, WeGame {weGamePhase}/{weGameCalls}.");

            int loadCalls = 0;
            var loading = Show("LegacyLoginLoading", canvas.transform, null, (Action)(() => loadCalls++), false);
            var process = SpriteOn(loading.transform, "process", "loadingprocess");
            var spinner = SpriteOn(loading.transform, "bg", "loadingwait");
            Require(loading.GetComponent<Image>().sprite?.name == "loadingBg", "The original loading background failed to import.");
            var percent = loading.transform.Find("title").GetComponent<Text>();
            var tip = loading.transform.Find("tip").GetComponent<Text>();
            Require(percent.text == "0%" && tip.text.StartsWith("技巧与提示：", StringComparison.Ordinal), "The original loading tip and initial percentage are required.");
            var spinnerStart = spinner.rectTransform.localRotation;
            Call(loading, "ReportProgress", .42f);
            timeout = Time.realtimeSinceStartup + 6;
            while (percent.text != "42%" && Time.realtimeSinceStartup < timeout)
                yield return null;
            var root = (RectTransform)loading.transform;
            Require(percent.text == "42%" && spinner.rectTransform.localRotation != spinnerStart &&
                Mathf.Abs(process.rectTransform.rect.width / root.rect.width - .42f) < .001f,
                $"The original bar must fill to the reported fraction while the spinner rotates. Read {percent.text}.");
            Call(loading, "ReportProgress", .2f);
            yield return null;
            Require(percent.text == "42%" && loadCalls == 0, "A lower progress report must neither regress nor close the screen.");
            float completing = Time.realtimeSinceStartup;
            Call(loading, "Complete");
            timeout = Time.realtimeSinceStartup + 8;
            bool reachedFull = false;
            while (loadCalls == 0 && Time.realtimeSinceStartup < timeout)
            {
                reachedFull |= percent.text == "100%";
                yield return null;
            }
            Require(loadCalls == 1 && reachedFull && Time.realtimeSinceStartup - completing >= 2 &&
                (loading == null || !loading.gameObject.activeSelf), "Real completion must show 100% and resume once after the original delay.");
            var cancelled = Show("LegacyLoginLoading", canvas.transform, null, (Action)(() => loadCalls++), true);
            Call(cancelled, "Cancel");
            Require(loadCalls == 1 && !cancelled.gameObject.activeSelf, "Cancel must close a failed load without continuing.");
            Time.timeScale = 1;
            Debug.Log("Original startup Play Mode passed: studio, Steam and WeGame logos and animation, both sounds, original loading background, tips, spinner, progress and completion.");
        }

        private static Component Show(string name, params object[] arguments) =>
            (Component)typeof(LegacyOpeningPreview).Assembly.GetType("ESportsClub.Club." + name, true)
                .GetMethod("Show", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, arguments);

        private static void Call(Component target, string name, params object[] arguments) =>
            target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, arguments);

        private static Image SpriteOn(Transform root, string location, string sprite)
        {
            var image = root.Find(location)?.GetComponent<Image>();
            Require(image != null && image.sprite?.name == sprite, $"Missing original {sprite} artwork at {location}.");
            return image;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
