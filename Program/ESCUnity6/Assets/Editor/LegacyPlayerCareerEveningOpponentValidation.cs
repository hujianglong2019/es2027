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
    public static class LegacyPlayerCareerEveningOpponentValidation
    {
        private const string Running = "ESportsClub.CareerEveningOpponentValidation";
        private const string Failed = Running + ".Failed";
        private static IEnumerator validation;

        static LegacyPlayerCareerEveningOpponentValidation() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

        [MenuItem("Tools/ESports Club/Validate Original Evening Practice Opponents")]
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
            const BindingFlags statics = BindingFlags.NonPublic | BindingFlags.Static;
            const BindingFlags instance = BindingFlags.NonPublic | BindingFlags.Instance;
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var assembly = host.GetType().Assembly;
            var career = assembly.GetType("ESportsClub.Club.LegacyPlayerCareer", true);
            var viewType = assembly.GetType("ESportsClub.Club.LegacyPlayerCareerEveningOpponentView", true);
            var progress = Activator.CreateInstance(career.GetNestedType("ThirdEveningProgress", BindingFlags.NonPublic));
            progress = career.GetMethod("UnlockThirdEvening", statics).Invoke(null, new[] { progress });
            var teams = career.GetMethod("ThirdEveningPracticeTeams", statics).Invoke(null, new[] { progress });
            var font = ((Text)host.GetType().GetField("status", instance).GetValue(host)).font;
            int closed = 0, selectedTeam = 0;
            var defeated = new HashSet<int>();
            var view = viewType.GetConstructors(instance).Single().Invoke(new object[]
            {
                host.transform, font, (Action<int>)(team => selectedTeam = team), (Action)(() => closed++)
            });
            ((Component)host.GetType().GetField("form", instance).GetValue(host)).gameObject.SetActive(false);
            viewType.GetMethod("Show", instance).Invoke(view, new object[] { teams, (Func<int, bool>)defeated.Contains, 1, false });
            yield return null;
            yield return null;

            var root = host.transform.Find("Original Player Career Evening Opponents");
            var group = root.Find("Content/Viewport/Content");
            var rows = group.GetComponentsInChildren<Button>().Where(button =>
                button.name.StartsWith("Select Player Career Evening Opponent ", StringComparison.Ordinal)).ToArray();
            Require(rows.Length == 3 && rows.All(row => row.GetComponentsInChildren<Button>().Length == 6),
                "The original cards must expose five starting players for each of the three real teams.");
            Require(rows.SelectMany(row => row.GetComponentsInChildren<Image>())
                .Count(image => image.sprite != null && image.sprite.texture.name == "blackRoleHead") == 15,
                "Every roster slot must use the authentic shared original portrait.");
            Require(rows.All(row => row.transform.Find("Reward/RewardText").GetComponent<Text>().text.Split('\n').Length == 2 &&
                    !row.transform.Find("Reward/Text/Get").gameObject.activeSelf),
                "The opponent list must show the real first-win rewards without marking any as claimed.");

            var detail = root.Find("Player Career Evening Opponent Member").GetComponent<Text>();
            Require(detail.text.Contains("Urk"), "The default selection must show the first original roster.");
            Click(rows[1], rows[1].transform.Find("Name"));
            Require(detail.text.Contains("Red Rose") && rows[1].transform.Find("Selected").gameObject.activeSelf &&
                !rows[0].transform.Find("Selected").gameObject.activeSelf, "A real row click must switch the original selection.");
            var fifth = rows[2].GetComponentsInChildren<Button>().Single(button =>
                button.name == "Inspect Player Career Evening Opponent Member 1003005");
            Click(fifth, fifth.transform);
            Require(detail.text.Contains("Bank Gaming") && detail.text.Contains("IceBall") && detail.text.Contains("Lv. 3") &&
                rows[2].transform.Find("Selected").gameObject.activeSelf,
                "Clicking a member must show its actual saved roster identity.");
            var confirm = root.GetComponentsInChildren<Button>().Single(button => button.name == "Confirm Player Career Evening Opponent");
            Click(confirm, confirm.transform.Find("Image"));
            Require(selectedTeam == 103, "The original confirmation control must dispatch the selected opponent.");
            defeated.Add(103);
            viewType.GetMethod("Show", instance).Invoke(view, new object[] { teams, (Func<int, bool>)defeated.Contains, 1, false });
            yield return null;
            Require(rows[2].transform.Find("Reward/Text/Get").gameObject.activeSelf &&
                !rows[0].transform.Find("Reward/Text/Get").gameObject.activeSelf,
                "The original acquired badge must mark only the recorded first-win reward.");
            string screenshot = Environment.GetEnvironmentVariable("ES2027_CAREER_OPPONENT_QA_IMAGE");
            if (!string.IsNullOrEmpty(screenshot) && !File.Exists(screenshot))
                CaptureOpponentPreview(root.GetComponentInParent<Canvas>(), screenshot);
            var close = root.GetComponentsInChildren<Button>().Single(button => button.name == "Close Player Career Evening Opponents");
            Click(close, close.transform);
            Require(closed == 1 && !root.gameObject.activeSelf,
                "Returning must close the opponent panel without dispatching another match.");
            Debug.Log("Original evening opponent PlayMode passed. Three original cards, fifteen authentic portraits, first-win rewards, pointer selection, match confirmation, and return verified.");
        }


        private static void CaptureOpponentPreview(Canvas canvas, string filename)
        {
            var previousMode = canvas.renderMode;
            var previousCamera = canvas.worldCamera;
            var previousPlane = canvas.planeDistance;
            var previousActive = RenderTexture.active;
            var camera = new GameObject("Opponent preview capture").AddComponent<Camera>();
            var target = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = 1 << LayerMask.NameToLayer("UI");
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(filename, pixels.EncodeToPNG());
            }
            finally
            {
                canvas.renderMode = previousMode;
                canvas.worldCamera = previousCamera;
                canvas.planeDistance = previousPlane;
                RenderTexture.active = previousActive;
                Object.DestroyImmediate(pixels);
                Object.DestroyImmediate(camera.gameObject);
                RenderTexture.ReleaseTemporary(target);
            }
        }

        private static void Click(Button button, Transform target)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)target;
            var canvas = button.GetComponentInParent<Canvas>();
            var screen = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, rect.TransformPoint(rect.rect.center));
            var pointer = new PointerEventData(EventSystem.current) { position = screen, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button,
                $"The control {button.name} must receive real pointer input. Top hit: {hits.FirstOrDefault().gameObject?.name}.");
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
