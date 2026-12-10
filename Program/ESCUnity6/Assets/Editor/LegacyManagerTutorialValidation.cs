using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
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
    public static class LegacyManagerTutorialValidation
    {
        private const string Running = "ESportsClub.ValidateManagerTutorial";
        private static IEnumerator check;

        static LegacyManagerTutorialValidation() => EditorApplication.playModeStateChanged += Changed;

        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            SessionState.SetInt(Running, 1);
            EditorApplication.isPlaying = true;
        }

        private static void Changed(PlayModeStateChange state)
        {
            if (SessionState.GetInt(Running, 0) == 0)
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                check = Verify();
                EditorApplication.update += Step;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                int result = SessionState.GetInt(Running, 1);
                SessionState.EraseInt(Running);
                if (Application.isBatchMode)
                    EditorApplication.Exit(result == 2 ? 0 : 1);
            }
        }

        private static void Step()
        {
            try
            {
                if (check.MoveNext())
                    return;
                SessionState.SetInt(Running, 2);
            }
            catch (Exception failure)
            {
                Debug.LogException(failure);
            }
            EditorApplication.update -= Step;
            EditorApplication.isPlaying = false;
        }

        private static IEnumerator Verify()
        {
            var canvas = new GameObject("Tutorial Validation Canvas", typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            var input = new GameObject("Tutorial Validation Input", typeof(EventSystem)).GetComponent<EventSystem>();
            var prefab = Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main");
            var league = CreateLeague();
            var guide = league.GetType().GetProperty("ManagerTutorial", Flags).GetValue(league);
            Invoke(guide, "SetEnabled", true);
            var home = Object.Instantiate(prefab, canvas.transform, false);
            home.Show(league);
            yield return null;
            var tutorial = home.transform.Find("Manager Home Tutorial");
            var intro = tutorial.GetComponentsInChildren<Text>().Single(label => label.name == "Text_content");
            Require(intro.text.Contains("第一天") && tutorial.GetComponentsInChildren<Image>().Any(
                graphic => graphic.sprite != null && graphic.sprite.name == "secretary_1_halflength"),
                "The opening must show the original secretary art and first dialogue.");
            Click(input, ButtonNamed(tutorial, "Manager Tutorial Advance"));
            yield return null;
            Require(tutorial.GetComponentsInChildren<Text>().Any(text => text.text.Contains("战队的基本情况")),
                "The second original dialogue did not follow the first.");
            Click(input, ButtonNamed(tutorial, "Manager Tutorial Advance"));
            yield return null;
            Require(tutorial.GetComponentsInChildren<Text>().Any(text => text.text.Contains("点击俱乐部图标")),
                "The original team button spotlight was not reached.");
            Click(input, ButtonNamed(tutorial, "Manager Tutorial Highlight"));
            yield return null;
            var roster = home.GetComponentsInChildren<LegacyTeamInitView>().Single();
            Require(roster.gameObject.activeInHierarchy && tutorial.GetComponent<CanvasGroup>().alpha == 0,
                "The tutorial club badge must open the real roster and yield input to it.");
            var rosterGuide = roster.transform.Find("Manager Roster Tutorial");
            Require(rosterGuide.GetComponentsInChildren<Text>().Any(text => text.text.Contains("战队和选手的基本信息")),
                "The original team tutorial must begin only after entering the actual roster.");
            Click(input, ButtonNamed(rosterGuide, "Manager Tutorial Advance"));
            yield return null;
            Click(input, ButtonNamed(rosterGuide, "Manager Tutorial Highlight"));
            yield return null;
            var profileGuide = roster.transform.Find("Manager Player Tutorial");
            Require(profileGuide.GetComponentsInChildren<Text>().Any(text => text.text.Contains("合同状态")),
                "The highlighted player must open the real profile and start its distinct tutorial.");
            var profile = roster.GetComponentInChildren<LegacyOpeningPlayerDetail>();
            var ability = (Button)typeof(LegacyOpeningPlayerDetail).GetField("abilityTab", Flags).GetValue(profile);
            Require(ability.interactable, "The profile tutorial must start on the real overview tab.");
            Click(input, ButtonNamed(profileGuide, "Manager Tutorial Advance"));
            yield return null;
            Click(input, ButtonNamed(profileGuide, "Manager Tutorial Highlight"));
            yield return null;
            Require(!ability.interactable && profileGuide.GetComponentsInChildren<Text>().Any(text => text.text.Contains("5条基本属性")),
                "The highlighted button must open the genuine player ability tab.");
            for (int page = 0; page < 2; page++)
            {
                Click(input, ButtonNamed(profileGuide, "Manager Tutorial Advance"));
                yield return null;
            }
            Require(profileGuide == null && tutorial.GetComponent<CanvasGroup>().alpha == 0,
                "Completing the nested tutorial leaves the roster open and the home tutorial suspended.");
            var back = (Button)typeof(LegacyTeamInitView).GetField("back", Flags).GetValue(roster);
            Click(input, back);
            yield return null;
            yield return null;
            Require(tutorial.GetComponentsInChildren<Text>().Any(label => label.text.Contains("成为电竞王者")),
                "Closing the real roster must return to the home tutorial.");
            for (int page = 0; page < 4; page++)
            {
                Click(input, ButtonNamed(tutorial, "Manager Tutorial Advance"));
                yield return null;
            }
            Require(tutorial == null || !tutorial.gameObject.activeSelf, "The last home page must restore normal play.");

            var date = (Button)typeof(LegacyOpeningHomeView).GetField("dateButton", Flags).GetValue(home);
            Click(input, date);
            yield return null;
            var schedule = home.transform.Find("Club Schedule");
            var calendar = schedule.Find("Manager Calendar Tutorial");
            Require(calendar.GetComponentsInChildren<Text>().Any(label => label.text.Contains("转会期")),
                "First opening of the real date panel must show the calendar tutorial.");
            for (int page = 0; page < 2; page++)
            {
                Click(input, ButtonNamed(calendar, "Manager Tutorial Advance"));
                yield return null;
            }
            Click(input, ButtonNamed(calendar, "Manager Tutorial Highlight"));
            Require(!schedule.gameObject.activeSelf, "The final highlighted control must close the real schedule.");
            yield return null;
            Click(input, date);
            Require(schedule.gameObject.activeSelf && schedule.Find("Manager Calendar Tutorial") == null,
                "Completed calendar tutorial must not appear on a second visit.");

            var saved = Invoke(league, "CaptureCheckpoint", league.OpeningDate);
            string json = JsonUtility.ToJson(saved);
            Require(json.Contains("\"managerTutorial\":{\"enabled\":true,\"home\":true,\"calendar\":true,\"roster\":true,\"player\":true}"),
                "The actual manager checkpoint must carry approval and all four completion flags.");
            VerifyReopen(json, saved.GetType(), false);
            VerifyReopen(json.Replace(",\"roster\":true,\"player\":true", string.Empty), saved.GetType(), false);
            VerifyReopen(Regex.Replace(json, ",\"managerTutorial\":\\{[^}]+\\}", ""), saved.GetType(), false);
            VerifyReopen(json.Replace("\"home\":true", "\"home\":false"), saved.GetType(), true);
            VerifyReopen(json.Replace("\"home\":true", "\"home\":false").Replace("\"enabled\":true", "\"enabled\":false"), saved.GetType(), false);
            Debug.Log("Manager tutorial Play Mode passed: original welcome, real roster and player ability tab, day control step, live calendar, same-career completion, disabled and old save compatibility.");

            void VerifyReopen(string document, Type type, bool expectGuide)
            {
                var checkpoint = JsonUtility.FromJson(document, type);
                var restored = ((LegacyOpeningLeague League, DateTime Day))Invoke(checkpoint, "Restore");
                var reopened = Object.Instantiate(prefab, canvas.transform, false);
                reopened.Show(restored.League);
                Require((reopened.transform.Find("Manager Home Tutorial") != null) == expectGuide,
                    "Restored tutor completion or per-career approval was ignored.");
                if (expectGuide)
                {
                    Invoke(reopened, "ExitManagerTutorial");
                    Require(!reopened.transform.Find("Manager Home Tutorial").gameObject.activeSelf &&
                        JsonUtility.ToJson(Invoke(restored.League, "CaptureCheckpoint", restored.Day)).Contains("\"enabled\":false"),
                        "Exit tutorial must disable the active overlay and persist the choice in this career.");
                }
                Object.DestroyImmediate(reopened.gameObject);
            }
        }

        private static LegacyOpeningLeague CreateLeague()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Guide Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 1729, 40102);
            league.SelectLeague(231);
            league.ConfirmTeam();
            return league;
        }

        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static object Invoke(object target, string name, params object[] args) =>
            target.GetType().GetMethod(name, Flags).Invoke(target, args);

        private static Button ButtonNamed(Transform root, string name) =>
            root.GetComponentsInChildren<Button>().First(button => button.name == name);

        private static void Click(EventSystem input, Button button)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var point = (Vector2)rect.TransformPoint(rect.rect.center);
            var pointer = new PointerEventData(input) { position = point, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            input.RaycastAll(pointer, hits);
            Require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button,
                $"Real pointer could not reach {button.name}. Top hit {hits.FirstOrDefault().gameObject?.name}.");
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        private static void Require(bool condition, string text)
        {
            if (!condition)
                throw new InvalidOperationException(text);
        }
    }
}
