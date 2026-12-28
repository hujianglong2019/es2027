using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Editor
{
    [InitializeOnLoad]
    public static class LegacyPlayerCareerCoachScoutValidation
    {
        private const string Running = "ESportsClub.ValidateCareerCoachScout";
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static IEnumerator validation;
        private static bool failed;

        static LegacyPlayerCareerCoachScoutValidation() => EditorApplication.playModeStateChanged += OnPlayMode;

        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            SessionState.SetBool(Running, true);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayMode(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Running, false))
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                failed = false;
                validation = Validate();
                EditorApplication.update += Step;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(Running);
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
            catch (Exception e)
            {
                failed = true;
                Debug.LogException(e);
            }
            EditorApplication.update -= Step;
            EditorApplication.isPlaying = false;
        }

        private static IEnumerator Validate()
        {
            var canvas = new GameObject("Coach Scout Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            _ = new GameObject("Coach Scout Event System", typeof(EventSystem));
            yield return null;

            int closed = 0;
            Type type = typeof(LegacyOpeningPreview).Assembly.GetType("ESportsClub.Club.LegacyPlayerCareerCoachRosterView", true);
            var view = Activator.CreateInstance(type, Members, null, new object[] { canvas.transform,
                Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), (Action)(() => closed++) }, null);
            ShowOpeningTeam();
            yield return null;

            string[] names = { "MaHao", "WaterKing", "WangB", "NONONO", "DaLao" };
            int[] heroes = { 4, 4, 3, 3, 3 };
            int[] talents = { 25202, 25201, 1001, 4003, 5004 };
            for (int index = 0; index < names.Length; index++)
            {
                Require((int)type.GetProperty("CurrentMemberId", Members).GetValue(view) == -9002001 - index &&
                    Read("Player Career Coach Scout Nickname") == names[index] && Read("Player Career Coach Scout Club") == "CrazyPink" &&
                    canvas.GetComponentsInChildren<Image>().Any(image => image.name == "Role" && image.sprite != null),
                    "The original coaching view must display the exact five authored profiles in roster order.");
                Require(canvas.GetComponentsInChildren<RectTransform>().Count(row =>
                    row.name.StartsWith("Player Career Coach Scout Hero ", StringComparison.Ordinal)) == heroes[index],
                    "Each member's original compatible hero techniques must appear.");
                Pointer("Open Player Career Coach Scout Talents");
                yield return null;
                Require(canvas.GetComponentsInChildren<RectTransform>().Any(row => row.name == $"Player Career Coach Scout Talent {talents[index]}"),
                    "The original talent tab must bind the active member.");
                Pointer("Open Player Career Coach Scout Heroes");
                yield return null;
                Pointer("Next Player Career Coach Scout Member");
                yield return null;
            }

            Require(Read("Player Career Coach Scout Nickname") == names[0], "Next wraps to the first opponent.");
            Pointer("Previous Player Career Coach Scout Member");
            yield return null;
            Require(Read("Player Career Coach Scout Nickname") == names[^1], "Previous wraps to the final opponent.");
            Pointer("Close Player Career Coach Scout");
            Require(closed == 1 && !(bool)type.GetProperty("IsOpen", Members).GetValue(view), "Return must close back to the coach.");

            const string language = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(language);
            int previous = PlayerPrefs.GetInt(language);
            try
            {
                foreach (int option in new[] { 0, 1, 0 })
                {
                    PlayerPrefs.SetInt(language, option);
                    ShowOpeningTeam();
                    var labels = canvas.GetComponentsInChildren<Text>();
                    Require(labels.Any(label => label.text == (option == 1 ? "Player profile" : "选手资料")) &&
                        labels.Any(label => label.text.StartsWith(option == 1 ? "Laning(" : "对线(", StringComparison.Ordinal)) &&
                        Read("Player Career Coach Scout Nickname") == names[0],
                        "Reopening the same opponent must refresh captions and abilities without translating the nickname.");
                }
            }
            finally
            {
                if (hadLanguage) PlayerPrefs.SetInt(language, previous);
                else PlayerPrefs.DeleteKey(language);
            }
            Require(Read("Player Career Coach Scout Nickname") == names[0] &&
                (bool)type.GetMethod("TryBack", Members).Invoke(view, null) && closed == 2,
                "Opening should reset the profile and the back contract must close once.");
            Debug.Log("Original Team_B002 / 9902 scout passed: five named source players, original hero and talent tabs, cycling and close.");

            void ShowOpeningTeam() => type.GetMethod("Show", Members).Invoke(view, new object[] { null });
            string Read(string name) => canvas.GetComponentsInChildren<Text>().Single(item => item.name == name).text;

            void Pointer(string name)
            {
                Canvas.ForceUpdateCanvases();
                var control = canvas.GetComponentsInChildren<Button>().Single(button => button.name == name);
                var rect = (RectTransform)control.transform;
                var input = new PointerEventData(EventSystem.current)
                {
                    button = PointerEventData.InputButton.Left,
                    position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
                };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(input, hits);
                Require(control.IsInteractable() && hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == control,
                    $"{name} was covered at {input.position} by {hits.FirstOrDefault().gameObject?.name}.");
                ExecuteEvents.Execute(control.gameObject, input, ExecuteEvents.pointerClickHandler);
            }
        }

        private static void Require(bool condition, string error)
        {
            if (!condition)
                throw new InvalidOperationException(error);
        }
    }
}
