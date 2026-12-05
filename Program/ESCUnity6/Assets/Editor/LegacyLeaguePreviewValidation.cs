using System;
using System.IO;
using System.Linq;
using ESportsClub.Club;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    [InitializeOnLoad]
    public static class LegacyLeaguePreviewValidation
    {
        private const string Scene = "Assets/Scenes/LegacyOpeningLeaguePreview.unity";
        private const string Running = "ESportsClub.ValidateLegacyLeaguePreview";
        private const string Failed = Running + ".Failed";

        static LegacyLeaguePreviewValidation() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

        [MenuItem("Tools/ESports Club/Validate Original League Preview")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run the league preview validation from Edit Mode.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            EditorSceneManager.OpenScene(Scene);
            SessionState.SetBool(Failed, false);
            SessionState.SetBool(Running, true);
            EditorApplication.EnterPlaymode();
        }

        public static void BuildWin64()
        {
            const string output = "Builds/LegacyOpeningLeague/LegacyOpeningLeague.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            string product = PlayerSettings.productName;
            bool runInBackground = PlayerSettings.runInBackground;
            try
            {
                PlayerSettings.productName = "ESports Club - League Preview";
                PlayerSettings.runInBackground = true;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { Scene },
                    locationPathName = output,
                    target = BuildTarget.StandaloneWindows64
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException($"League preview build {report.summary.result}: {report.summary.totalErrors} errors.");
                Debug.Log($"Legacy league preview build succeeded: {output}");
            }
            finally
            {
                PlayerSettings.runInBackground = runInBackground;
                PlayerSettings.productName = product;
            }
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Running, false))
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
                EditorApplication.update += ValidateAndExit;
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(Running);
                if (Application.isBatchMode)
                    EditorApplication.Exit(SessionState.GetBool(Failed, false) ? 1 : 0);
            }
        }

        private static void ValidateAndExit()
        {
            EditorApplication.update -= ValidateAndExit;
            try
            {
                Validate();
                Debug.Log("Legacy league preview validation passed: scene bindings, league cards, club badges and Back.");
            }
            catch (Exception exception)
            {
                SessionState.SetBool(Failed, true);
                Debug.LogException(exception);
            }
            finally
            {
                EditorApplication.ExitPlaymode();
            }
        }

        private static void Validate()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            Require(host != null, "The preview host must be active.");
            foreach (Transform child in host.GetComponentsInChildren<Transform>(true))
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) == 0,
                    $"Missing script on {child.name}.");
            var form = Bound<LegacyCreateClubForm>(host, "form");
            var view = host.GetComponentInChildren<LegacyLeagueSelectionView>(true);
            var name = Bound<TMP_InputField>(form, "_name");
            var nickname = Bound<TMP_InputField>(form, "_nickName");
            var submit = Bound<Button>(form, "_btnOK");
            var status = Bound<Text>(host, "status");
            name.text = "Port Test Club";
            nickname.text = "";
            var finance = new SerializedObject(form).FindProperty("_finance");
            var normal = (Toggle)finance.GetArrayElementAtIndex((int)LegacyOpeningConfig.Finance.Normal).objectReferenceValue;
            var other = (Toggle)finance.GetArrayElementAtIndex((int)LegacyOpeningConfig.Finance.Poor).objectReferenceValue;
            other.isOn = true;
            Click(submit);
            Require(form.gameObject.activeInHierarchy && !view.gameObject.activeSelf && status.gameObject.activeInHierarchy,
                "Unsupported finance must stay on the form and report the restriction.");
            normal.isOn = true;
            Click(submit);
            Require(!form.gameObject.activeSelf && view.gameObject.activeInHierarchy && view.SelectedLeagueId == 231,
                "Submitting a valid China/MOBA/normal form without a manager name must open league 231.");

            var scroll = Bound<ScrollRect>(view, "leagues");
            var cards = scroll.content.GetComponentsInChildren<LegacyLeagueCard>();
            var prize = Bound<Text>(view, "championPrize");
            var heroInfo = Bound<GameObject>(view, "heroInfo");
            var badges = view.GetComponentsInChildren<LegacyClubBadgeView>(true);
            var next = Bound<Button>(view, "next");
            Require(cards.Select(card => card.name).SequenceEqual(new[] { "LTPL", "LSPL", "LPL" }) &&
                cards.Select(card => Bound<Image>(card, "logo").sprite.name).SequenceEqual(new[] { "moba6", "moba5", "moba4" }),
                "The scroll list must show the three original leagues and their logos in level order.");
            Require(prize.text == "$50,000" && heroInfo.activeInHierarchy &&
                Bound<RectTransform>(view, "totalWidth").sizeDelta.x > 0 &&
                badges.Count(badge => badge.gameObject.activeInHierarchy) == 11,
                "League 231 must show its championship prize, populated specialization chart and eleven club badges.");
            using (var generator = new TextGenerator())
                Require(generator.Populate(prize.text, prize.GetGenerationSettings(prize.rectTransform.rect.size)) &&
                    generator.vertexCount > 4, "The original prize label bounds must render the replacement font without clipping all digits.");
            foreach (var badge in badges.Where(badge => badge.gameObject.activeInHierarchy))
                Require(Bound<TMP_Text>(badge, "_textMeshName").text.Length > 0 &&
                    badge.GetComponentsInChildren<Image>().All(image => image.sprite != null),
                    $"Club badge {badge.name} has an empty name or missing sprite.");

            Click(Bound<Button>(cards[1], "button"));
            Require(view.SelectedLeagueId == 221 && prize.text == "$150,000" && !heroInfo.activeSelf &&
                badges.All(badge => !badge.gameObject.activeInHierarchy) && !next.interactable,
                "League 221 must update its prize without showing league 231 rosters or enabling Next.");
            Click(Bound<Button>(cards[2], "button"));
            Require(view.SelectedLeagueId == 211 && prize.text == "$450,000" && !next.interactable,
                "League 211 must update its prize but remain display-only.");
            Click(Bound<Button>(cards[0], "button"));
            Require(view.SelectedLeagueId == 231 && heroInfo.activeSelf && !next.interactable,
                "League 231 must restore its chart but cannot advance before roster setup is connected.");
            Click(Bound<Button>(view, "back"));
            Require(form.gameObject.activeInHierarchy && !view.gameObject.activeSelf &&
                !status.gameObject.activeInHierarchy && name.text == "Port Test Club" && nickname.text == "",
                "Back in the isolated preview must restore the unchanged club form.");
        }

        private static void Click(Button button) =>
            button.OnPointerClick(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left });

        private static T Bound<T>(Object target, string field) where T : Object =>
            new SerializedObject(target).FindProperty(field).objectReferenceValue as T ??
            throw new InvalidOperationException($"Missing {field} binding on {target.name}.");

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
