using System;
using System.Collections;
using System.Linq;
using System.IO;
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
        private static readonly string[] GamePrefKeys = { "currency", "timeformat", "autosave", "tutorial", "ESC2027.Language" };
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

        private static void ValidatePreviewProfiles()
        {
            var type = typeof(LegacyTitleSettingsView).Assembly.GetType("ESportsClub.Club.LegacyLocalProfile", true);
            var open = type.GetMethod("Open", HiddenStatic);
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            const string option = "-previewProfile";
            var root = Path.Combine(Path.GetTempPath(), "ES2027-Profiles-" + Guid.NewGuid().ToString("N"));
            string first = Guid.NewGuid().ToString("N"), second = Guid.NewGuid().ToString("N");
            object Open(params string[] args) => open.Invoke(null, new object[] { args, root });
            object Call(object profile, string method, params object[] args) =>
                type.GetMethod(method, instance).Invoke(profile, args);
            string Display(object profile) => (string)type.GetProperty("Display", instance).GetValue(profile);
            int Tutorial(object profile) => (int)Call(profile, "GetInt", "tutorial", -1);

            Require(Open("-screen-width", "1280") == null && !Directory.Exists(root),
                "Normal launches must not create a preview profile.");
            foreach (var invalid in new[] { new[] { option }, new[] { option, "../" }, new[] { option, Guid.Empty.ToString("N") },
                         new[] { option, first, option, second } })
            {
                try { Open(invalid); }
                catch (TargetInvocationException failure) when (failure.InnerException is ArgumentException) { continue; }
                throw new InvalidOperationException("Invalid profile ID was accepted.");
            }
            Require(!Directory.Exists(root), "Invalid profiles must not create files.");
            var a = Open(option, first);
            Call(a, "SetTutorial", false);
            Call(a, "StoreDisplay", "first");
            var b = Open(option, second);
            Require(Tutorial(b) == 1 && string.IsNullOrEmpty(Display(b)), "Settings leaked between profiles.");
            var restored = Open(option, first.ToUpperInvariant());
            Require(Tutorial(restored) == 0 && Display(restored) == "first", "Profile settings did not survive restart.");

            string profiles = Path.Combine(root, "ES2027", "PreviewProfiles");
            File.Delete(Path.Combine(profiles, first, "preferences.json"));
            Directory.Delete(Path.Combine(profiles, first));
            Directory.Delete(Path.Combine(profiles, second));
            Directory.Delete(profiles);
            Directory.Delete(Path.Combine(root, "ES2027"));
            Directory.Delete(root);
            Debug.Log("Independent preview profiles verified.");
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
            ValidatePreviewProfiles();
            Require(Application.productName == TestProduct, "Preferences must use the isolated validation product.");
            DeleteTestPreferences();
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
                var language = Field<Dropdown>(panel, "_languageConfig");
                Require(language.interactable && language.value == 0 &&
                    language.options.Select(item => item.text).SequenceEqual(new[] { "简体中文", "English" }),
                    "Only the two released languages should be selectable.");
                language.value = 1;
                CheckGameControls(panel, 0, 1, 0, true);
                Field<Dropdown>(panel, "_currencyConfig").value = 3;
                Field<Dropdown>(panel, "_autoSavesConfig").value = 5;
                Field<Dropdown>(panel, "_timeFormatConfig").value = 1;
                Field<Toggle[]>(panel, "_tutorials")[0].isOn = true;
                CheckGameControls(panel, 3, 5, 1, false);
                Require(Field<Dropdown>(panel, "_autoSavesConfig").captionText.text == "Never" &&
                    Field<Dropdown>(panel, "_currencyConfig").captionText.text == "GBP" &&
                    !PlayerPrefs.HasKey("ESC2027.Language"), "Preview language must leave saved settings untouched.");
                language.value = 0;
                CheckGameControls(panel, 3, 5, 1, false);
                Require(Field<Dropdown>(panel, "_timeFormatConfig").captionText.text == "月/日/年",
                    "Changing languages lost the draft date format.");
                language.value = 1;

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
                Require(closed == 0 && panel.transform.Find("Discard Settings").gameObject.activeInHierarchy &&
                    !ButtonNamed(panel, "Button_OK").IsInteractable(), "Cancel must block the draft pending confirmation.");
                ButtonNamed(panel, "Keep Editing Settings").onClick.Invoke();
                yield return null;
                Require(closed == 0 && ButtonNamed(panel, "Button_OK").IsInteractable() &&
                    Mathf.Approximately(AudioListener.volume, 0.37f), "Keep editing must retain live previews.");
                ButtonNamed(panel, "Button_Cancel").onClick.Invoke();
                ButtonNamed(panel, "Confirm Discard Settings").onClick.Invoke();
                Require(closed == 1 && !PlayerPrefs.HasKey(PrefKey) && Application.runInBackground == originalBackground
                    && QualitySettings.GetQualityLevel() == initialQuality && Mathf.Approximately(AudioListener.volume, 1)
                    && Mathf.Approximately(sources[0].volume, 0.5f) && Mathf.Approximately(sources[1].volume, 0.5f),
                    "Cancel failed to roll back the preview state.");
                Require(GamePrefKeys.All(key => !PlayerPrefs.HasKey(key)), "Cancel must keep all original game preferences.");

                var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
                var identity = new LegacyOpeningLeague.ClubIdentity("Settings Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
                var league = new LegacyOpeningLeague(config, identity, gameSeed: 17729, unitySeed: 38467);
                league.SelectLeague(config.LeagueId);
                league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
                league.ConfirmTeam();
                var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
                home.Show(league);
                var date = HomeField<Text>(home, "date");
                var funds = HomeField<Text>(home, "funds");
                Require(date.text == "19/01/2017" && funds.text == "$300,000",
                    "Opening must show the authentic default date and ledger balance.");
                panel = (GameObject)show.Invoke(null, new object[] { canvas.transform, null, (Action)(() => closed++) });
                CheckGameControls(panel, 0, 1, 0, true);
                Require(Field<Dropdown>(panel, "_languageConfig").value == 0, "Cancel must discard the language draft.");
                Field<Dropdown>(panel, "_languageConfig").value = 1;
                Field<Dropdown>(panel, "_currencyConfig").value = 1;
                Field<Dropdown>(panel, "_autoSavesConfig").value = 2;
                Field<Dropdown>(panel, "_timeFormatConfig").value = 2;
                Field<Toggle[]>(panel, "_tutorials")[0].isOn = true;
                ButtonNamed(panel, "BtnAudio").onClick.Invoke();
                Field<Slider>(panel, "_masterSound").value = 0.73f;
                Field<Slider>(panel, "_sound").value = 0.27f;
                ButtonNamed(panel, "Button_OK").onClick.Invoke();
                Require(closed == 2 && PlayerPrefs.HasKey(PrefKey), "Confirmation did not save the original settings.");
                Require(PlayerPrefs.GetInt("currency") == 1 && PlayerPrefs.GetInt("autosave") == 2
                    && PlayerPrefs.GetInt("timeformat") == 2 && PlayerPrefs.GetInt("tutorial") == 0,
                    "Confirmation must persist the original game preferences.");
                Require(date.text == "2017/01/19" && funds.text == "2,086,746 CNY" && league.Balance == 300000L,
                    "Confirming date and currency must refresh the live home and preserve its ledger.");
                panel = (GameObject)show.Invoke(null, new object[] { canvas.transform, null, null });
                CheckGameControls(panel, 1, 2, 2, false);
                Require(PlayerPrefs.GetInt("ESC2027.Language") == 1 && Field<Dropdown>(panel, "_languageConfig").value == 1 &&
                    Field<Dropdown>(panel, "_autoSavesConfig").options[2].text == "Every two weeks" &&
                    panel.GetComponentsInChildren<Text>(true).Any(label => label.text == "Language"),
                    "Confirmed English must restore both captions and selected options.");
                ButtonNamed(panel, "Button_Cancel").onClick.Invoke();
                Require(!panel.activeSelf, "Unchanged settings should close without prompting.");
                VerifyOriginalPresentation();
                VerifyCalendarSchedule();

                PlayerPrefs.SetInt("autosave", 0);
                int daysAdvanced = 0;
                var calendarEvent = typeof(LegacyOpeningHomeView).GetEvent("CalendarDayAdvanced", BindingFlags.Instance | BindingFlags.NonPublic);
                Action<DateTime, DateTime> onAdvance = (previous, current) =>
                {
                    if (current == previous.AddDays(1))
                        daysAdvanced++;
                };
                calendarEvent.GetAddMethod(true).Invoke(home, new object[] { onAdvance });
                HomeField<Button>(home, "continueButton").onClick.Invoke();
                double deadline = Time.realtimeSinceStartupAsDouble + 5;
                while (daysAdvanced == 0 && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Require(daysAdvanced == 1 && date.text == "2017/01/20",
                    "The real Continue button must publish one calendar event after processing the day.");
                calendarEvent.GetRemoveMethod(true).Invoke(home, new object[] { onAdvance });
                home.gameObject.SetActive(false);
                AudioListener.volume = 1;
                sources[1].volume = 1;
                applyStored.Invoke(null, null);
                Require(Mathf.Approximately(AudioListener.volume, 0.73f) && Mathf.Approximately(sources[1].volume, 0.27f),
                    "Startup did not restore the confirmed volume.");
                audio.Invoke(null, new object[] { false });
                Require(!sources[0].isPlaying, "Title background music did not stop on leaving the title.");
                Debug.Log("TITLE SETTINGS VERIFIED original prefab, settings tabs, audio sources, live previews, cancellation and saved restore, live game preferences, calendar cadence and real date advances.");
            }
            finally
            {
                DeleteTestPreferences();
                PlayerPrefs.Save();
                audio.Invoke(null, new object[] { false });
                Object.Destroy(canvas);
            }
        }

        private static void CheckGameControls(GameObject panel, int currency, int autosave, int order, bool tutorial)
        {
            void CheckDropdown(string field, int count, int expected)
            {
                Dropdown dropdown = Field<Dropdown>(panel, field);
                Require(dropdown.interactable && dropdown.options.Count == count && dropdown.value == expected,
                    $"Original game setting {field} should provide {count} options with {expected} selected.");
            }

            CheckDropdown("_currencyConfig", 4, currency);
            CheckDropdown("_autoSavesConfig", 6, autosave);
            CheckDropdown("_timeFormatConfig", 3, order);
            Toggle[] choices = Field<Toggle[]>(panel, "_tutorials");
            Require(choices[0].isOn == !tutorial && choices[1].isOn == tutorial &&
                Field<Toggle>(panel, "_tutorial").isOn == tutorial, "Original tutorial toggles disagreed.");
        }

        private static void VerifyOriginalPresentation()
        {
            var settings = typeof(LegacyTitleSettingsView).Assembly.GetType("ESportsClub.Club.LegacyTitleGameSettings", true);
            string Money(long amount, bool sign) => (string)settings.GetMethod("FormatMoney", HiddenStatic)
                .Invoke(null, new object[] { amount, sign });
            var day = new DateTime(2020, 2, 29, 16, 45, 0);
            string Date(string method, bool clock) => (string)settings.GetMethod(method, HiddenStatic)
                .Invoke(null, new object[] { day, clock });
            string[] full = { "29/02/2020 16:45", "02/29/2020 16:45", "2020/02/29 16:45" };
            string[] shortDate = { "29/02", "02/29", "02/29" };
            for (int index = 0; index < full.Length; index++)
            {
                PlayerPrefs.SetInt("timeformat", index);
                Require(Date("FormatDate", true) == full[index] && Date("FormatShortDate", false) == shortDate[index],
                    "Original date order or kickoff time drifted.");
            }

            string[] positive = { "+$1,000", "+6,956 CNY", "+\u20ac957", "+\u00a3817" };
            string[] negative = { "-$1,000", "-6,956 CNY", "-\u20ac957", "-\u00a3817" };
            for (int index = 0; index < positive.Length; index++)
            {
                PlayerPrefs.SetInt("currency", index);
                Require(Money(1000, true) == positive[index] && Money(-1000, false) == negative[index],
                    "An original exchange rate, sign or symbol drifted.");
            }
            PlayerPrefs.SetInt("currency", 1);
        }

        private static void VerifyCalendarSchedule()
        {
            var type = typeof(LegacyTitleSettingsView).Assembly.GetType("ESportsClub.Club.LegacyAutoSaveSchedule", true);
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            object NewSchedule(int option)
            {
                PlayerPrefs.SetInt("autosave", option);
                return Activator.CreateInstance(type, true);
            }
            bool Due(object schedule, DateTime previous, DateTime current) =>
                (bool)type.GetMethod("ShouldSave", flags).Invoke(schedule, new object[] { previous, current });
            void Acknowledge(object schedule) => type.GetMethod("MarkSaved", flags).Invoke(schedule, null);

            var start = new DateTime(2020, 1, 30);
            var daily = NewSchedule(0);
            Require(!Due(daily, start, start) && Due(daily, start, start.AddDays(1)), "Daily autosave must require a real date change.");
            Acknowledge(daily);
            var weekly = NewSchedule(1);
            for (int day = 1; day <= 7; day++)
                Require(Due(weekly, start.AddDays(day - 1), start.AddDays(day)) == (day == 7), "Weekly autosave drifted.");
            Acknowledge(weekly);
            Require(!Due(weekly, start.AddDays(7), start.AddDays(8)), "The successful weekly save must reset its day counter.");
            var reloaded = NewSchedule(1);
            Require(!Due(reloaded, start.AddDays(6), start.AddDays(7)), "Reloaded careers start the original per-session count at zero.");
            var fortnightly = NewSchedule(2);
            for (int day = 1; day <= 14; day++)
                Require(Due(fortnightly, start.AddDays(day - 1), start.AddDays(day)) == (day == 14), "Fortnightly autosave drifted.");
            Require(Due(fortnightly, start.AddDays(14), start.AddDays(15)), "An unacknowledged autosave must retry on the next day.");

            var monthly = NewSchedule(3);
            var jan31 = new DateTime(2020, 1, 31);
            var feb1 = new DateTime(2020, 2, 1);
            var feb29 = new DateTime(2020, 2, 29);
            Require(!Due(monthly, start, jan31) && Due(monthly, jan31, feb1), "Monthly autosave must count month crossings.");
            Acknowledge(monthly);
            Require(!Due(monthly, feb1, feb29) && Due(monthly, feb29, feb29.AddDays(1)), "Monthly autosave must handle leap day.");
            var yearly = NewSchedule(4);
            for (int month = 1; month <= 12; month++)
                Require(Due(yearly, feb1.AddMonths(month - 1), feb1.AddMonths(month)) == (month == 12), "Yearly autosave must count twelve month crossings.");
            var never = NewSchedule(5);
            Require(!Due(never, start, start.AddYears(2)), "Never autosave must suppress timed writes.");
        }

        private static T HomeField<T>(LegacyOpeningHomeView home, string field) =>
            (T)typeof(LegacyOpeningHomeView).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(home);

        private static void DeleteTestPreferences()
        {
            PlayerPrefs.DeleteKey(PrefKey);
            foreach (string key in GamePrefKeys)
                PlayerPrefs.DeleteKey(key);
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
