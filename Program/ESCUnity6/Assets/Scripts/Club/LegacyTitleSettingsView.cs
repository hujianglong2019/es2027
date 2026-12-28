using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace ESportsClub.Club
{
    public sealed class LegacyTitleSettingsView : MonoBehaviour
    {
        private const string PrefabPath = "UI/Club/title_settings";
        private const string SettingsKey = "ESC2027.TitleSettings";
        private const string AudioPath = "UI/Club/TitleAudio/";

        // The original UISetting prefab references. Mail settings use their independent prefab.
        [SerializeField] private Button _btnGame, _btnVideo, _btnAudio, _btnCancel, _btnOK;
        [SerializeField] private Color _btnNormalColor, _btnSelectedColor;
        [SerializeField] private RectTransform _game, _video, _audio;
        [SerializeField] private Dropdown _languageConfig, _currencyConfig, _autoSavesConfig, _timeFormatConfig;
        [SerializeField] private Toggle _tutorial;
        [SerializeField] private Toggle[] _tutorials, _runInBackgrounds;
        [SerializeField] private Dropdown _resolutionConfig, _graphicConfig, _fullScreen;
        [SerializeField] private Slider _masterSound, _sound, _music;
        [SerializeField] private Text _masterSoundValue, _soundValue, _musicValue, _verson;

        private readonly List<Vector2Int> resolutions = new List<Vector2Int>();
        private Action onClose;
        private Settings initial;
        private Settings draft;
        private bool english;
        private LegacyCurrency currency;
        private LegacyDateOrder dateOrder;
        private LegacyAutoSaveFrequency autoSaveFrequency;
        private bool tutorialEnabled;
        private bool initialized;
        private bool completed;

        private static AudioSource titleMusic;
        private static AudioSource titleSound;
        private static AudioListener ownedListener;

        internal static GameObject Show(Transform parent, Font font, Action onClose = null)
        {
            GameObject prefab = Resources.Load<GameObject>(PrefabPath);
            if (prefab == null || !prefab.TryGetComponent<LegacyTitleSettingsView>(out _))
                throw new InvalidOperationException("Missing original title settings UI.");
            LegacyTitleSettingsView view = Instantiate(prefab, parent, false).GetComponent<LegacyTitleSettingsView>();
            view.name = "Title Settings";
            view.transform.SetAsLastSibling();
            view.Initialize(font, onClose);
            view.gameObject.SetActive(true);
            return view.gameObject;
        }

        internal static float EffectVolume => ReadSettings().Sound;
        internal static float MusicVolume => ReadSettings().Music;

        // Unity applies command-line display options before the title scene opens. Keep
        // that display for the session until the player explicitly confirms new settings.
        private static bool useLaunchDisplay = Array.Exists(Environment.GetCommandLineArgs(), arg =>
            string.Equals(arg, "-screen-fullscreen", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(arg, "-screen-width", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(arg, "-screen-height", StringComparison.OrdinalIgnoreCase));

        internal static void ApplyStored() => ReadSettings(useCurrentDisplay: false).Apply();

        internal static void SetTitleAudioActive(bool active)
        {
            if (!active)
            {
                if (titleMusic != null)
                    titleMusic.Stop();
                RefreshListener();
                return;
            }

            EnsureAudio();
            RefreshListener();
            // Returning to the title must not undo Alt+Enter or resize the game window.
            ReadSettings().ApplyAudio();
            if (titleMusic != null && !titleMusic.isPlaying)
                titleMusic.Play();
        }

        private void Initialize(Font font, Action close)
        {
            onClose = close;
            initial = ReadSettings();
            draft = initial.Copy();
            initialized = true;
            if (font != null)
                foreach (Text label in GetComponentsInChildren<Text>(true))
                    label.font = font;
            if (_verson != null)
                _verson.text = Application.version;

            SelectPage(_game, _btnGame);
            _btnGame.onClick.AddListener(() => SelectPage(_game, _btnGame));
            _btnVideo.onClick.AddListener(() => SelectPage(_video, _btnVideo));
            _btnAudio.onClick.AddListener(() => SelectPage(_audio, _btnAudio));

            LegacyTitleGameSettings.BindCaptions(gameObject);
            english = LegacyTitleGameSettings.English;
            _languageConfig.interactable = true;
            ConfigureDropdown(_languageConfig, english ? 1 : 0, index => english = index == 1, "简体中文", "English");
            currency = LegacyTitleGameSettings.Currency;
            dateOrder = LegacyTitleGameSettings.DateOrder;
            autoSaveFrequency = LegacyTitleGameSettings.AutoSaveFrequency;
            tutorialEnabled = LegacyTitleGameSettings.TutorialEnabled;
            ConfigureDropdown(_currencyConfig, (int)currency, index => currency = (LegacyCurrency)index,
                english ? new[] { "USD", "CNY", "EUR", "GBP" } : new[] { "美元", "人民币", "欧元", "英镑" });
            ConfigureDropdown(_autoSavesConfig, (int)autoSaveFrequency, index => autoSaveFrequency = (LegacyAutoSaveFrequency)index,
                english ? new[] { "Daily", "Weekly", "Every two weeks", "Monthly", "Yearly", "Never" } :
                    new[] { "每一天", "每一周", "每两周", "每一个月", "每一年", "不自动保存" });
            ConfigureDropdown(_timeFormatConfig, (int)dateOrder, index => dateOrder = (LegacyDateOrder)index,
                english ? new[] { "DD/MM/YYYY", "MM/DD/YYYY", "YYYY/MM/DD" } : new[] { "日/月/年", "月/日/年", "年/月/日" });

            SetTutorialToggles(tutorialEnabled);
            _tutorial.onValueChanged.AddListener(ChangeTutorial);
            _tutorials[0].onValueChanged.AddListener(on => { if (on) ChangeTutorial(false); });
            _tutorials[1].onValueChanged.AddListener(on => { if (on) ChangeTutorial(true); });

            SetBackgroundToggles(draft.RunInBackground);
            _runInBackgrounds[0].onValueChanged.AddListener(on => { if (on) ChangeBackground(false); });
            _runInBackgrounds[1].onValueChanged.AddListener(on => { if (on) ChangeBackground(true); });

            LoadResolutions();
            Fill(_graphicConfig, english ? new List<string> { "Low", "Medium", "High" } : new List<string> { "低", "中", "高" });
            Fill(_fullScreen, english ? new List<string> { "Windowed", "Fullscreen" } : new List<string> { "窗口", "全屏" });
            _graphicConfig.SetValueWithoutNotify(draft.Quality);
            _fullScreen.SetValueWithoutNotify(draft.FullScreen ? 1 : 0);
            _resolutionConfig.onValueChanged.AddListener(index =>
            {
                Vector2Int size = resolutions[index];
                draft.Width = size.x;
                draft.Height = size.y;
                draft.ApplyDisplay();
                PlayClick();
            });
            _graphicConfig.onValueChanged.AddListener(index =>
            {
                draft.Quality = index;
                draft.ApplyQuality();
                PlayClick();
            });
            _fullScreen.onValueChanged.AddListener(index =>
            {
                draft.FullScreen = index == 1;
                draft.ApplyDisplay();
                PlayClick();
            });

            _masterSound.SetValueWithoutNotify(draft.Master);
            _sound.SetValueWithoutNotify(draft.Sound);
            _music.SetValueWithoutNotify(draft.Music);
            UpdateAudioText();
            _masterSound.onValueChanged.AddListener(value => { draft.Master = value; PreviewAudio(true); });
            _sound.onValueChanged.AddListener(value => { draft.Sound = value; PreviewAudio(true); });
            _music.onValueChanged.AddListener(value => { draft.Music = value; PreviewAudio(false); });
            _btnOK.onClick.AddListener(Confirm);
            _btnCancel.onClick.AddListener(Cancel);
        }

        private void SelectPage(RectTransform page, Button tab)
        {
            _game.gameObject.SetActive(page == _game);
            _video.gameObject.SetActive(page == _video);
            _audio.gameObject.SetActive(page == _audio);
            _btnGame.GetComponentInChildren<Text>().color = tab == _btnGame ? _btnSelectedColor : _btnNormalColor;
            _btnVideo.GetComponentInChildren<Text>().color = tab == _btnVideo ? _btnSelectedColor : _btnNormalColor;
            _btnAudio.GetComponentInChildren<Text>().color = tab == _btnAudio ? _btnSelectedColor : _btnNormalColor;
            if (draft != null)
                PlayClick();
        }

        private void SetTutorialToggles(bool value)
        {
            _tutorial.SetIsOnWithoutNotify(value);
            _tutorials[0].SetIsOnWithoutNotify(!value);
            _tutorials[1].SetIsOnWithoutNotify(value);
        }

        private void ChangeTutorial(bool value)
        {
            tutorialEnabled = value;
            SetTutorialToggles(value);
            PlayClick();
        }

        private void SetBackgroundToggles(bool value)
        {
            _runInBackgrounds[0].SetIsOnWithoutNotify(!value);
            _runInBackgrounds[1].SetIsOnWithoutNotify(value);
        }

        private void ChangeBackground(bool value)
        {
            draft.RunInBackground = value;
            Application.runInBackground = value;
            SetBackgroundToggles(value);
            PlayClick();
        }

        private void LoadResolutions()
        {
            var current = new Vector2Int(draft.Width, draft.Height);
            var unique = new HashSet<Vector2Int> { current };
            foreach (Resolution available in Screen.resolutions)
                if (available.width >= 1024)
                    unique.Add(new Vector2Int(available.width, available.height));

            resolutions.AddRange(unique);
            resolutions.Sort((l, r) => l.x != r.x ? r.x.CompareTo(l.x) : r.y.CompareTo(l.y));
            var labels = new List<string>();
            foreach (Vector2Int size in resolutions)
                labels.Add($"{size.x} × {size.y}");
            Fill(_resolutionConfig, labels);
            _resolutionConfig.SetValueWithoutNotify(resolutions.IndexOf(current));
        }

        private static void ConfigureDropdown(Dropdown control, int selected, Action<int> onChange, params string[] labels)
        {
            Fill(control, new List<string>(labels));
            control.SetValueWithoutNotify(selected);
            control.onValueChanged.AddListener(index =>
            {
                onChange(index);
                PlayClick();
            });
        }

        private static void Fill(Dropdown control, List<string> labels)
        {
            control.ClearOptions();
            control.AddOptions(labels);
            control.RefreshShownValue();
        }

        private void UpdateAudioText()
        {
            _masterSoundValue.text = ((int)(draft.Master * 100)).ToString();
            _soundValue.text = ((int)(draft.Sound * 100)).ToString();
            _musicValue.text = ((int)(draft.Music * 100)).ToString();
        }

        private void PreviewAudio(bool playEffect)
        {
            draft.ApplyAudio();
            UpdateAudioText();
            if (playEffect)
                PlayClick();
        }

        private void Confirm()
        {
            useLaunchDisplay = false;
            draft.Apply();
            LegacyTitleGameSettings.Store(currency, dateOrder, autoSaveFrequency, tutorialEnabled, english);
            PlayerPrefs.SetString(SettingsKey, JsonUtility.ToJson(draft));
            PlayerPrefs.Save();
            Close();
        }

        internal void Cancel()
        {
            initial.Apply();
            Close();
        }

        private void Close()
        {
            if (completed)
                return;
            completed = true;
            PlayClick();
            gameObject.SetActive(false);
            Action callback = onClose;
            onClose = null;
            Destroy(gameObject);
            callback?.Invoke();
        }

        private void OnDestroy()
        {
            if (initialized && !completed)
                initial.Apply();
        }

        private static Settings ReadSettings(bool useCurrentDisplay = true)
        {
            var settings = new Settings();
            if (PlayerPrefs.HasKey(SettingsKey))
            {
                try
                {
                    JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(SettingsKey), settings);
                }
                catch (ArgumentException)
                {
                    settings = new Settings();
                }
            }
            if (!Application.isEditor && (useCurrentDisplay || useLaunchDisplay))
            {
                settings.FullScreen = Screen.fullScreen;
                settings.Width = Screen.width;
                settings.Height = Screen.height;
            }
            settings.Normalize();
            return settings;
        }

        private static void EnsureAudio()
        {
            if (!Application.isPlaying || titleMusic != null)
                return;

            var audio = new GameObject("Title Audio");
            DontDestroyOnLoad(audio);
            ownedListener = audio.AddComponent<AudioListener>();
            SceneManager.sceneLoaded += OnSceneLoaded;
            titleMusic = audio.AddComponent<AudioSource>();
            titleMusic.clip = Resources.Load<AudioClip>(AudioPath + "bg");
            titleMusic.loop = true;
            titleMusic.playOnAwake = false;
            titleSound = audio.AddComponent<AudioSource>();
            titleSound.clip = Resources.Load<AudioClip>(AudioPath + "click");
            titleSound.playOnAwake = false;
            RefreshListener();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => RefreshListener();

        private static void RefreshListener()
        {
            if (ownedListener == null)
                return;
            foreach (AudioListener listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            {
                if (listener == ownedListener || !listener.isActiveAndEnabled)
                    continue;
                ownedListener.enabled = false;
                return;
            }
            ownedListener.enabled = true;
        }

        internal static void PlayClick()
        {
            if (titleSound != null && titleSound.clip != null && titleSound.volume > 0 && AudioListener.volume > 0)
                titleSound.PlayOneShot(titleSound.clip);
        }

        [Serializable]
        private sealed class Settings
        {
            public bool RunInBackground = Application.runInBackground;
            public bool FullScreen = Screen.fullScreen;
            public int Width = Screen.width > 0 ? Screen.width : 1920;
            public int Height = Screen.height > 0 ? Screen.height : 1080;
            public int Quality = Mathf.Clamp(QualitySettings.GetQualityLevel() / 2, 0, 2);
            public float Master = 1;
            public float Music = 0.5f;
            public float Sound = 0.5f;

            internal Settings Copy() => (Settings)MemberwiseClone();

            internal void Normalize()
            {
                Width = Mathf.Clamp(Width, 320, 16384);
                Height = Mathf.Clamp(Height, 240, 16384);
                Quality = Mathf.Clamp(Quality, 0, 2);
                Master = SanitizeVolume(Master, 1);
                Music = SanitizeVolume(Music, 0.5f);
                Sound = SanitizeVolume(Sound, 0.5f);
            }

            private static float SanitizeVolume(float value, float fallback) =>
                float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp01(value);

            internal void Apply()
            {
                Application.runInBackground = RunInBackground;
                ApplyDisplay();
                ApplyQuality();
                ApplyAudio();
            }

            internal void ApplyDisplay()
            {
                if (!Application.isEditor && (Screen.width != Width || Screen.height != Height || Screen.fullScreen != FullScreen))
                    Screen.SetResolution(Width, Height, FullScreen ? FullScreenMode.ExclusiveFullScreen : FullScreenMode.Windowed);
            }

            internal void ApplyQuality()
            {
                int level = Mathf.Clamp(Quality * 2 + 1, 0, QualitySettings.names.Length - 1);
                if (level >= 0 && level != QualitySettings.GetQualityLevel())
                    QualitySettings.SetQualityLevel(level);
            }

            internal void ApplyAudio()
            {
                AudioListener.volume = Master;
                if (titleMusic != null)
                    titleMusic.volume = Music;
                if (titleSound != null)
                    titleSound.volume = Sound;
            }
        }
    }
}
