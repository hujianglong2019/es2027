using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    [InitializeOnLoad]
    public static class LegacyTitleSettingsValidation
    {
        private const string RunKey = "ESportsClub.ValidateTitleSettings";
        private const string ErrorKey = RunKey + ".Failed";
        private const string ProductKey = RunKey + ".Product";
        private const string TestProduct = "ES2027 Title Settings Validation";
        private const string PrefKey = "ESC2027.TitleSettings";
        private const BindingFlags HiddenStatic = BindingFlags.Static | BindingFlags.NonPublic;
        private static IEnumerator test;

        static LegacyTitleSettingsValidation() => EditorApplication.playModeStateChanged += PlayModeChanged;

        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetString(ProductKey, PlayerSettings.productName);
            PlayerSettings.productName = TestProduct;
            SessionState.SetBool(RunKey, true);
            SessionState.SetBool(ErrorKey, false);
            EditorApplication.isPlaying = true;
        }

        public static void RunLabels()
        {
            ValidateOriginalLabels();
            Debug.Log("TITLE SETTINGS CHINESE LABELS VERIFIED all original localized labels.");
        }

        private static void ValidateOriginalLabels()
        {
            GameObject prefab = Resources.Load<GameObject>("UI/Club/title_settings");
            Require(prefab != null, "Missing original title settings prefab.");
            string[] labels = prefab.GetComponentsInChildren<Text>(true).Select(label => label.text).ToArray();
            string[] original =
            {
                "\u58f0\u97f3", "\u81ea\u52a8\u4fdd\u5b58", "\u8d27\u5e01", "\u6e38\u620f",
                "\u56fe\u50cf\u8d28\u91cf", "\u8bed\u8a00", "\u4e3b\u97f3\u91cf", "\u97f3\u4e50",
                "\u5173", "\u5f00", "\u5206\u8fa8\u7387", "\u540e\u53f0\u8fd0\u884c", "\u97f3\u6548",
                "\u65f6\u95f4\u683c\u5f0f", "\u8bbe\u7f6e", "\u65b0\u624b\u5f15\u5bfc", "\u7248\u672c ",
                "\u89c6\u9891", "\u7a97\u53e3\u6a21\u5f0f", "\u53d6\u6d88", "\u786e\u5b9a"
            };

            foreach (string expected in original)
                Require(labels.Contains(expected), $"An original title settings label was lost: {expected}.");

            Require(labels.Count(label => label == "\u5173") == 2 && labels.Count(label => label == "\u5f00") == 2
                && !labels.Any(label => label.Contains("??") || label.Contains("\ufffd")),
                "Original settings labels contained corrupted encoding or lost a toggle label.");
        }

        private static void PlayModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(RunKey, false))
                return;

            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                test = Validate();
                EditorApplication.update += Step;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                PlayerSettings.productName = SessionState.GetString(ProductKey, PlayerSettings.productName);
                bool failed = SessionState.GetBool(ErrorKey, false);
                SessionState.EraseString(ProductKey);
                SessionState.EraseBool(RunKey);
                SessionState.EraseBool(ErrorKey);
                if (Application.isBatchMode)
                    EditorApplication.Exit(failed ? 1 : 0);
            }
        }

        private static void Step()
        {
            try
            {
                if (test.MoveNext())
                    return;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                SessionState.SetBool(ErrorKey, true);
            }
            EditorApplication.update -= Step;
            EditorApplication.isPlaying = false;
        }

        private static IEnumerator Validate()
        {
            ValidateOriginalLabels();
            Require(Application.productName == TestProduct, "Preferences must use the isolated validation product.");
            PlayerPrefs.DeleteKey(PrefKey);
            var canvas = new GameObject("Title Settings Test", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            MethodInfo show = typeof(LegacyTitleSettingsView).GetMethod("Show", HiddenStatic);
            MethodInfo applyStored = typeof(LegacyTitleSettingsView).GetMethod("ApplyStored", HiddenStatic);
            MethodInfo audio = typeof(LegacyTitleSettingsView).GetMethod("SetTitleAudioActive", HiddenStatic);

            try
            {
                audio.Invoke(null, new object[] { true });
                yield return null;
                AudioSource[] sources = GameObject.Find("Title Audio").GetComponents<AudioSource>();
                Require(sources.Length == 2 && sources[0].loop && sources[0].clip.length > 30
                    && sources[1].clip.length > 0 && sources[1].clip.length < 2, "Original title music or click clip failed to import.");

                int closed = 0;
                var panel = (GameObject)show.Invoke(null, new object[] { canvas.transform, null, (Action)(() => closed++) });
                yield return null;
                Require(panel.name == "Title Settings", "Global title settings root changed.");
                foreach (Transform node in panel.GetComponentsInChildren<Transform>(true))
                    Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) == 0,
                        $"The original setting node {node.name} has an unresolved script.");
                Require(panel.GetComponentsInChildren<Image>(true).Count(image => image.sprite != null) >= 10,
                    "The original shared settings art did not resolve.");
                Dropdown[] gameDropdowns = panel.GetComponentsInChildren<Dropdown>(false);
                Require(gameDropdowns.Length >= 4 && gameDropdowns.All(dropdown => !dropdown.interactable),
                    "Unsupported game setting rows were left actionable.");

                Toggle[] background = Field<Toggle[]>(panel, "_runInBackgrounds");
                bool originalBackground = Application.runInBackground;
                background[originalBackground ? 0 : 1].isOn = true;
                Require(Application.runInBackground != originalBackground, "Background setting did not apply live.");
                ButtonNamed(panel, "BtnVideo").onClick.Invoke();
                Require(Field<Dropdown>(panel, "_resolutionConfig").options.Count > 0 && Field<Dropdown>(panel, "_fullScreen").options.Count == 2,
                    "Original display controls are missing.");
                Dropdown quality = Field<Dropdown>(panel, "_graphicConfig");
                int initialQuality = QualitySettings.GetQualityLevel();
                quality.value = initialQuality == 1 ? 2 : 0;
                Require(QualitySettings.GetQualityLevel() != initialQuality, "Original quality selector did not update Unity.");

                ButtonNamed(panel, "BtnAudio").onClick.Invoke();
                Field<Slider>(panel, "_masterSound").value = 0.37f;
                Field<Slider>(panel, "_music").value = 0.21f;
                Field<Slider>(panel, "_sound").value = 0.61f;
                Require(Mathf.Approximately(AudioListener.volume, 0.37f) && Mathf.Approximately(sources[0].volume, 0.21f)
                    && Mathf.Approximately(sources[1].volume, 0.61f), "Independent volume controls did not update the original sources.");
                ButtonNamed(panel, "Button_Cancel").onClick.Invoke();
                Require(closed == 1 && !PlayerPrefs.HasKey(PrefKey) && Application.runInBackground == originalBackground
                    && QualitySettings.GetQualityLevel() == initialQuality && Mathf.Approximately(AudioListener.volume, 1)
                    && Mathf.Approximately(sources[0].volume, 0.5f) && Mathf.Approximately(sources[1].volume, 0.5f),
                    "Cancel failed to roll back the preview state.");

                panel = (GameObject)show.Invoke(null, new object[] { canvas.transform, null, (Action)(() => closed++) });
                ButtonNamed(panel, "BtnAudio").onClick.Invoke();
                Field<Slider>(panel, "_masterSound").value = 0.73f;
                Field<Slider>(panel, "_sound").value = 0.27f;
                ButtonNamed(panel, "Button_OK").onClick.Invoke();
                Require(closed == 2 && PlayerPrefs.HasKey(PrefKey), "Confirmation did not save the original settings.");
                AudioListener.volume = 1;
                sources[1].volume = 1;
                applyStored.Invoke(null, null);
                Require(Mathf.Approximately(AudioListener.volume, 0.73f) && Mathf.Approximately(sources[1].volume, 0.27f),
                    "Startup did not restore the confirmed volume.");
                audio.Invoke(null, new object[] { false });
                Require(!sources[0].isPlaying, "Title background music did not stop on leaving the title.");
                Debug.Log("TITLE SETTINGS VERIFIED original prefab, settings tabs, audio sources, live previews, cancellation and saved restore.");
            }
            finally
            {
                PlayerPrefs.DeleteKey(PrefKey);
                PlayerPrefs.Save();
                audio.Invoke(null, new object[] { false });
                Object.Destroy(canvas);
            }
        }

        private static T Field<T>(GameObject panel, string field) =>
            (T)typeof(LegacyTitleSettingsView).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(panel.GetComponent<LegacyTitleSettingsView>());

        private static Button ButtonNamed(GameObject panel, string name) =>
            panel.GetComponentsInChildren<Button>(true).Single(button => button.gameObject.name == name);

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
